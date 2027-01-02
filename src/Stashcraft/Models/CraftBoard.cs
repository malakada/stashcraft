using Stashcraft.Core;
using Stashcraft.Core.Catalog;
using Stashcraft.Core.Crafting;
using Stashcraft.Core.Pricing;
using Stashcraft.Core.Storage;

namespace Stashcraft.Models;

internal enum CraftTab
{
    Recommended,
    AllRecipes,
}

internal enum BoardState
{
    LoggedOut,

    /// <summary>Reading the game's recipes, or waiting for the first prices.</summary>
    Starting,
    Ready,
}

/// <summary>What the player has asked the list to show.</summary>
internal sealed record BoardRequest
{
    public CraftTab Tab { get; init; }

    public CraftFilter Filter { get; init; } = CraftFilter.Default;

    public CraftOrder Order { get; init; } = CraftOrder.Default;

    public uint? OpenRecipe { get; init; }

    public CraftRoute Route { get; init; }

    /// <summary>The craft whose materials the player is collecting. It stays after its row is closed.</summary>
    public (uint RecipeId, CraftRoute Route)? Collecting { get; init; }
}

/// <summary>A finished picture of the main window. It never changes once it's made, so drawing it needs no lock.</summary>
/// <param name="Rows">The crafts to list, in order.</param>
/// <param name="Opened">Null unless a listed craft is open.</param>
/// <param name="Collecting">The craft "Find my materials" shows.</param>
/// <param name="NoMatches">Set when there's nothing to list.</param>
internal sealed record BoardView(
    BoardState State,
    BoardRequest Request,
    int RecommendedCount,
    IReadOnlyList<CraftAppraisal> Rows,
    OpenCraft? Opened,
    OpenCraft? Collecting,
    NoMatches? NoMatches)
{
    public static readonly BoardView Empty = new(BoardState.Starting, new BoardRequest(), 0, [], null, null, null);
}

/// <summary>
/// Works out the craft list. Everything slow happens in <see cref="Update"/>, on one background thread. The window
/// reads <see cref="View"/> and calls the other methods, which only note what changed.
/// </summary>
internal sealed class CraftBoard(StashTracker stash, PriceBook prices, Func<IPriceSource> priceSource, IClock clock, PricingRules rules)
{
    private readonly Lock gate = new();
    private BoardRequest request = new();
    private IGameCatalog? catalog;
    private bool isEnglish;
    private string? chosenRegion;
    private bool reorder = true;
    private bool pricesChanged = true;

    // Only the background thread touches these.
    private PlayerStock? appraisedStock;
    private MarketScope? home;
    private MarketScope? region;
    private decimal? sellerTax;
    private (uint World, string Cities)? taxedFor;
    private CraftAppraiser? appraiser;
    private Dictionary<uint, CraftAppraisal> appraisals = [];
    private int recommendedCount;
    private List<uint> order = [];
    private bool hasFilled;
    private volatile BoardView view = BoardView.Empty;

    /// <summary>Raised when there's something for <see cref="Update"/> to do.</summary>
    public event Action? Changed;

    public BoardView View => view;

    /// <summary>What "Find my materials" shows. It's gone the moment the player stops, even if nothing updates the view after that.</summary>
    public OpenCraft? Collecting
    {
        get
        {
            var shown = view;
            return shown.Request.Collecting == Request.Collecting ? shown.Collecting : null;
        }
    }

    /// <summary>The crafts on screen whose slots should be lit: the one being collected, and the open row.</summary>
    /// <param name="isListOpen">False once the main window is closed, because its open row no longer counts.</param>
    public IEnumerable<OpenCraft> Lit(bool isListOpen)
    {
        var (collecting, opened) = (Collecting, isListOpen ? View.Opened : null);
        if (collecting is not null)
            yield return collecting;
        if (opened is not null && opened.Craft.Recipe.Id != collecting?.Craft.Recipe.Id)
            yield return opened;
    }

    public BoardRequest Request
    {
        get
        {
            lock (gate)
                return request;
        }
    }

    public DateTimeOffset? PricesUpdatedAt => prices.LastUpdatedAt;

    public bool IsRefreshing => prices.IsRefreshing;

    public void UseCatalog(IGameCatalog loaded, bool namesAreEnglish) => Note(() =>
    {
        catalog = loaded;
        isEnglish = namesAreEnglish;
    });

    /// <param name="name">Null for the region the player lives in.</param>
    public void BuyIn(string? name) => Note(() => chosenRegion = name);

    public void Show(CraftTab tab) => Ask(current => current with { Tab = tab });

    public void Use(CraftFilter filter) => Ask(current => current with { Filter = filter });

