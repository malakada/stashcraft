using System.Diagnostics.CodeAnalysis;

namespace Stashcraft.Core.Storage;

/// <summary>Where the game keeps an item in memory. Both numbers start at 0.</summary>
public readonly record struct StoredSlot(int Page, int Slot);

/// <summary>Where the player sees an item. Both numbers start at 1, as in "bag 1".</summary>
public readonly record struct VisibleSlot(int Bag, int Slot);

/// <summary>
/// Translates stored slots to the slots the player sees. The game keeps items where they first landed and
/// holds a separate list of what to show in each position, so sorting a bag only changes that list.
/// </summary>
public sealed class SlotMap
{
    private readonly Dictionary<StoredSlot, VisibleSlot> visibleByStored;

    private SlotMap(Dictionary<StoredSlot, VisibleSlot> visibleByStored) => this.visibleByStored = visibleByStored;

    /// <param name="displayOrder">The stored slot shown at each position, first bag first.</param>
    /// <param name="layout">The bags those positions are split into.</param>
    /// <param name="map">The finished map, when the order fits the layout.</param>
    /// <returns>False when the order doesn't fill the layout exactly once, so a wrong map is never used.</returns>
    public static bool TryCreate(
        IReadOnlyList<StoredSlot> displayOrder,
        StorageLayout layout,
        [NotNullWhen(true)] out SlotMap? map)
    {
        ArgumentNullException.ThrowIfNull(displayOrder);
        ArgumentNullException.ThrowIfNull(layout);

        map = null;
        if (displayOrder.Count != layout.SlotCount)
            return false;

        var visibleByStored = new Dictionary<StoredSlot, VisibleSlot>(displayOrder.Count);
        for (var position = 0; position < displayOrder.Count; position++)
        {
            var visible = new VisibleSlot(
                (position / layout.SlotsPerBag) + 1,
                (position % layout.SlotsPerBag) + 1);
            if (!visibleByStored.TryAdd(displayOrder[position], visible))
                return false;
        }

        map = new SlotMap(visibleByStored);
        return true;
    }

    public bool TryLocate(StoredSlot stored, out VisibleSlot visible) =>
        visibleByStored.TryGetValue(stored, out visible);
}
