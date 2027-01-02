using System.Numerics;
using Dalamud.Bindings.ImGui;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Components;

/// <param name="Count">How many it lists, in a muted badge after the label. Null leaves the badge out.</param>
internal sealed record TabView(string Label, bool IsChosen, string? Count = null);

/// <summary>A box that opens a filter window. It turns bright while it's filtering.</summary>
internal sealed record FilterBoxView(string Label, bool IsFiltering);

/// <summary>What the player did in the toolbar this frame.</summary>
internal sealed record ToolbarResult(int? Tab, string? Search, int? Filter);

/// <summary>The raised band with the tabs, the search box and the filters.</summary>
internal sealed class Toolbar
{
    private const int LongestSearch = 60;
    private const float SidePadding = 28;
    private const float TabGap = 28;
    private const float Underline = 3;
    private const float BadgeGap = 8;
    private const float BadgeHeight = 20;
    private const float BadgePadding = 6;
    private const float SearchWidth = 210;
    private const float BoxGap = 10;
    private const float BoxPadding = 11;
    private const float ChevronRoom = 21;

    private string search = string.Empty;
    private bool isTyping;

    public ToolbarResult Draw(
        Ui ui, Vector2 corner, float width, IReadOnlyList<TabView> tabs, string searchHint, string searched, IReadOnlyList<FilterBoxView> filters)
    {
        var height = Theme.Px(Tokens.Size.Toolbar);
        Ui.Fill(corner, new Vector2(width, height), Tokens.Color.Toolbar);

        int? tab = null;
        var x = corner.X + Theme.Px(SidePadding);
        for (var i = 0; i < tabs.Count; i++)
        {
            var badgeX = ui.Measure(TextStyle.ControlStrong, tabs[i].Label).X + Theme.Px(BadgeGap);
            var badgeWidth = tabs[i].Count is { } count ? ui.Measure(TextStyle.CaptionStrong, count).X + Theme.Px(BadgePadding * 2) : 0;
            var size = new Vector2(badgeWidth > 0 ? badgeX + badgeWidth : badgeX - Theme.Px(BadgeGap), height);
            if (Ui.Hit($"tab{i}", new Vector2(x, corner.Y), size, out var isHovered) && !tabs[i].IsChosen)
                tab = i;
            ui.Line(
                tabs[i].IsChosen ? TextStyle.ControlStrong : TextStyle.Control,
                new Vector2(x, corner.Y + (height / 2)),
                tabs[i].Label,
                tabs[i].IsChosen || isHovered ? Tokens.Color.Chalk : Tokens.Color.ToolbarMuted);
            if (tabs[i].Count is { } shown)
                DrawBadge(ui, new Vector2(x + badgeX, corner.Y + (height / 2)), badgeWidth, shown);
            if (tabs[i].IsChosen)
                Ui.Fill(new Vector2(x, corner.Y + height - Theme.Px(Underline)), new Vector2(size.X, Theme.Px(Underline)), Tokens.Color.Chalk);
            x += size.X + Theme.Px(TabGap);
        }

        // The controls sit against the right edge, so they're placed from the last one back.
        int? filter = null;
        var boxHeight = Theme.Px(Tokens.Size.FilterControl);
        var top = corner.Y + MathF.Round((height - boxHeight) / 2);
        x = corner.X + width - Theme.Px(SidePadding);
        for (var i = filters.Count - 1; i >= 0; i--)
        {
            var size = new Vector2(
                ui.Measure(filters[i].IsFiltering ? TextStyle.ControlStrong : TextStyle.Control, filters[i].Label).X
                    + Theme.Px((BoxPadding * 2) + ChevronRoom),
                boxHeight);
            x -= size.X;
            if (DrawFilter(ui, $"filter{i}", new Vector2(x, top), size, filters[i]))
                filter = i;
            x -= Theme.Px(BoxGap);
        }

        var searchSize = new Vector2(Theme.Px(SearchWidth), boxHeight);
        return new ToolbarResult(tab, DrawSearch(ui, new Vector2(x - searchSize.X, top), searchSize, searchHint, searched), filter);
    }

    private static void DrawBadge(Ui ui, Vector2 middle, float width, string count)
    {
        var size = new Vector2(width, Theme.Px(BadgeHeight));
        Ui.Fill(middle - new Vector2(0, MathF.Round(size.Y / 2)), size, Tokens.Color.Facing);
        ui.Line(TextStyle.CaptionStrong, middle + new Vector2(size.X / 2, 0), count, Tokens.Color.ToolbarMuted, Align.Center);
    }

    private static bool DrawFilter(Ui ui, string id, Vector2 corner, Vector2 size, FilterBoxView box)
    {
        var clicked = Ui.Hit(id, corner, size, out var isHovered);
        Ui.Fill(corner, size, box.IsFiltering ? Tokens.Color.Chalk : Tokens.Color.Well);
        Ui.Outline(
            corner, size, box.IsFiltering || isHovered ? Tokens.Color.Chalk : Tokens.Color.ControlBorder, Theme.Line(1.5f));
        var color = box.IsFiltering ? Tokens.Color.Wool : Tokens.Color.Chalk;
        var middle = corner.Y + (size.Y / 2);
        ui.Line(box.IsFiltering ? TextStyle.ControlStrong : TextStyle.Control, new Vector2(corner.X + Theme.Px(BoxPadding), middle), box.Label, color);
        Glyphs.Chevron(new Vector2(corner.X + size.X - Theme.Px(BoxPadding + 6), middle), color);
        return clicked;
    }

    /// <returns>The new search when it changed.</returns>
    private string? DrawSearch(Ui ui, Vector2 corner, Vector2 size, string hint, string searched)
    {
        // Something else, such as "Clear the search", may have changed it.
        if (!isTyping)
            search = searched;

        var middle = corner.Y + (size.Y / 2);
        Ui.Fill(corner, size, Tokens.Color.Well);
        Ui.Outline(
            corner, size, isTyping || search.Length > 0 ? Tokens.Color.Chalk : Tokens.Color.ControlBorder, Theme.Line(1.5f));
        Glyphs.Magnifier(
            new Vector2(corner.X + Theme.Px(17), middle), search.Length > 0 ? Tokens.Color.Chalk : Tokens.Color.ToolbarMuted);

        using var font = ui.Use(Ui.StyleFor(TextStyle.Control, search.Length > 0 ? search : hint));
        var textHeight = ImGui.GetFontSize();
        ImGui.PushStyleColor(ImGuiCol.FrameBg, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.TextDisabled, Tokens.Color.ToolbarMuted);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f);
        ImGui.SetCursorScreenPos(new Vector2(corner.X + Theme.Px(33), MathF.Round(middle - (textHeight / 2))));
        ImGui.SetNextItemWidth(size.X - Theme.Px(62));
        var changed = ImGui.InputTextWithHint("##search", hint, ref search, LongestSearch);
        isTyping = ImGui.IsItemActive();
        ImGui.PopStyleVar(2);
        ImGui.PopStyleColor(2);

        if (search.Length > 0
            && Buttons.Icon(
                ui, "clear-search", new Vector2(corner.X + size.X - Theme.Px(16), middle), (at, color) => Glyphs.Close(at, color, 11), "Clear the search"))
        {
            search = string.Empty;
            return search;
        }

        return changed ? search : null;
    }
}
