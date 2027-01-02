using System.Diagnostics;
using Dalamud.Plugin.Services;
using Stashcraft.Core.Crafting;
using Stashcraft.Core.Pricing;
using Stashcraft.Core.Storage;
using Stashcraft.Models;

namespace Stashcraft.Services;

/// <summary>Keeps the craft list up to date on a background thread, and only while a window needs it.</summary>
internal sealed class BoardWorker : IDisposable
{
    // Prices arrive in batches. Working the list out again for each one would be wasted effort.
    private static readonly TimeSpan PricePause = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(5);

    private readonly CraftBoard board;
    private readonly PriceBook prices;
    private readonly StashTracker stash;
    private readonly SettingsStore settings;
    private readonly IPluginLog log;
    private readonly SemaphoreSlim wake = new(0);
    private readonly CancellationTokenSource stopping = new();
    private readonly Task worker;
    private volatile bool isListOpen;
    private volatile bool isCollecting;
    private volatile bool hasNewPrices;
    private bool hasFailed;

    public BoardWorker(CraftBoard board, PriceBook prices, StashTracker stash, SettingsStore settings, IPluginLog log)
    {
        this.board = board;
        this.prices = prices;
        this.stash = stash;
        this.settings = settings;
        this.log = log;
        board.BuyIn(settings.Current.BuyingRegion);
        board.Changed += Wake;
        stash.Changed += Wake;
        prices.Updated += OnPricesUpdated;
        worker = Task.Run(Follow);
    }

    public bool IsListOpen => isListOpen;

    private bool IsNeeded => isListOpen || isCollecting;

    /// <summary>The list is on screen, so anything old is fetched again.</summary>
    public void Open()
    {
        isListOpen = true;
        Wake();
        Refresh(evenIfFresh: false);
    }

    public void Close()
    {
        isListOpen = false;
        prices.Stop();
    }

    public void StartCollecting(uint recipeId, CraftRoute route)
    {
        isCollecting = true;
        board.Collect(recipeId, route);
    }

    public void StopCollecting()
    {
        isCollecting = false;
        board.Collect(null);
    }

    /// <summary>Fetches every price again, then lists everything afresh if the player asked for that.</summary>
    public void RefreshPrices() => Refresh(evenIfFresh: true);

    public void Dispose()
    {
        board.Changed -= Wake;
        stash.Changed -= Wake;
        prices.Updated -= OnPricesUpdated;
        stopping.Cancel();

        // If it's stuck it may still use these, so they're only taken down once it has really stopped.
        if (!worker.Wait(StopWait))
            return;
        stopping.Dispose();
        wake.Dispose();
    }

    private void Refresh(bool evenIfFresh) => _ = RefreshThenRegenerate(evenIfFresh);

    private async Task RefreshThenRegenerate(bool evenIfFresh)
    {
        await prices.Refresh(evenIfFresh).ConfigureAwait(false);
        if (settings.Current.RegenerateOnRefresh && isListOpen)
            board.Regenerate();
    }

    private void Wake()
    {
        if (!stopping.IsCancellationRequested && wake.CurrentCount == 0)
            wake.Release();
    }

    private void OnPricesUpdated()
    {
        hasNewPrices = true;
        Wake();
    }

    private async Task Follow()
    {
        var sincePrices = Stopwatch.StartNew();
        try
        {
            while (true)
            {
                var pause = hasNewPrices && IsNeeded ? Later(PricePause - sincePrices.Elapsed) : Timeout.InfiniteTimeSpan;
                await wake.WaitAsync(pause, stopping.Token).ConfigureAwait(false);
                if (!IsNeeded)
                    continue;

                if (hasNewPrices && sincePrices.Elapsed >= PricePause)
                {
                    hasNewPrices = false;
                    sincePrices.Restart();
                    board.UseNewPrices();
                }

                await UpdateBoard().ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // The plugin is unloading.
        }
    }

    private async Task UpdateBoard()
    {
        try
        {
            await board.Update(stopping.Token).ConfigureAwait(false);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            if (!hasFailed)
                log.Error(error, "The craft list couldn't be worked out");
            hasFailed = true;
        }
    }

    private static TimeSpan Later(TimeSpan wait) => wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
}
