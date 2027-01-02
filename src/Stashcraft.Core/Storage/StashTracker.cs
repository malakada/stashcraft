namespace Stashcraft.Core.Storage;

/// <summary>What's known about the player's storage at one moment.</summary>
/// <param name="Open">The storages the game is showing now, and whether they can be read.</param>
public sealed record Stash(PlayerInfo Player, PlayerStock Stock, IReadOnlyDictionary<StorageId, StockState> Open);

/// <summary>
/// Keeps the saved copy of the player's storage up to date with what the game shows.
/// Call <see cref="Observe"/> from one thread at a time, off the game's own thread.
/// </summary>
public sealed class StashTracker(IStashRepository repository, IClock clock)
{
    private static readonly TimeSpan RefreshReadTimeAfter = TimeSpan.FromMinutes(1);

    private readonly Dictionary<StorageId, StashStorage> storages = [];
    private readonly Dictionary<StorageId, IReadOnlyList<ItemStack>> unconfirmed = [];
    private volatile Stash? current;

    /// <summary>Raised after <see cref="Current"/> changes, on the thread that observed it.</summary>
    public event Action? Changed;

    /// <summary>Null while nobody is logged in.</summary>
    public Stash? Current => current;

    public void Observe(PlayerInfo? player, IReadOnlyList<StockReading> readings)
    {
        ArgumentNullException.ThrowIfNull(readings);

        var before = current;
        if (player is null)
        {
            storages.Clear();
            unconfirmed.Clear();
            if (before is null)
                return;

            current = null;
            Changed?.Invoke();
            return;
        }

        var stockChanged = false;
        if (before?.Player.ContentId != player.ContentId)
        {
            storages.Clear();
            unconfirmed.Clear();
            foreach (var storage in repository.Load(player.ContentId))
                storages[storage.Id] = storage;
            stockChanged = true;
        }

        // The list of retainers goes away when the player leaves the bell, but who they are doesn't.
        if (player.Retainers is null && before?.Player.ContentId == player.ContentId)
            player = player with { Retainers = before.Player.Retainers };

        stockChanged |= MatchRetainers(player);
        foreach (var reading in readings)
            stockChanged |= Apply(player, reading);

        var open = readings
            .Where(reading => reading.State != StockState.NotOpen)
            .ToDictionary(reading => reading.Id, reading => reading.State);
        if (!stockChanged && before is not null && player.IsSameAs(before.Player) && IsSame(open, before.Open))
            return;

        var stock = stockChanged || before is null ? new PlayerStock([.. storages.Values.OrderBy(Order)]) : before.Stock;
        current = new Stash(player, stock, open);
        Changed?.Invoke();
    }

    private static (StorageKind Kind, string Name, string GameRef) Order(StashStorage storage) =>
        (storage.Id.Kind, storage.Name, storage.Id.GameRef);

    private static bool IsSame(Dictionary<StorageId, StockState> open, IReadOnlyDictionary<StorageId, StockState> before) =>
        open.Count == before.Count
        && open.All(entry => before.TryGetValue(entry.Key, out var state) && state == entry.Value);

    /// <summary>Adds retainers that are new, renames those that changed, and forgets those that are gone.</summary>
    private bool MatchRetainers(PlayerInfo player)
    {
        if (player.Retainers is not { Count: > 0 } retainers)
            return false;

        var changed = false;
        foreach (var retainer in retainers)
        {
            var id = new StorageId(StorageKind.Retainer, retainer.Id);
            var known = storages.GetValueOrDefault(id);
            if (known?.Name == retainer.Name)
                continue;

            Save(player, known is null ? new StashStorage(id, retainer.Name, null, []) : known with { Name = retainer.Name });
            changed = true;
        }

        foreach (var gone in storages.Keys
            .Where(id => id.Kind == StorageKind.Retainer && retainers.All(retainer => retainer.Id != id.GameRef))
            .ToList())
        {
            repository.Remove(player.ContentId, gone);
            storages.Remove(gone);
            changed = true;
        }

        return changed;
    }

    private bool Apply(PlayerInfo player, StockReading reading)
    {
        if (reading.State != StockState.Read)
        {
            unconfirmed.Remove(reading.Id);
            return false;
        }

        var known = storages.GetValueOrDefault(reading.Id);
        var isUnchanged = known?.LastReadAt is not null && known.Stacks.SequenceEqual(reading.Stacks);
        if (isUnchanged && clock.Now - known!.LastReadAt < RefreshReadTimeAfter)
        {
            unconfirmed.Remove(reading.Id);
            return false;
        }

        // The game fills a storage in over a few frames. Two readings that agree mean it has finished.
        if (!isUnchanged && !(unconfirmed.TryGetValue(reading.Id, out var last) && last.SequenceEqual(reading.Stacks)))
        {
            unconfirmed[reading.Id] = reading.Stacks;
            return false;
        }

        unconfirmed.Remove(reading.Id);
        Save(player, new StashStorage(reading.Id, known?.Name ?? string.Empty, clock.Now, reading.Stacks));
        return true;
    }

    private void Save(PlayerInfo player, StashStorage storage)
    {
        repository.Save(player.ContentId, player.HomeWorldId, storage);
        storages[storage.Id] = storage;
    }
}
