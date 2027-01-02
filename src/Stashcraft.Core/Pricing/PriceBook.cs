using System.Collections.Concurrent;

namespace Stashcraft.Core.Pricing;

public enum PriceState
{
    Current,

    /// <summary>A newer price is on its way. The last one still stands.</summary>
    Loading,

    /// <summary>The last try failed, so this is an older price, or there's none yet.</summary>
    NotUpdated,
}

/// <summary>The items to price in one place.</summary>
public sealed record PriceNeeds(MarketScope Scope, IReadOnlyList<PriceRequest> Items);

/// <summary>
/// Holds the last known price of everything, and fetches newer ones in the background, with whatever the player
/// is looking at first. Safe to read from any thread.
/// </summary>
public sealed class PriceBook(IPriceRepository repository, Func<IPriceSource> chooseSource, IClock clock) : IDisposable
{
    private const int RequestsAtOnce = 4;
    private static readonly TimeSpan FreshFor = TimeSpan.FromMinutes(30);

    private readonly Lock gate = new();
    private readonly Lock saving = new();
    private readonly ConcurrentDictionary<(MarketScope Scope, uint ItemId), PriceCheck> checks = new();
    private readonly ConcurrentDictionary<(MarketScope Scope, uint ItemId), bool> loading = new();
    private readonly Dictionary<MarketScope, Dictionary<uint, PriceRequest>> waiting = [];
    private IReadOnlyList<PriceNeeds> needs = [];
    private volatile HashSet<uint> wantedFirst = [];
    private CancellationTokenSource? running;
    private Task work = Task.CompletedTask;

    /// <summary>Raised on a background thread after each batch arrives or fails.</summary>
    public event Action? Updated;

    public bool IsRefreshing => !loading.IsEmpty;

    /// <summary>The newest price that has arrived. Null when none ever has.</summary>
    public DateTimeOffset? LastUpdatedAt { get; private set; }

    /// <summary>Switches to these places and items, and reads their saved prices. Stops any refresh that's running.</summary>
    public void Use(IReadOnlyList<PriceNeeds> newNeeds)
    {
        ArgumentNullException.ThrowIfNull(newNeeds);

        Stop();
        checks.Clear();
        LastUpdatedAt = null;
        foreach (var scope in newNeeds.Select(need => need.Scope).Distinct())
        {
            foreach (var check in repository.Load(scope))
                Keep(check);
        }

        lock (gate)
            needs = newNeeds;
        Updated?.Invoke();
    }

    public MarketSnapshot? Find(MarketScope scope, uint itemId) =>
        checks.TryGetValue((scope, itemId), out var check) && check.LastSuccessAt is not null ? check.Market : null;

    public PriceState StateOf(MarketScope scope, uint itemId) =>
        loading.ContainsKey((scope, itemId)) ? PriceState.Loading
        : checks.TryGetValue((scope, itemId), out var check) && !check.LastAttemptOk ? PriceState.NotUpdated
        : PriceState.Current;

    /// <summary>Puts these items at the front of whatever is still waiting.</summary>
    public void Prioritize(IEnumerable<uint> itemIds) => wantedFirst = [.. itemIds];

