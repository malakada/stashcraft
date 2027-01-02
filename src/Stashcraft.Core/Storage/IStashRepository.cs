namespace Stashcraft.Core.Storage;

/// <summary>Keeps what each character's storage held when it was last read.</summary>
public interface IStashRepository
{
    IReadOnlyList<StashStorage> Load(ulong contentId);

    /// <summary>Replaces everything known about one storage, all at once.</summary>
    void Save(ulong contentId, uint homeWorldId, StashStorage storage);

    void Remove(ulong contentId, StorageId storage);
}
