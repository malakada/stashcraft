using System.Numerics;
using Dalamud.Plugin.Services;
using Stashcraft.Core.Catalog;
using Stashcraft.Models;
using Stashcraft.UI.Components;

namespace Stashcraft.UI.Windows;

/// <summary>Which classes to list crafts for.</summary>
internal sealed class ClassWindow : PluginWindow
{
    private const float Padding = 26;
    private const float LinkHeight = 22;
    private const float RowHeight = 50;
    private const float RowPitch = 54;
    private const float ColumnGap = 10;
    private const float RowPadding = 14;

    private static readonly CraftClass[] Classes = Enum.GetValues<CraftClass>();

    private readonly CraftBoard board;

    public ClassWindow(Ui ui, IPluginLog log, CraftBoard board)
        : base("Class###stashcraft-class", ui, log, Tokens.Color.Wool, hasBorder: true, Tokens.Size.FloatWidth)
    {
        this.board = board;
        RespectCloseHotkey = false;
    }

    protected override float? DrawContent(Vector2 corner, Vector2 size)
    {
        if (TitleBar.Draw(Ui, "Class"))
            IsOpen = false;

        var filter = board.Request.Filter;
        var top = Ui.At(corner, Padding, Tokens.Size.TitleBar + 18);
        var width = (size.X - Theme.Px((Padding * 2) + ColumnGap)) / 2;
        for (var i = 0; i < Classes.Length; i++)
        {
            var each = Classes[i];
            var cell = top + new Vector2(i % 2 * (width + Theme.Px(ColumnGap)), i / 2 * Theme.Px(RowPitch));
            var isOn = filter.Classes.Contains(each);
            if (isOn)
                Ui.Fill(cell, new Vector2(width, Theme.Px(RowHeight)), Tokens.Color.Pocket);
            if (Toggles.Checkbox(
                Ui, $"class{i}", cell + new Vector2(Theme.Px(RowPadding), 0), Theme.Px(RowHeight), Text.Name(each), isOn, craftClass: each))
            {
                board.Use(filter with { Classes = isOn ? filter.Classes.Remove(each) : filter.Classes.Add(each) });
            }
        }

        top.Y += (Classes.Length / 2 * Theme.Px(RowPitch)) + Theme.Px(Padding);
        if (Buttons.Link(Ui, "clear", top, "Clear"))
            board.Use(filter with { Classes = [] });
        return top.Y + Theme.Px(LinkHeight + Padding) - corner.Y;
    }
}
