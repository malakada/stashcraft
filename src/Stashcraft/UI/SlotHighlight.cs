using System.Numerics;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Interface.Textures;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using KamiToolKit;
using KamiToolKit.UI.Nodes;
using Stashcraft.Game;
using Stashcraft.Models;
using Stashcraft.Services;

namespace Stashcraft.UI;

/// <summary>
/// Lights up the slots to empty, in the game's own bags, for the crafts on screen. The outlines are part of the game's
/// window, so they move with it and other windows cover them. They only show: nothing about the slot itself changes.
/// </summary>
internal sealed class SlotHighlight : IDisposable
{
    private readonly CraftBoard board;
    private readonly BoardWorker worker;
    private readonly GameSlotFinder finder;
    private readonly SettingsStore settings;
    private readonly IFramework framework;
    private readonly IAddonLifecycle windows;
    private readonly ITextureProvider textures;
    private readonly IPluginLog log;

    // An outline stays with its slot, hidden when it isn't needed, until the game closes the window.
    private readonly Dictionary<(string Window, int Index), ImGuiImageNode> outlines = [];
    private readonly Lazy<byte[]> picture = new(SlotArt.Paint);
    private volatile bool isReady;
    private volatile bool isDisposed;
    private bool hasFailed;

    public SlotHighlight(
        CraftBoard board,
        BoardWorker worker,
        GameSlotFinder finder,
        SettingsStore settings,
        IDalamudPluginInterface pluginInterface,
        IFramework framework,
        IAddonLifecycle windows,
        ITextureProvider textures,
        IPluginLog log)
    {
        this.board = board;
        this.worker = worker;
        this.finder = finder;
        this.settings = settings;
        this.framework = framework;
        this.windows = windows;
        this.textures = textures;
        this.log = log;

        windows.RegisterListener(AddonEvent.PreFinalize, GameSlotFinder.Windows, OnWindowClosing);
        framework.Update += OnUpdate;
        _ = Start(pluginInterface);
    }

    /// <summary>Dalamud calls this on the game's thread, which is the only one that may touch the game's windows.</summary>
    public void Dispose()
    {
        isDisposed = true;
        framework.Update -= OnUpdate;
        windows.UnregisterListener(AddonEvent.PreFinalize, GameSlotFinder.Windows, OnWindowClosing);
        foreach (var outline in outlines.Values)
            outline.Dispose();
        outlines.Clear();
        if (isReady)
            KamiToolKitLibrary.Dispose();
    }

    private async Task Start(IDalamudPluginInterface pluginInterface)
    {
        try
        {
            var level = log.MinimumLogLevel;
            await KamiToolKitLibrary.InitializeAsync(pluginInterface, pluginInterface.InternalName).ConfigureAwait(false);
            log.MinimumLogLevel = level;
            if (isDisposed)
                await KamiToolKitLibrary.DisposeAsync().ConfigureAwait(false);
            else
                isReady = true;
        }
        catch (Exception error)
        {
            log.Error(error, "Slots can't be highlighted");
        }
    }

    private void OnUpdate(IFramework updated)
    {
        if (!isReady || hasFailed)
            return;

        try
        {
            Light();
        }
        catch (Exception error)
        {
            log.Error(error, "Slots couldn't be highlighted");
            hasFailed = true;
            foreach (var outline in outlines.Values)
                outline.IsVisible = false;
        }
    }

    private void Light()
    {
        var lit = new HashSet<(string, int)>();
        if (settings.Current.HighlightSlots)
        {
            var picks = board.Lit(worker.IsListOpen).SelectMany(craft => craft.Groups).SelectMany(group => group.Picks);
            foreach (var place in picks.SelectMany(material => finder.Find(material.Pick)))
            {
                if (lit.Add((place.Window, place.Index)))
                    Show(place);
            }
        }

        foreach (var (slot, outline) in outlines)
        {
            if (outline.IsVisible && !lit.Contains(slot))
                outline.IsVisible = false;
        }
    }

    private void Show(SlotPlace place)
    {
        var slot = (place.Window, place.Index);
        if (!outlines.TryGetValue(slot, out var outline))
            outlines[slot] = outline = Attach(place.Window);

        // The picture is painted for the size the game draws icons at.
        var margin = new Vector2(SlotArt.Margin) * place.Size / SlotArt.Icon;
        var (corner, size) = (place.Corner - margin, place.Size + (margin * 2));
        if (outline.Position != corner)
            outline.Position = corner;
        if (outline.Size != size)
            outline.Size = size;
        if (!outline.IsVisible)
            outline.IsVisible = true;
    }

    private unsafe ImGuiImageNode Attach(string window)
    {
        var outline = new ImGuiImageNode { FitTexture = true };
        outline.LoadTexture(textures.CreateFromRaw(
            RawImageSpecification.Bgra32(SlotArt.Pixels, SlotArt.Pixels), picture.Value, "Stashcraft slot outline"));
        outline.TextureSize = new Vector2(SlotArt.Pixels);
        outline.AttachNode(finder.Visible(window));
        return outline;
    }

    private void OnWindowClosing(AddonEvent type, AddonArgs args)
    {
        try
        {
            foreach (var slot in outlines.Keys.Where(slot => slot.Window == args.AddonName).ToList())
            {
                outlines[slot].Dispose();
                outlines.Remove(slot);
            }
        }
        catch (Exception error)
        {
            log.Error(error, "A slot outline couldn't be removed");
        }
    }
}
