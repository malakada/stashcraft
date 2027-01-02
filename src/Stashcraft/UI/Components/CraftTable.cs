using System.Numerics;
using Dalamud.Bindings.ImGui;
using Stashcraft.Core.Catalog;
using Stashcraft.Core.Crafting;
using Stashcraft.Core.Pricing;
using Stashcraft.Models;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Components;

/// <summary>Where the list's columns are, measured from the left edge or back from the right one.</summary>
internal static class CraftColumns
{
    public const float IconX = 28;
    public const float NameX = 68;
    public const float ClassX = 448;
    public const float ClassNameX = 474;
    public const float SoldRight = 778;
    public const float ToSpendRight = 938;
    public const float ProfitFromRight = 44;
    public const float MarkFromRight = 25;
}

internal static class ColumnHeader
{
    private const float ArrowRoom = 12;

    private static readonly (CraftColumn Column, string Label, float X, Align Align)[] Columns =
    [
        (CraftColumn.Craft, "Craft", CraftColumns.IconX, Align.Left),
        (CraftColumn.Class, "Class", CraftColumns.ClassX, Align.Left),
        (CraftColumn.Sold, "Sold", CraftColumns.SoldRight, Align.Right),
        (CraftColumn.ToSpend, "To spend", CraftColumns.ToSpendRight, Align.Right),
        (CraftColumn.Profit, "Profit", 0, Align.Right),
    ];

    /// <returns>The column the player clicked.</returns>
    public static CraftColumn? Draw(Ui ui, Vector2 corner, float width, CraftOrder order)
    {
        var height = Theme.Px(Tokens.Size.ColumnHeader);
        var middle = corner.Y + (height / 2) + Theme.Px(1);
        CraftColumn? clicked = null;
        foreach (var (column, name, x, align) in Columns)
        {
            var isSorted = column == order.Column;
            var arrow = isSorted ? Theme.Px(ArrowRoom) : 0;
            var style = isSorted ? TextStyle.CaptionStrong : TextStyle.Caption;
            var size = new Vector2(ui.Measure(style, name).X + arrow, height);
            var at = column == CraftColumn.Profit ? corner.X + width - Theme.Px(CraftColumns.ProfitFromRight) : corner.X + Theme.Px(x);
            var left = align == Align.Right ? at - size.X : at;
            if (Ui.Hit($"column{(int)column}", new Vector2(left, corner.Y), size, out var isHovered))
                clicked = column;
            ui.Line(style, new Vector2(left, middle), name, isSorted || isHovered ? Tokens.Color.Chalk : Tokens.Color.Pewter);
            if (isSorted)
                Glyphs.Arrow(new Vector2(left + size.X - Theme.Px(ArrowRoom / 3), middle), Tokens.Color.Chalk, order.Descending);
        }

        InfoTip.Draw(ui, new Vector2(corner.X + Theme.Px(CraftColumns.SoldRight + 14), middle), "In past 30 days");
        Ui.Fill(corner + new Vector2(0, height - Theme.Px(1)), new Vector2(width, Theme.Px(1)), Tokens.Color.Rule);
        return clicked;
    }
}

internal static class InfoTip
{
    public static void Draw(Ui ui, Vector2 middle, string tip)
    {
        var reach = new Vector2(Theme.Px(12));
        var isHovered = ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(middle - reach, middle + reach);
        Glyphs.Info(middle, isHovered ? Tokens.Color.Chalk : Tokens.Color.ToolbarMuted);
        if (isHovered)
            ui.Tooltip(tip);
    }
}

/// <summary>What the player did in the list this frame.</summary>
/// <param name="Visible">The rows on screen, for fetching their prices first.</param>
internal sealed record CraftTableResult(uint? Toggled, CraftRoute? Route, bool FindMaterials, Range Visible);

/// <summary>The list of crafts. Only what's on screen is drawn, so its length costs nothing.</summary>
internal static class CraftTable
{
    private const float IconSize = 26;
    private const float ClassIconSize = 17;
    private const float NameRoom = 365;

    public static CraftTableResult Draw(
        Ui ui,
        Vector2 corner,
        Vector2 size,
        IReadOnlyList<CraftAppraisal> rows,
        OpenCraft? opened,
        Func<CraftAppraisal, PriceState> stateOf,
        Func<PartRow, PriceState> stateOfPart)
    {
        ImGui.SetCursorScreenPos(corner);
        ImGui.BeginChild("crafts", size);
        try
        {
            return DrawRows(ui, corner, size, rows, opened, stateOf, stateOfPart);
        }
        finally
        {
            ImGui.EndChild();
        }
    }

    /// <returns>The height of every row, with the open one at its full size.</returns>
    public static float HeightOf(IReadOnlyList<CraftAppraisal> rows, OpenCraft? opened)
    {
        var rowHeight = Theme.Px(Tokens.Size.Row);
        var isOpen = opened is not null && IndexOf(rows, opened.Craft.Recipe.Id) >= 0;
        return (rows.Count * rowHeight) + (isOpen ? OpenCraftPanel.HeightOf(opened!) - rowHeight : 0);
    }

