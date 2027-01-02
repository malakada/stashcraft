using System.Numerics;
using Dalamud.Bindings.ImGui;
using Stashcraft.Core.Pricing;
using Stashcraft.Models;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Components;

/// <summary>
/// The flow from parts to the finished item. Solid chalk is owned, a stitched ribbon is crafted and an outlined
/// one is bought, so they can be told apart without color.
/// </summary>
internal static class CraftPath
{
    private const int CurveSteps = 32;
    private const float NameRoom = 192;
    private const float TextAbove = 10;
    private const float BoughtEdge = 3.5f;

    public static void Draw(Ui ui, Vector2 origin, OpenCraft craft, Func<PartRow, PriceState> stateOfPart)
    {
        var path = craft.Path;
        foreach (var ribbon in path.Ribbons)
            DrawRibbon(origin, ribbon);
        foreach (var step in path.Steps)
            DrawStep(ui, origin, step);
        for (var i = 0; i < craft.Parts.Rows.Count; i++)
            DrawPart(ui, origin, CraftPathLayout.RowCenter(i), craft.Parts.Rows[i], stateOfPart);

        Ui.Draw.AddRectFilled(
            Point(origin, CraftPathLayout.FinishX, path.FinishTop),
            Point(origin, CraftPathLayout.FinishX + CraftPathLayout.FinishWidth, path.FinishBottom),
            Theme.Packed(Tokens.Color.Chalk));
        DrawFinished(ui, origin, path.Height / 2, craft);
    }

    private static Vector2 Point(Vector2 origin, float x, float y) => origin + (new Vector2(x, y) * Theme.Scale);

    private static void DrawPart(Ui ui, Vector2 origin, float center, PartRow part, Func<PartRow, PriceState> stateOfPart)
    {
        var name = $"{Text.Number(part.Quantity)} {part.Name}";
        var room = Theme.Px(NameRoom);
        ui.Line(TextStyle.ControlStrong, Point(origin, 0, center - TextAbove), name, Tokens.Color.Chalk, room: room);
        var isBought = part.Source == PartSource.Bought;
        var width = ui.Line(
            TextStyle.Caption, Point(origin, 0, center + TextAbove), part.Detail, isBought ? Tokens.Color.BrassOnLining : Tokens.Color.Soft, room: room);
        if (isBought)
            PriceMark.Draw(ui, Point(origin, 0, center + TextAbove) + new Vector2(width + Theme.Px(14), 0), stateOfPart(part), 15);

        var corner = Point(origin, 0, center - 20);
        if (ImGui.IsWindowHovered()
            && ImGui.IsMouseHoveringRect(corner, corner + new Vector2(room, Theme.Px(20)))
            && ui.Measure(TextStyle.ControlStrong, name).X > room)
        {
            ui.Tooltip(name);
        }

        if (part.IsCollected)
            Glyphs.Check(Point(origin, CraftPathLayout.GridX + 12, center + 0.2f), Tokens.Color.Chalk, 1.28f);
        else if (part.Pick is { } pick)
        {
            var layout = StorageGuide.LayoutOf(pick.Storage.Kind);
            var middle = Point(origin, CraftPathLayout.GridX, center);
            BagStrip.One(middle - new Vector2(0, BagStrip.Height(BagStrip.Small, layout) / 2), layout, pick.Slots);
        }
    }

    private static void DrawStep(Ui ui, Vector2 origin, StepBar step)
    {
        var corner = Point(origin, step.X, step.Top);
        var size = Point(origin, step.X + CraftPathLayout.StepWidth, step.Bottom) - corner;
        Ui.Fill(corner, size, Tokens.Color.Rose);
        var inset = new Vector2(5 * Theme.Scale);
        if (size.Y > inset.Y * 3)
            Stitch.Box(corner + inset, size - (inset * 2), Tokens.Color.Lining, 6, 4);
        ui.Line(
            TextStyle.CaptionStrong,
            Point(origin, step.X + CraftPathLayout.StepWidth + 10, step.LabelBelow ? step.Bottom - 10 : step.Top + 8),
            step.Label,
            Tokens.Color.Chalk,
            room: step.LabelWidth * Theme.Scale);
    }

