namespace Stashcraft.Core.Storage;

/// <summary>How many bags the game's own window shows for a storage, and how many slots are in each.</summary>
public sealed record StorageLayout(int BagCount, int SlotsPerBag)
{
    public static readonly StorageLayout PlayerBags = new(4, 35);
    public static readonly StorageLayout Saddlebag = new(2, 35);
    public static readonly StorageLayout Retainer = new(5, 35);

    public int SlotCount => BagCount * SlotsPerBag;
}