    /// <param name="evenIfFresh">True when the player asked. Otherwise only old and missing prices are fetched.</param>
    /// <returns>A task that ends when everything has been tried. It never throws.</returns>
    public Task Refresh(bool evenIfFresh)
    {
        lock (gate)
        {
            foreach (var need in needs)
            {
                var queue = waiting.TryGetValue(need.Scope, out var existing) ? existing : waiting[need.Scope] = [];
                foreach (var item in need.Items)
                {
                    if ((!evenIfFresh && IsFresh(need.Scope, item.ItemId)) || !loading.TryAdd((need.Scope, item.ItemId), true))
                        continue;
                    queue[item.ItemId] = item;
                }
            }

            if (running is not null || loading.IsEmpty)
                return work;

            running = new CancellationTokenSource();
            var cancellation = running.Token;
            var source = chooseSource();
            work = Task.Run(() => Task.WhenAll(Enumerable.Range(0, RequestsAtOnce).Select(_ => Work(source, cancellation))), CancellationToken.None)
                .ContinueWith(_ => Finish(cancellation), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
            return work;
        }
    }

    /// <summary>Gives up on everything that's still waiting. Prices that already arrived stay.</summary>
    public void Stop()
    {
        CancellationTokenSource? stopping;
        lock (gate)
        {
            stopping = running;
            running = null;
            waiting.Clear();
            loading.Clear();
        }

        stopping?.Cancel();
        stopping?.Dispose();
    }

    public void Dispose()
    {
        Stop();
        work.Wait(TimeSpan.FromSeconds(5));
    }

    private bool IsFresh(MarketScope scope, uint itemId) =>
        checks.TryGetValue((scope, itemId), out var check)
        && check.LastAttemptOk
        && clock.Now - check.LastAttemptAt < FreshFor;

    private async Task Work(IPriceSource source, CancellationToken cancellation)
    {
        while (TakeBatch(source.ItemsPerRequest) is { } batch)
        {
            IReadOnlyList<PriceResult> results;
            try
            {
                results = await source.ReadAsync(batch.Scope, batch.Items, cancellation).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception)
            {
                // A source that breaks its promise not to throw counts as a batch that couldn't be read.
                results = [];
            }

            if (!Record(batch, results, cancellation))
                return;
            Updated?.Invoke();
        }
    }

    private PriceNeeds? TakeBatch(int size)
    {
        lock (gate)
        {
            var next = waiting
                .Where(entry => entry.Value.Count > 0)
                .OrderByDescending(entry => entry.Value.Keys.Any(wantedFirst.Contains))
                .FirstOrDefault();
            if (next.Key is null)
                return null;

            var items = next.Value.Values.OrderByDescending(item => wantedFirst.Contains(item.ItemId)).Take(size).ToList();
            foreach (var item in items)
                next.Value.Remove(item.ItemId);
            return new PriceNeeds(next.Key, items);
        }
    }

    private bool Record(PriceNeeds batch, IReadOnlyList<PriceResult> results, CancellationToken cancellation)
    {
        var markets = results.ToDictionary(result => result.ItemId, result => result.Market);
        var now = clock.Now;
        var updated = new List<PriceCheck>(batch.Items.Count);
        lock (gate)
        {
            if (cancellation.IsCancellationRequested)
                return false;

            foreach (var item in batch.Items)
            {
                var key = (batch.Scope, item.ItemId);
                var last = checks.GetValueOrDefault(key);
                updated.Add(markets.GetValueOrDefault(item.ItemId) is { } market
                    ? new PriceCheck(item.ItemId, batch.Scope, now, now, true, market)
                    : new PriceCheck(item.ItemId, batch.Scope, last?.LastSuccessAt, now, false, last?.Market ?? MarketSnapshot.Empty));
                Keep(updated[^1]);
                loading.TryRemove(key, out _);
            }
        }

        // Outside the first lock, so a slow disk never holds up the window.
        lock (saving)
            repository.Save(updated);
        return true;
    }

    private void Keep(PriceCheck check)
    {
        checks[(check.Scope, check.ItemId)] = check;
        if (check.LastSuccessAt is { } at && (LastUpdatedAt is null || at > LastUpdatedAt))
            LastUpdatedAt = at;
    }

    private void Finish(CancellationToken finished)
    {
        bool more;
        lock (gate)
        {
            // A refresh that was stopped has already been cleaned up, and another may be running by now.
            if (finished.IsCancellationRequested || running is null)
                return;

            running.Dispose();
            running = null;
            more = waiting.Values.Any(queue => queue.Count > 0);
            if (!more)
                loading.Clear();
        }

        if (more)
            Refresh(evenIfFresh: false);
        Updated?.Invoke();
    }
}