    private static void DrawFinished(Ui ui, Vector2 origin, float center, OpenCraft craft)
    {
        const float LineHeight = 19;
        const float IconSize = 40;
        const float Gap = 8;
        const float Left = 682;
        var lines = ui.Wrap(TextStyle.ControlStrong, craft.Craft.Item.Name, Theme.Px(CraftPathLayout.Width - Left + 4));
        var made = craft.Parts.Finished.Made;
        if (made > 1)
            lines[0] = $"{made} {lines[0]}";

        var top = center - ((IconSize + Gap + (lines.Count * LineHeight)) / 2);
        ui.Icons.DrawItem(Ui.Draw, craft.Craft.Item.IconId, Point(origin, Left, top), Theme.Px(IconSize));
        for (var i = 0; i < lines.Count; i++)
        {
            ui.Line(
                TextStyle.ControlStrong,
                Point(origin, Left, top + IconSize + Gap + ((i + 0.5f) * LineHeight)),
                lines[i],
                Tokens.Color.Chalk);
        }
    }

    private static void DrawRibbon(Vector2 origin, Ribbon ribbon)
    {
        Span<Vector2> middle = stackalloc Vector2[CurveSteps + 1];
        for (var i = 0; i <= CurveSteps; i++)
            middle[i] = Curve(origin, ribbon, (float)i / CurveSteps);

        var half = ribbon.Thickness / 2;
        switch (ribbon.Kind)
        {
            case RibbonKind.Owned:
                DrawBand(middle, -half, half, Tokens.Color.Chalk, 1);
                break;
            case RibbonKind.Crafted:
                DrawBand(middle, -half, half, Tokens.Color.Rose, 1);
                Stitch.Along(middle, Tokens.Color.Lining, 1, Math.Clamp(ribbon.Thickness * 0.172f, ribbon.Thickness < 5 ? 1 : 2, 6), 9, 6);
                break;
            default:
                var edge = Math.Min(BoughtEdge, half);
                DrawBand(middle, -half, half, Tokens.Color.Brass, 0.14f);
                DrawBand(middle, -half, -half + edge, Tokens.Color.Brass, 1);
                DrawBand(middle, half - edge, half, Tokens.Color.Brass, 1);
                break;
        }
    }

    /// <summary>Flat at both ends, with the bend halfway, as in the design.</summary>
    private static Vector2 Curve(Vector2 origin, Ribbon ribbon, float t)
    {
        var bend = (ribbon.FromX + ribbon.ToX) / 2;
        var left = 1 - t;
        var x = (left * left * left * ribbon.FromX) + (3 * left * t * bend) + (t * t * t * ribbon.ToX);
        var rise = t * t * (3 - (2 * t));
        return Point(origin, x, ribbon.FromY + ((ribbon.ToY - ribbon.FromY) * rise));
    }

    /// <summary>Fills between two lines that follow the curve, given as distances above and below it.</summary>
    private static void DrawBand(ReadOnlySpan<Vector2> middle, float above, float below, Vector4 color, float opacity)
    {
        var draw = Ui.Draw;
        var packed = Theme.Packed(color, opacity);
        var up = new Vector2(0, above * Theme.Scale);
        var down = new Vector2(0, below * Theme.Scale);

        // Smoothed edges would leave a faint seam between the pieces, so the smoothing is drawn along the outside only.
        var flags = draw.Flags;
        draw.Flags = flags & ~ImDrawListFlags.AntiAliasedFill;
        for (var i = 1; i < middle.Length; i++)
            draw.AddQuadFilled(middle[i - 1] + up, middle[i] + up, middle[i] + down, middle[i - 1] + down, packed);
        draw.Flags = flags;
        if (opacity < 1)
            return;

        for (var i = 1; i < middle.Length; i++)
        {
            draw.AddLine(middle[i - 1] + up, middle[i] + up, packed, 1);
            draw.AddLine(middle[i - 1] + down, middle[i] + down, packed, 1);
        }
    }
}
