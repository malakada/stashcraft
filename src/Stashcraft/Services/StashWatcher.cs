using System.Threading.Channels;
using Dalamud.Plugin.Services;
using Stashcraft.Core;
using Stashcraft.Core.Storage;

namespace Stashcraft.Services;

/// <summary>
/// Looks at the game's storage a few times a second, and hands copies to the tracker on a background thread.
/// Comparing and saving never hold up a frame.
/// </summary>
internal sealed class StashWatcher : IDisposable
{
    private static readonly TimeSpan ReadInterval = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(5);

    private readonly IFramework framework;
    private readonly IPluginLog log;
    private readonly IPlayerSource player;
    private readonly AdapterRegistry<IStockSource> sources;
    private readonly SettingsStore settings;
    private readonly StashTracker tracker;
    private readonly Task worker;

    // Only the newest look matters, so a slow save skips the ones in between.
    private readonly Channel<Look> looks = Channel.CreateBounded<Look>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    private TimeSpan sinceRead = ReadInterval;
    private bool hasFailedToRead;
    private bool hasFailedToSave;

    public StashWatcher(
        IFramework framework,
        IPluginLog log,
        IPlayerSource player,
        AdapterRegistry<IStockSource> sources,
        SettingsStore settings,
        StashTracker tracker)
    {
        this.framework = framework;
        this.log = log;
        this.player = player;
        this.sources = sources;
        this.settings = settings;
        this.tracker = tracker;
        worker = Task.Run(Follow);
        framework.Update += OnUpdate;
    }

    public void Dispose()
    {
        framework.Update -= OnUpdate;
        looks.Writer.Complete();
        worker.Wait(StopWait);
    }

    private static bool IsBag(StorageKind kind) =>
        kind is StorageKind.Bags or StorageKind.Saddlebag or StorageKind.PremiumSaddlebag;

    private void OnUpdate(IFramework updated)
    {
        sinceRead += updated.UpdateDelta;
        if (sinceRead < ReadInterval)
            return;

        sinceRead = TimeSpan.Zero;
        try
        {
            var who = player.Read();
            looks.Writer.TryWrite(new Look(who, who is null ? [] : ReadStock()));
        }
        catch (Exception error)
        {
            if (!hasFailedToRead)
                log.Error(error, "Storage couldn't be read");
            hasFailedToRead = true;
        }
    }

    private List<StockReading> ReadStock()
    {
        var bags = sources.Choose(settings.Current.BagsSource);
        var others = sources.Choose(settings.Current.RetainersSource);
        if (ReferenceEquals(bags, others))
            return [.. bags.Read()];
        return
        [
            .. bags.Read().Where(reading => IsBag(reading.Id.Kind)),
            .. others.Read().Where(reading => !IsBag(reading.Id.Kind)),
        ];
    }

    private async Task Follow()
    {
        await foreach (var look in looks.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                tracker.Observe(look.Player, look.Readings);
            }
            catch (Exception error)
            {
                if (!hasFailedToSave)
                    log.Error(error, "Storage couldn't be saved");
                hasFailedToSave = true;
            }
        }
    }

    private sealed record Look(PlayerInfo? Player, IReadOnlyList<StockReading> Readings);
}
