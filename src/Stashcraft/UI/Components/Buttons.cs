using System.Numerics;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Components;

internal enum ButtonLook
{
    Filled,
    Outlined,
}

/// <summary>Everything that's just clicked. Each returns true on the frame it's clicked.</summary>
internal static class Buttons
{
    private const float SidePadding = 12;
    private const float IconGap = 9;
    private const float IconRoom = 15;
    private const float Border = 1.5f;
    private const float DisabledOpacity = 0.65f;

    public static Vector2 SizeOf(Ui ui, string label, bool hasGlyph = false) => new(
        ui.Measure(TextStyle.ControlStrong, label).X + Theme.Px(SidePadding * 2) + (hasGlyph ? Theme.Px(IconGap + IconRoom) : 0),
        Theme.Px(Tokens.Size.Button));

    /// <param name="glyph">A small drawing after the label.</param>
    /// <param name="whyNot">Why it can't be used now, shown on hover. Null when it can.</param>
    public static bool Draw(
        Ui ui,
        string id,
        Vector2 corner,
        string label,
        ButtonLook look,
        Action<Vector2, Vector4>? glyph = null,
        string? whyNot = null)
    {
        var size = SizeOf(ui, label, glyph is not null);
        var clicked = Ui.Hit(id, corner, size, out var isHovered, isEnabled: whyNot is null);
        var color = Tokens.Color.Chalk;
        if (whyNot is not null)
        {
            if (isHovered)
                ui.Tooltip(whyNot);
            color = Tokens.Color.Soft with { W = DisabledOpacity };
            Ui.Fill(corner, size, Tokens.Color.Pocket);
        }
        else if (look == ButtonLook.Filled)
        {
            Ui.Fill(corner, size, isHovered ? Tokens.Color.Soft : Tokens.Color.Chalk);
            color = Tokens.Color.Wool;
        }
        else
        {
            if (isHovered)
                Ui.Fill(corner, size, Tokens.Color.Chalk, 0.1f);
            Ui.Outline(corner, size, color, Theme.Line(Border));
        }

        var middle = corner.Y + (size.Y / 2);
        ui.Line(TextStyle.ControlStrong, new Vector2(corner.X + Theme.Px(SidePadding), middle), label, color);
        glyph?.Invoke(new Vector2(corner.X + size.X - Theme.Px(SidePadding + (IconRoom / 2)), middle), color);
        return clicked;
    }

    /// <summary>Underlined words. <paramref name="corner"/> is the top left, or the top right when aligned right.</summary>
    public static bool Link(Ui ui, string id, Vector2 corner, string label, Align align = Align.Left)
    {
        var size = ui.Measure(TextStyle.Control, label);
        if (align == Align.Right)
            corner.X -= size.X;
        var clicked = Ui.Hit(id, corner, size + new Vector2(0, Theme.Px(3)), out var isHovered);
        var color = isHovered ? Tokens.Color.Soft : Tokens.Color.Chalk;
        ui.Line(TextStyle.Control, corner + new Vector2(0, size.Y / 2), label, color);
        Ui.Fill(corner + new Vector2(0, size.Y + Theme.Px(1)), new Vector2(size.X, Theme.Line(Border)), color);
        return clicked;
    }

    /// <summary>A small drawing to click, with what it does on hover.</summary>
    public static bool Icon(Ui ui, string id, Vector2 middle, Action<Vector2, Vector4> glyph, string tip)
    {
        var size = new Vector2(Theme.Px(30));
        var clicked = Ui.Hit(id, middle - (size / 2), size, out var isHovered);
        if (isHovered)
            ui.Tooltip(tip);
        glyph(middle, isHovered ? Tokens.Color.Rose : Tokens.Color.Chalk);
        return clicked;
    }
}
