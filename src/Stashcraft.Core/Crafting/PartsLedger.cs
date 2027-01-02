namespace Stashcraft.Core.Crafting;

/// <summary>
/// What one plan has used so far, so nothing is counted twice. A plan tries a choice, and can take it back
/// and put it in place again without working it out a second time.
/// </summary>
internal sealed class PartsLedger(IReadOnlyDictionary<uint, int> owned)
{
    private readonly Dictionary<uint, int> used = [];
    private readonly Dictionary<uint, int> leftovers = [];
    private readonly Dictionary<uint, int> bought = [];
    private readonly List<Change> changes = [];

    public int Checkpoint => changes.Count;

    public int TakeOwned(uint itemId, int wanted)
    {
        var alreadyUsed = used.GetValueOrDefault(itemId);
        var taken = Math.Clamp(owned.GetValueOrDefault(itemId) - alreadyUsed, 0, wanted);
        Set(used, itemId, alreadyUsed + taken);
        return taken;
    }

    public int TakeLeftovers(uint itemId, int wanted)
    {
        var available = leftovers.GetValueOrDefault(itemId);
        var taken = Math.Min(available, wanted);
        Set(leftovers, itemId, available - taken);
        return taken;
    }

    public void AddLeftovers(uint itemId, int quantity) =>
        Set(leftovers, itemId, leftovers.GetValueOrDefault(itemId) + quantity);

    public int Bought(uint itemId) => bought.GetValueOrDefault(itemId);

    public void AddBought(uint itemId, int quantity) => Set(bought, itemId, Bought(itemId) + quantity);

    public IReadOnlyList<Change> RollBack(int checkpoint)
    {
        var undone = changes.GetRange(checkpoint, changes.Count - checkpoint);
        for (var i = undone.Count - 1; i >= 0; i--)
            undone[i].Counts[undone[i].ItemId] = undone[i].Before;
        changes.RemoveRange(checkpoint, undone.Count);
        return undone;
    }

    public void Reapply(IReadOnlyList<Change> undone)
    {
        foreach (var change in undone)
            Set(change.Counts, change.ItemId, change.After);
    }

    private void Set(Dictionary<uint, int> counts, uint itemId, int after)
    {
        var before = counts.GetValueOrDefault(itemId);
        if (before == after)
            return;

        counts[itemId] = after;
        changes.Add(new Change(counts, itemId, before, after));
    }

    internal readonly record struct Change(Dictionary<uint, int> Counts, uint ItemId, int Before, int After);
}
