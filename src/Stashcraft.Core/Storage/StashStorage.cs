namespace Stashcraft.Core.Storage;

public enum StorageKind
{
    Bags,
    Saddlebag,
    PremiumSaddlebag,
    Retainer,
    FreeCompanyChest,
}

/// <param name="GameRef">The retainer's or free company's ID, or empty for storage a character has only one of.</param>
public sealed record StorageId(StorageKind Kind, string GameRef = "");

/// <summary>One storage as it was last read.</summary>
/// <param name="Name">The retainer's own name. Empty for storage that has none.</param>
/// <param name="LastReadAt">Null when the player has it but has never opened it.</param>
public sealed record StashStorage(
    StorageId Id,
    string Name,
    DateTimeOffset? LastReadAt,
    IReadOnlyList<ItemStack> Stacks);
