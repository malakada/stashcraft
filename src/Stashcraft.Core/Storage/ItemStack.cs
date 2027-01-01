namespace Stashcraft.Core.Storage;

/// <summary>One stack of an item, in the slot where the player sees it.</summary>
public sealed record ItemStack(uint ItemId, bool IsHighQuality, int Quantity, VisibleSlot Location);