    private static CraftTableResult DrawRows(
        Ui ui,
        Vector2 corner,
        Vector2 size,
        IReadOnlyList<CraftAppraisal> rows,
        OpenCraft? opened,
        Func<CraftAppraisal, PriceState> stateOf,
        Func<PartRow, PriceState> stateOfPart)
    {
        var rowHeight = Theme.Px(Tokens.Size.Row);
        var openIndex = opened is null ? -1 : IndexOf(rows, opened.Craft.Recipe.Id);
        var openHeight = openIndex < 0 ? rowHeight : OpenCraftPanel.HeightOf(opened!);

        // ImGui takes the scroll range from where the cursor has been.
        ImGui.SetCursorPos(new Vector2(0, Math.Max(0, HeightOf(rows, opened) - 1)));
        ImGui.Dummy(Vector2.One);

        var scroll = ImGui.GetScrollY();
        var first = Math.Clamp(RowAt(scroll), 0, Math.Max(0, rows.Count - 1));
        var last = first;
        uint? toggled = null;
        var panel = new OpenCraftResult(false, null, false);
        for (var i = first; i < rows.Count; i++)
        {
            var top = TopOf(i);
            if (top >= scroll + size.Y)
                break;

            last = i + 1;
            var at = new Vector2(corner.X, corner.Y + top - scroll);
            if (i == openIndex)
            {
                panel = OpenCraftPanel.Draw(ui, at, size.X, opened!, stateOf(rows[i]), stateOfPart);
                if (panel.Close)
                    toggled = rows[i].Recipe.Id;
            }
            else if (DrawRow(ui, at, size.X, rowHeight, rows[i], stateOf(rows[i])))
            {
                toggled = rows[i].Recipe.Id;
            }
        }

        return new CraftTableResult(toggled, panel.Route, panel.FindMaterials, first..Math.Min(last, rows.Count));

        float TopOf(int index) => (index * rowHeight) + (openIndex >= 0 && index > openIndex ? openHeight - rowHeight : 0);

        int RowAt(float y) => openIndex >= 0 && y >= TopOf(openIndex)
            ? Math.Max(openIndex, (int)((y - openHeight + rowHeight) / rowHeight))
            : (int)(y / rowHeight);
    }

    private static int IndexOf(IReadOnlyList<CraftAppraisal> rows, uint recipeId)
    {
        for (var i = 0; i < rows.Count; i++)
        {
            if (rows[i].Recipe.Id == recipeId)
                return i;
        }

        return -1;
    }

    private static bool DrawRow(Ui ui, Vector2 corner, float width, float height, CraftAppraisal craft, PriceState state)
    {
        var clicked = Ui.Hit($"craft{craft.Recipe.Id}", corner, new Vector2(width - Theme.Px(CraftColumns.ProfitFromRight), height), out var isHovered);
        if (isHovered)
            Ui.Fill(corner, new Vector2(width, height), Tokens.Color.Toolbar);

        var middle = corner.Y + (height / 2);
        var icon = Theme.Px(IconSize);
        ui.Icons.DrawItem(Ui.Draw, craft.Item.IconId, new Vector2(corner.X + Theme.Px(CraftColumns.IconX), MathF.Round(middle - (icon / 2))), icon);
        ui.Line(
            TextStyle.BodyMedium,
            new Vector2(corner.X + Theme.Px(CraftColumns.NameX), middle),
            craft.Item.Name,
            Tokens.Color.Chalk,
            room: Theme.Px(NameRoom));
        DrawClass(ui, corner.X, middle, craft.Recipe.Class, Text.Name(craft.Recipe.Class), TextStyle.Body, Tokens.Color.Pewter);
        ui.Line(
            TextStyle.Body, new Vector2(corner.X + Theme.Px(CraftColumns.SoldRight), middle), Text.Number(craft.Sale.SaleCount), Tokens.Color.Chalk, Align.Right);
        ui.Line(
            TextStyle.Body,
            new Vector2(corner.X + Theme.Px(CraftColumns.ToSpendRight), middle),
            Text.Number(craft.Cheapest.GilToSpend),
            craft.Cheapest.GilToSpend == 0 ? Tokens.Color.Pewter : Tokens.Color.Brass,
            Align.Right);
        ui.Line(
            TextStyle.RowProfit,
            new Vector2(corner.X + width - Theme.Px(CraftColumns.ProfitFromRight), middle),
            Text.Number(craft.Cheapest.Profit),
            Tokens.Color.Chalk,
            Align.Right);
        PriceMark.Draw(ui, new Vector2(corner.X + width - Theme.Px(CraftColumns.MarkFromRight), middle), state);
        return clicked;
    }

    internal static void DrawClass(Ui ui, float left, float middle, CraftClass craftClass, string label, TextStyle style, Vector4 color)
    {
        var size = Theme.Px(ClassIconSize);
        ui.Icons.DrawClass(Ui.Draw, craftClass, new Vector2(left + Theme.Px(CraftColumns.ClassX), MathF.Round(middle - (size / 2))), size);
        ui.Line(style, new Vector2(left + Theme.Px(CraftColumns.ClassNameX), middle), label, color);
    }
}
