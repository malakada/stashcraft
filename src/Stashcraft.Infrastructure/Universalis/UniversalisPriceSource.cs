using System.Globalization;
using System.Net;
using System.Text.Json;
using Stashcraft.Core;
using Stashcraft.Core.Pricing;

namespace Stashcraft.Infrastructure.Universalis;

/// <summary>Market prices from https://universalis.app, which players' own games report to.</summary>
public sealed class UniversalisPriceSource : IPriceSource, IDisposable
{
    private const int Tries = 3;
    private const int ListingsPerItem = 50;
    private const int SalesPerItem = 500;
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(20);

    private static readonly string[] ListingFields =
    [
        "worldUploadTimes",
        "lastUploadTime",
        "listings.worldID",
        "listings.hq",
        "listings.pricePerUnit",
        "listings.quantity",
        "listings.onMannequin",
    ];

    // The names Universalis uses, with the numbers the game gives those cities.
    private static readonly Dictionary<string, int> Cities = new()
    {
        ["Limsa Lominsa"] = 1,
        ["Gridania"] = 2,
        ["Ul'dah"] = 3,
        ["Ishgard"] = 4,
        ["Kugane"] = 7,
        ["Crystarium"] = 10,
        ["Old Sharlayan"] = 12,
        ["Tuliyollal"] = 14,
    };

    private readonly HttpClient http;
    private readonly IClock clock;
    private readonly PricingRules rules;
    private readonly Func<TimeSpan, CancellationToken, Task> wait;
    private readonly RequestGate gate;

    /// <param name="userAgent">The plugin's name, version and address, so Universalis can tell who is asking.</param>
    /// <param name="wait">How to wait. Only tests change it.</param>
    public UniversalisPriceSource(
        HttpMessageHandler handler,
        string userAgent,
        IClock clock,
        PricingRules rules,
        Func<TimeSpan, CancellationToken, Task>? wait = null)
    {
        http = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://universalis.app/api/v2/"),
            Timeout = RequestTimeout,
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        this.clock = clock;
        this.rules = rules;
        this.wait = wait ?? Task.Delay;
        gate = new RequestGate(this.wait, TimeProvider.System);
    }

    public string Key => "universalis";

    public string DisplayName => "Universalis";

    public bool IsAvailable => true;

    public int ItemsPerRequest => 100;

    public async Task<IReadOnlyList<PriceResult>> ReadAsync(
        MarketScope scope,
        IReadOnlyList<PriceRequest> items,
        CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(items);

        // Universalis writes "North America" as "North-America".
        var place = Uri.EscapeDataString(scope.Kind == MarketScopeKind.Region ? scope.GameRef.Replace(' ', '-') : scope.GameRef);
        var ids = string.Join(',', items.Select(item => item.ItemId.ToString(CultureInfo.InvariantCulture)));

        // Asking for one item gets that item alone, and asking for several gets them inside "items".
        var fields = string.Join(',', ListingFields.Select(field => items.Count == 1 ? field : "items." + field));
        var currentRequest = Get($"{place}/{ids}?listings={ListingsPerItem}&entries=0&fields={fields}", cancellation);

        // Sales only set the price the player sells at, and that's on one world. This endpoint ignores "fields".
        var seconds = (int)TimeSpan.FromDays(rules.SaleWindowDays).TotalSeconds;
        var historyRequest = scope.Kind == MarketScopeKind.World
            ? Get($"history/{place}/{ids}?entriesWithin={seconds}&entriesToReturn={SalesPerItem}", cancellation)
            : null;

        using var current = await currentRequest.ConfigureAwait(false);
        using var history = historyRequest is null ? null : await historyRequest.ConfigureAwait(false);
        if (current is null || (historyRequest is not null && history is null))
            return [.. items.Select(item => new PriceResult(item.ItemId, null))];

        try
        {
            return [.. items.Select(item => new PriceResult(item.ItemId, ReadItem(scope, item, current, history)))];
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            // The answer isn't shaped the way it was. That's the same to the player as no answer.
            return [.. items.Select(item => new PriceResult(item.ItemId, null))];
        }
    }

