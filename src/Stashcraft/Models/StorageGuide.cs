using Stashcraft.Core.Storage;

namespace Stashcraft.Models;

internal enum GuideState
{
    NotOpened,
    Reading,
    Read,

    /// <summary>It's open, but its slots aren't laid out the way we expect.</summary>
    Unreadable,
}

/// <param name="Filled">The slots that hold something.</param>
internal sealed record GuideRow(string Name, GuideState State, string Status, StorageLayout Layout, IReadOnlySet<VisibleSlot> Filled);

/// <summary>What the storage guide shows: every storage the player has, and which have been read.</summary>
/// <param name="CanStart">Every retainer has been opened, so the list can count what they hold.</param>
internal sealed record StorageGuide(IReadOnlyList<GuideRow> Rows, string Progress, bool CanStart)
{
    public static StorageGuide Create(Stash? stash)
    {
        if (stash is null)
            return new StorageGuide([], "Log in to a character to start.", CanStart: false);

        var saved = stash.Stock.Storages.ToDictionary(storage => storage.Id);
        var ids = new List<StorageId> { new(StorageKind.Bags), new(StorageKind.Saddlebag) };
        var premium = new StorageId(StorageKind.PremiumSaddlebag);
        if (saved.ContainsKey(premium))
            ids.Add(premium);
        ids.AddRange(stash.Stock.Storages.Where(storage => storage.Id.Kind == StorageKind.Retainer).Select(storage => storage.Id));

        var rows = ids.Select(id => Row(id, saved.GetValueOrDefault(id), stash.Open.TryGetValue(id, out var state) ? state : null)).ToList();
        return new StorageGuide(rows, ProgressOf(rows, rows.Count(row => row.Name.Length > 0), stash), HasOpenedRetainers(stash));
    }

    private static bool HasOpenedRetainers(Stash stash)
    {
        var retainers = stash.Stock.Storages.Where(storage => storage.Id.Kind == StorageKind.Retainer).ToList();
        if (retainers.Count == 0)
            return stash.Player.Retainers is { Count: 0 };

        // One that can't be opened or read would keep the player here for good.
        var closed = (stash.Player.Retainers ?? []).Where(retainer => !retainer.CanOpen).Select(retainer => retainer.Id).ToHashSet();
        return retainers.TrueForAll(storage =>
            storage.LastReadAt is not null
            || closed.Contains(storage.Id.GameRef)
            || (stash.Open.TryGetValue(storage.Id, out var state) && state == StockState.Unreadable));
    }

    private static GuideRow Row(StorageId id, StashStorage? saved, StockState? open)
    {
        var state = open switch
        {
            StockState.Unreadable => GuideState.Unreadable,
            StockState.Busy => GuideState.Reading,
            StockState.Read when saved?.LastReadAt is null => GuideState.Reading,
            _ => saved?.LastReadAt is null ? GuideState.NotOpened : GuideState.Read,
        };
        var stacks = saved?.Stacks ?? [];
        var status = state switch
        {
            GuideState.NotOpened => "Not opened yet",
            GuideState.Reading => "Reading now",
            GuideState.Unreadable => "Couldn’t be read",
            _ => stacks.Count == 1 ? "1 stack read" : $"{stacks.Count} stacks read",
        };
        return new GuideRow(
            PartsView.StorageName(id, saved?.Name ?? string.Empty),
            state,
            status,
            LayoutOf(id.Kind),
            stacks.Select(stack => stack.Location).ToHashSet());
    }

    public static StorageLayout LayoutOf(StorageKind kind) => kind switch
    {
        StorageKind.Bags => StorageLayout.PlayerBags,
        StorageKind.Saddlebag or StorageKind.PremiumSaddlebag => StorageLayout.Saddlebag,
        _ => StorageLayout.Retainer,
    };

    private static string ProgressOf(List<GuideRow> rows, int total, Stash stash)
    {
        var read = rows.Count(row => row.State == GuideState.Read);
        if (stash.Player.Retainers is null && rows.TrueForAll(row => row.Layout != StorageLayout.Retainer))
            return $"{read} of {total} read. Your retainers show up here once you use a summoning bell.";
        return read == total
            ? "Everything is read."
            : $"{read} of {total} read.";
    }
}
