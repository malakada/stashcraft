using System.Numerics;
using Dalamud.Bindings.ImGui;
using Stashcraft.Core.Catalog;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Components;

/// <summary>Settings and filters. Each returns true on the frame the player changes it.</summary>
internal static class Toggles
{
    private const float BoxSize = 20;
    private const float SmallBoxSize = 16;
    private const float LabelGap = 12;
    private const float SmallLabelGap = 9;
    private const float ClassIconSize = 20;
    private const float Border = 2;
    private const float SelectHeight = 36;

    /// <param name="corner">The top left of a row that's <paramref name="height"/> tall.</param>
    public static bool Checkbox(
        Ui ui, string id, Vector2 corner, float height, string label, bool isOn, bool isSmall = false, CraftClass? craftClass = null)
    {
        var box = Theme.Px(isSmall ? SmallBoxSize : BoxSize);
        var gap = Theme.Px(isSmall ? SmallLabelGap : LabelGap);
        var style = isSmall ? TextStyle.Caption : isOn ? TextStyle.BodyStrong : TextStyle.Body;
        var icon = craftClass is null ? 0 : Theme.Px(ClassIconSize) + gap;
        var size = new Vector2(box + gap + icon + ui.Measure(style, label).X, height);
        var clicked = Ui.Hit(id, corner, size, out var isHovered);

        var middle = corner.Y + (height / 2);
        var boxCorner = new Vector2(corner.X, MathF.Round(middle - (box / 2)));
        if (isOn)
        {
            Ui.Fill(boxCorner, new Vector2(box), Tokens.Color.Chalk);
            Glyphs.Check(boxCorner + new Vector2(box / 2), Tokens.Color.Wool, isSmall ? 0.48f : 0.6f, isSmall ? 2 : 2.6f);
        }
        else
        {
            Ui.Outline(boxCorner, new Vector2(box), isHovered ? Tokens.Color.Rose : Tokens.Color.Chalk, Theme.Line(Border));
        }

        if (craftClass is { } shown)
        {
            var iconSize = Theme.Px(ClassIconSize);
            ui.Icons.DrawClass(Ui.Draw, shown, new Vector2(corner.X + box + gap, MathF.Round(middle - (iconSize / 2))), iconSize);
        }

        ui.Line(style, new Vector2(corner.X + box + gap + icon, middle), label, Tokens.Color.Chalk);
        return clicked;
    }

    /// <summary>A label with a switch at the right end of the row. The whole row is clickable.</summary>
    public static bool Switch(Ui ui, string id, Vector2 corner, float width, string label, bool isOn)
    {
        var size = new Vector2(Theme.Px(46), Theme.Px(26));
        var clicked = Ui.Hit(id, corner, new Vector2(width, size.Y), out _);
        ui.Line(TextStyle.Body, corner + new Vector2(0, size.Y / 2), label, Tokens.Color.Chalk);

        var draw = Ui.Draw;
        var start = new Vector2(corner.X + width - size.X, corner.Y);
        var chalk = Theme.Packed(Tokens.Color.Chalk);
        if (isOn)
            draw.AddRectFilled(start, start + size, chalk, size.Y / 2);
        else
            draw.AddRect(start + Vector2.One, start + size - Vector2.One, chalk, size.Y / 2, ImDrawFlags.None, Theme.Px(2));
        draw.AddCircleFilled(
            start + new Vector2(Theme.Px(isOn ? 33 : 13), size.Y / 2),
            Theme.Px(7),
            isOn ? Theme.Packed(Tokens.Color.Wool) : chalk,
            24);
        return clicked;
    }

    /// <summary>A label with a drop-down at the right end of the row.</summary>
    /// <returns>The newly chosen place in the list, or null.</returns>
    public static int? Select(Ui ui, string id, Vector2 corner, float width, string label, IReadOnlyList<string> options, int chosen)
    {
        var size = new Vector2(Theme.Px(170), Theme.Px(SelectHeight));
        ui.Line(TextStyle.Body, corner + new Vector2(0, size.Y / 2), label, Tokens.Color.Chalk);

        var box = new Vector2(corner.X + width - size.X, corner.Y);
        if (Ui.Hit(id, box, size, out var isHovered))
            ImGui.OpenPopup(id);
        Ui.Outline(box, size, isHovered ? Tokens.Color.Rose : Tokens.Color.Chalk, Theme.Line(1.5f));
        ui.Line(TextStyle.Control, box + new Vector2(Theme.Px(12), size.Y / 2), options[chosen], Tokens.Color.Chalk);
        Glyphs.Chevron(box + new Vector2(size.X - Theme.Px(18), size.Y / 2), Tokens.Color.Chalk);

        int? picked = null;
        ImGui.SetNextWindowPos(box + new Vector2(0, size.Y));
        if (!ImGui.BeginPopup(id))
            return picked;

        try
        {
            for (var i = 0; i < options.Count; i++)
            {
                var row = ImGui.GetWindowPos() + new Vector2(0, i * size.Y);
                if (Ui.Hit(options[i], row, size, out var isRowHovered))
                {
                    picked = i;
                    ImGui.CloseCurrentPopup();
                }

                if (isRowHovered)
                    Ui.Fill(row, size, Tokens.Color.Facing);
                ui.Line(
                    i == chosen ? TextStyle.ControlStrong : TextStyle.Control,
                    row + new Vector2(Theme.Px(12), size.Y / 2),
                    options[i],
                    Tokens.Color.Chalk);
            }
        }
        finally
        {
            ImGui.EndPopup();
        }

        return picked;
    }
}
