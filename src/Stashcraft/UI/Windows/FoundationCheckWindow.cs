using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using Stashcraft.Core.Storage;
using Stashcraft.Diagnostics;
using Stashcraft.UI.Components;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Windows;

/// <summary>Milestone 0 only: puts the three risky parts on screen so they can be checked against the game.</summary>
internal sealed class FoundationCheckWindow : Window
{
    private static readonly (TextStyle Style, string Text)[] Samples =
    [
        (TextStyle.Welcome, "Stashcraft"),
        (TextStyle.Heading, "Open your storage"),
        (TextStyle.OpenProfit, "1,234,567 gil"),
        (TextStyle.RowProfit, "89,012 gil"),
        (TextStyle.AppName, "Stashcraft"),
        (TextStyle.CraftName, "Größe, Épée, 木人, Glaïeul"),
        (TextStyle.Body, "Body: Größe, Épée, œuf, 木人 and カララント sit on one line"),
        (TextStyle.BodyStrong, "Strong: Größe, Épée, œuf, 木人 and カララント sit on one line"),
        (TextStyle.Control, "Control: Find my materials"),
        (TextStyle.Caption, "Caption: Retainer 4, bag 1 (6)"),
    ];

    private readonly FoundationCheckModel model;
    private readonly FontBook fonts;
    private readonly BagGrid bagGrid;
    private readonly IPluginLog log;
    private bool drawFailed;

    public FoundationCheckWindow(FoundationCheckModel model, FontBook fonts, BagGrid bagGrid, IPluginLog log)
        : base("Stashcraft milestone 0###StashcraftFoundationCheck")
    {
        this.model = model;
        this.fonts = fonts;
        this.bagGrid = bagGrid;
        this.log = log;
        Size = new Vector2(Tokens.Size.MainWindowWidth, Tokens.Size.MainWindowHeight);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void OnOpen() => model.IsWatching = true;

    public override void OnClose() => model.IsWatching = false;

    public override void PreDraw() => Theme.PushWindow();

    public override void PostDraw() => Theme.PopWindow();

    public override void Draw()
    {
        if (drawFailed)
            return;

        try
        {
            DrawStatus();
            foreach (var storage in model.Storages)
                DrawStorage(storage);
            DrawSamples();
        }
        catch (Exception error)
        {
            drawFailed = true;
            log.Error(error, "Drawing the check window failed, so it has stopped drawing");
        }
    }

    private void DrawStatus()
    {
        using var font = fonts.Use(TextStyle.Body);
        ImGui.TextWrapped(model.DatabaseStatus);
        ImGui.TextWrapped(FontStatus());
    }

    private string FontStatus()
    {
        if (fonts.LoadError is { } error)
            return $"Fonts failed: {error.Message}";
        return fonts.IsReady
            ? $"Fonts ready at {ImGuiHelpers.GlobalScale:P0}, in {fonts.TextureCount} textures."
            : "Fonts are building";
    }

    private void DrawStorage(StorageView storage)
    {
        ImGui.Separator();
        using (fonts.Use(TextStyle.BodyStrong))
            ImGui.TextUnformatted(storage.Name);
        ImGui.SameLine();
        using (fonts.Use(TextStyle.Body))
            ImGui.TextUnformatted(storage.Status);
        if (storage.Items.Count == 0)
            return;

        VisibleSlot? hovered = null;
        for (var bag = 1; bag <= storage.Layout.BagCount; bag++)
        {
            if (bag > 1)
                ImGui.SameLine();
            ImGui.BeginGroup();
            using (fonts.Use(TextStyle.Caption))
                ImGui.TextUnformatted($"Bag {bag}");
            hovered = bagGrid.Draw(bag, storage.Layout.SlotsPerBag, storage.Items) ?? hovered;
            ImGui.EndGroup();
        }

        if (hovered is { } slot && ImGui.IsWindowHovered())
            DrawTooltip(slot, storage.Items.GetValueOrDefault(slot));
    }

    private void DrawTooltip(VisibleSlot slot, SlotView? item)
    {
        using var font = fonts.Use(TextStyle.Body);
        ImGui.BeginTooltip();
        ImGui.TextUnformatted($"Bag {slot.Bag}, slot {slot.Slot}");
        ImGui.TextUnformatted(item is null
            ? "Empty"
            : $"{item.Name}{(item.IsHighQuality ? " (high quality)" : string.Empty)}, {item.Quantity}");
        ImGui.EndTooltip();
    }

    private void DrawSamples()
    {
        ImGui.Separator();
        foreach (var (style, text) in Samples)
        {
            using (fonts.Use(style))
                ImGui.TextUnformatted(text);
        }
    }
}
