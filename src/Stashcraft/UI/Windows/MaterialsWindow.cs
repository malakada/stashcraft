using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using Stashcraft.Core.Crafting;
using Stashcraft.Models;
using Stashcraft.Services;
using Stashcraft.UI.Components;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Windows;

/// <summary>"Find my materials": stays over the game while the player walks between retainers.</summary>
internal sealed class MaterialsWindow : PluginWindow
{
    private const float Padding = 26;
    private const float TopPadding = 16;
    private const float BottomPadding = 20;
    private const float NameHeight = 34;

    private readonly CraftBoard board;
    private readonly BoardWorker worker;

    public MaterialsWindow(Ui ui, IPluginLog log, CraftBoard board, BoardWorker worker, SettingsStore settings)
        : base("Find my materials###stashcraft-materials", ui, log, Tokens.Color.Lining, hasBorder: true, Tokens.Size.FloatWidth, settings)
    {
        this.board = board;
        this.worker = worker;
        RespectCloseHotkey = false;
    }

    protected override float LowestHeight => 240;

    public void Show(uint recipeId, CraftRoute route)
    {
        worker.StartCollecting(recipeId, route);
        IsOpen = true;
        BringToFront();
    }

    public override void OnClose() => worker.StopCollecting();

    protected override float? DrawContent(Vector2 corner, Vector2 size)
    {
        if (TitleBar.Draw(Ui, "Find my materials"))
            IsOpen = false;
        if (board.Collecting is not { } craft)
            return null;

        var top = Theme.Px(Tokens.Size.TitleBar);
        ImGui.SetCursorScreenPos(corner + new Vector2(0, top));
        ImGui.BeginChild("materials", size - new Vector2(0, top));
        try
        {
            var at = ImGui.GetCursorScreenPos() + new Vector2(Theme.Px(Padding), Theme.Px(TopPadding));
            var width = size.X - Theme.Px(Padding * 2);
            Ui.Line(TextStyle.CraftName, at + new Vector2(0, Theme.Px(NameHeight / 2)), craft.Craft.Item.Name, Tokens.Color.Chalk, room: width);
            var height = MaterialList.Draw(Ui, at + new Vector2(0, Theme.Px(NameHeight)), width, craft);

            // Tells ImGui how far the list goes, so it can scroll.
            var total = height + Theme.Px(NameHeight + TopPadding + BottomPadding);
            ImGui.SetCursorPos(new Vector2(0, total - 1));
            ImGui.Dummy(Vector2.One);
            return top + total;
        }
        finally
        {
            ImGui.EndChild();
        }
    }
}