    public async Task<IReadOnlyDictionary<int, decimal>> ReadSalesTaxAsync(uint worldId, CancellationToken cancellation)
    {
        using var rates = await Get($"tax-rates?world={worldId}", cancellation).ConfigureAwait(false);
        var byCity = new Dictionary<int, decimal>();
        if (rates is null || rates.RootElement.ValueKind != JsonValueKind.Object)
            return byCity;

        foreach (var rate in rates.RootElement.EnumerateObject())
        {
            if (Cities.TryGetValue(rate.Name, out var city) && rate.Value.TryGetDecimal(out var percent))
                byCity[city] = percent / 100;
        }

        return byCity;
    }

    public void Dispose()
    {
        http.Dispose();
        gate.Dispose();
    }

    private static JsonElement? Item(JsonDocument answer, uint itemId)
    {
        if (!answer.RootElement.TryGetProperty("items", out var items))
            return answer.RootElement;
        return items.TryGetProperty(itemId.ToString(CultureInfo.InvariantCulture), out var item) ? item : null;
    }

    private static JsonElement.ArrayEnumerator List(JsonElement? item, string name) =>
        item is { } found && found.TryGetProperty(name, out var list) ? list.EnumerateArray() : default;

    private static bool IsTrue(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private MarketSnapshot ReadItem(MarketScope scope, PriceRequest request, JsonDocument current, JsonDocument? history)
    {
        var item = Item(current, request.ItemId);
        var worldUpdatedAt = new Dictionary<uint, DateTimeOffset>();
        if (item is { } found && found.TryGetProperty("worldUploadTimes", out var times) && times.ValueKind == JsonValueKind.Object)
        {
            foreach (var time in times.EnumerateObject())
            {
                // Zero means nobody has ever reported that world.
                if (time.Value.GetInt64() is > 0 and var at)
                    worldUpdatedAt[uint.Parse(time.Name, CultureInfo.InvariantCulture)] = DateTimeOffset.FromUnixTimeMilliseconds(at);
            }
        }

        var listings = List(item, "listings").Select(listing => new RawListing(
            scope.Kind == MarketScopeKind.World ? 0 : listing.GetProperty("worldID").GetUInt32(),
            IsTrue(listing, "hq"),
            listing.GetProperty("pricePerUnit").GetInt64(),
            listing.GetProperty("quantity").GetInt32(),
            IsTrue(listing, "onMannequin")));
        var sales = List(history is null ? null : Item(history, request.ItemId), "entries").Select(sale => new RawSale(
            DateTimeOffset.FromUnixTimeSeconds(sale.GetProperty("timestamp").GetInt64()),
            IsTrue(sale, "hq"),
            sale.GetProperty("pricePerUnit").GetInt64(),
            sale.GetProperty("quantity").GetInt32(),
            sale.TryGetProperty("buyerName", out var buyer) ? buyer.GetString() : null,
            IsTrue(sale, "onMannequin")));
        return MarketReading.Summarize(listings, sales, worldUpdatedAt, request.HighQualityBuyersOnly, clock.Now, rules);
    }

    /// <returns>Null when it couldn't be read after a few tries.</returns>
    private async Task<JsonDocument?> Get(string path, CancellationToken cancellation)
    {
        for (var attempt = 1; ; attempt++)
        {
            var (answer, canRetry) = await gate.Run(() => Try(path, attempt, cancellation), cancellation).ConfigureAwait(false);
            if (answer is not null || !canRetry || attempt == Tries)
                return answer;

            await wait(TimeSpan.FromSeconds(1 << (attempt - 1)), cancellation).ConfigureAwait(false);
        }
    }

    private async Task<(JsonDocument? Answer, bool CanRetry)> Try(string path, int attempt, CancellationToken cancellation)
    {
        try
        {
            using var response = await http.GetAsync(new Uri(path, UriKind.Relative), cancellation).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                gate.Pause(response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(1 << attempt));
                return (null, true);
            }

            if (!response.IsSuccessStatusCode)
                return (null, (int)response.StatusCode >= 500);

            await using var body = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
            return (await JsonDocument.ParseAsync(body, cancellationToken: cancellation).ConfigureAwait(false), false);
        }
        catch (Exception error) when (error is HttpRequestException or IOException or JsonException
            || (error is OperationCanceledException && !cancellation.IsCancellationRequested))
        {
            return (null, true);
        }
    }
}