    public void SortBy(CraftColumn column) => Ask(current => current with { Order = current.Order.After(column) });

    /// <summary>Opens a craft, or closes it if it's the one that's open.</summary>
    public void Toggle(uint recipeId) => Note(() => request = request with
    {
        OpenRecipe = request.OpenRecipe == recipeId ? null : recipeId,
        Route = CraftRoute.Cheapest,
    });

    public void Pick(CraftRoute route) => Note(() => request = request with { Route = route });

    /// <summary>Lists everything again from the newest numbers, in the chosen order.</summary>
    public void Regenerate() => Note(() => (reorder, pricesChanged) = (true, true));

    /// <param name="recipeId">Null when the player is done.</param>
    public void Collect(uint? recipeId, CraftRoute route = CraftRoute.Cheapest) =>
        Note(() => request = request with { Collecting = recipeId is { } id ? (id, route) : null });

    /// <summary>Has the next update use the newest prices. Batches arrive quickly, so the caller decides when that is.</summary>
    public void UseNewPrices()
    {
        lock (gate)
            pricesChanged = true;
    }

    public void OnStashChanged() => Note(() => { });

    /// <summary>The state of every price a row's numbers come from, taken together.</summary>
    public PriceState StateOf(CraftAppraisal craft)
    {
        if (home is not { } sold || region is not { } bought)
            return PriceState.Current;

        var state = prices.StateOf(sold, craft.Item.Id);
        foreach (var purchase in craft.Cheapest.Plan.Purchases)
        {
            if (state == PriceState.Loading)
                break;
            var part = StateOf(purchase.ItemId, purchase.Source, bought);
            if (part != PriceState.Current)
                state = part;
        }

        return state;
    }

    public PriceState StateOf(PartRow row) =>
        row.Source == PartSource.Bought && region is { } bought ? StateOf(row.ItemId, row.PurchaseSource, bought) : PriceState.Current;

    /// <summary>Has the prices on screen fetched before the rest.</summary>
    public void LookAt(IEnumerable<CraftAppraisal> crafts) => prices.Prioritize(crafts.SelectMany(craft => craft.PricedItems));

    /// <summary>Brings the view up to date with everything noted since last time. Call it from one thread at a time.</summary>
    public async Task Update(CancellationToken cancellation)
    {
        BoardRequest asked;
        IGameCatalog? game;
        bool english;
        string? regionName;
        bool mustReorder;
        bool mustAppraise;
        lock (gate)
        {
            (asked, game, english, regionName) = (request, catalog, isEnglish, chosenRegion);
            (mustReorder, mustAppraise) = (reorder, pricesChanged);
            (reorder, pricesChanged) = (false, false);
        }

        if (stash.Current is not { } current)
        {
            Forget();
            view = BoardView.Empty with { State = BoardState.LoggedOut, Request = asked };
            return;
        }

        if (game is null || game.Worlds.FirstOrDefault(world => world.Id == current.Player.HomeWorldId) is not { } homeWorld)
        {
            view = BoardView.Empty with { Request = asked };
            return;
        }

        if (UseScopes(game, homeWorld, regionName ?? homeWorld.Region, current.Stock))
            (mustAppraise, mustReorder) = (true, true);
        mustAppraise |= await ReadSellerTax(current.Player, cancellation).ConfigureAwait(false);
        mustAppraise |= !ReferenceEquals(appraisedStock, current.Stock);

        if (mustAppraise || appraiser is null)
            Appraise(game, current.Stock);

        // Until the first full set of prices is in, new crafts take their proper place as they turn up.
        if (!hasFilled)
        {
            mustReorder = true;
            hasFilled = !prices.IsRefreshing && appraisals.Count > 0;
        }

        // A search that came while this was running is handled on the next round.
        var levels = current.Player.ClassLevels;
        if (mustReorder)
        {
            order =
            [
                .. asked.Order
                    .Sort(appraisals.Values.Where(craft =>
                        (asked.Tab == CraftTab.AllRecipes || craft.IsRecommended) && asked.Filter.Matches(craft, levels)))
                    .Select(craft => craft.Recipe.Id),
            ];
        }

        // A row keeps its place while its numbers change. It only goes if it has lost a price it needs.
        var rows = order.Select(id => appraisals.GetValueOrDefault(id)).OfType<CraftAppraisal>().ToList();
        var opened = asked.OpenRecipe is { } id && order.Contains(id) ? Open(id, asked.Route) : null;
        var collecting = asked.Collecting is var (collected, route) ? Open(collected, route) : null;
        var isStarting = appraisals.Count == 0 && prices.IsRefreshing;
        view = new BoardView(
            isStarting ? BoardState.Starting : BoardState.Ready,
            asked,
            recommendedCount,
            rows,
            opened,
            collecting,
            rows.Count > 0 || isStarting ? null : NoMatches.Explain(asked.Filter, asked.Tab == CraftTab.Recommended, appraisals.Values));

        OpenCraft? Open(uint recipeId, CraftRoute route) => appraisals.TryGetValue(recipeId, out var craft)
            ? OpenCraft.Create(craft, route, appraiser!, current.Stock, levels, NameOf(game), english)
            : null;
    }

