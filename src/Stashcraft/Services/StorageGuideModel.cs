using Stashcraft.Core.Storage;
using Stashcraft.Models;

namespace Stashcraft.Services;

/// <summary>Keeps the storage guide in step with what's been read.</summary>
internal sealed class StorageGuideModel : IDisposable
{
    private readonly StashTracker stash;
    private volatile StorageGuide current;

    public StorageGuideModel(StashTracker stash)
    {
        this.stash = stash;
        current = StorageGuide.Create(stash.Current);
        stash.Changed += Update;
    }

    public StorageGuide Current => current;

    public void Dispose() => stash.Changed -= Update;

    private void Update() => current = StorageGuide.Create(stash.Current);
}