    private static Func<uint, string> NameOf(IGameCatalog game) => itemId => game.FindItem(itemId)?.Name ?? string.Empty;

    private static List<PriceNeeds> Needs(IGameCatalog game, MarketScope sold, MarketScope bought)
    {
        var results = game.Recipes.Select(recipe => recipe.ItemId).Distinct();
        var parts = game.Recipes.SelectMany(recipe => recipe.Ingredients).Select(part => part.ItemId).Distinct();
        return [new PriceNeeds(sold, Requests(results)), new PriceNeeds(bought, Requests(parts))];

        List<PriceRequest> Requests(IEnumerable<uint> itemIds) =>
        [
            .. itemIds
                .Select(game.FindItem)
                .OfType<CatalogItem>()
                .Where(item => item is { IsMarketable: true, IsCrystal: false })
                .Select(item => new PriceRequest(item.Id, item.CanBeHighQuality)),
        ];
    }

    private PriceState StateOf(uint itemId, PurchaseSource source, MarketScope bought) =>
        source == PurchaseSource.Vendor ? PriceState.Current : prices.StateOf(bought, itemId);

    private void Ask(Func<BoardRequest, BoardRequest> change) => Note(() =>
    {
        request = change(request);
        reorder = true;
    });

    private void Note(Action change)
    {
        lock (gate)
            change();
        Changed?.Invoke();
    }

    private void Forget()
    {
        if (home is not null)
            prices.Use([]);
        (home, region, appraiser, appraisedStock, taxedFor, sellerTax) = (null, null, null, null, null, null);
        (appraisals, order, hasFilled, recommendedCount) = ([], [], false, 0);
    }

    private bool UseScopes(IGameCatalog game, World homeWorld, string regionName, PlayerStock stock)
    {
        var sold = new MarketScope(MarketScopeKind.World, homeWorld.Name);
        var bought = new MarketScope(MarketScopeKind.Region, regionName);
        if (sold == home && bought == region)
            return false;

        (home, region) = (sold, bought);
        hasFilled = false;
        prices.Use(Needs(game, sold, bought));

        // Nothing is on screen yet, so start with what the player has parts for.
        prices.Prioritize(game.Recipes
            .Where(recipe => recipe.Ingredients.Any(part => stock.Counts.ContainsKey(part.ItemId)))
            .SelectMany(recipe => recipe.Ingredients.Select(part => part.ItemId).Append(recipe.ItemId)));
        _ = prices.Refresh(evenIfFresh: false);
        return true;
    }

    /// <summary>The player can sell from any retainer, so the lowest of their cities' rates counts.</summary>
    private async Task<bool> ReadSellerTax(PlayerInfo player, CancellationToken cancellation)
    {
        var cities = (player.Retainers ?? []).Select(retainer => retainer.City).Where(city => city != 0).Distinct().Order().ToList();
        var key = (player.HomeWorldId, string.Join(',', cities));
        if (cities.Count == 0 || taxedFor == key)
            return false;

        taxedFor = key;
        var rates = await priceSource().ReadSalesTaxAsync(player.HomeWorldId, cancellation).ConfigureAwait(false);
        var known = cities.Where(rates.ContainsKey).Select(city => rates[city]).ToList();
        var before = sellerTax;
        sellerTax = known.Count == 0 ? null : known.Min();
        return before != sellerTax;
    }

    private void Appraise(IGameCatalog game, PlayerStock stock)
    {
        var now = clock.Now;
        var (sold, bought) = (home!, region!);
        appraiser = new CraftAppraiser(
            game,
            new BuyingPrices(game, itemId => prices.Find(bought, itemId), now, rules),
            itemId => prices.Find(sold, itemId),
            stock.Counts,
            now,
            rules,
            sellerTax);
        appraisals = game.Recipes.Select(appraiser.Appraise).OfType<CraftAppraisal>().ToDictionary(craft => craft.Recipe.Id);
        recommendedCount = appraisals.Values.Count(craft => craft.IsRecommended);
        appraisedStock = stock;
    }
}
