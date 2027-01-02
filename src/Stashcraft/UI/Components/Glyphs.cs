using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Stashcraft.UI.Components;

/// <summary>The design's own small drawings. Each is given its middle.</summary>
internal static class Glyphs
{
    public static void Close(Vector2 middle, Vector4 color, float size = 14, float thickness = 2)
    {
        var reach = (size / 2) - 1;
        Stroke(middle, color, thickness, (-reach, -reach), (reach, reach));
        Stroke(middle, color, thickness, (reach, -reach), (-reach, reach));
    }

    public static void Check(Vector2 middle, Vector4 color, float scale = 1, float thickness = 3.4f) =>
        Stroke(middle, color, thickness, (-9 * scale, 1.1f * scale), (-2.9f * scale, 6.8f * scale), (8 * scale, -6.8f * scale));

    public static void Chevron(Vector2 middle, Vector4 color) =>
        Stroke(middle, color, 2, (-5, -2.5f), (0, 2.5f), (5, -2.5f));

    public static void Arrow(Vector2 middle, Vector4 color, bool isDown)
    {
        var way = isDown ? 1 : -1;
        Stroke(middle, color, 1.5f, (0, -4 * way), (0, 4 * way));
        Stroke(middle, color, 1.5f, (-3, 1 * way), (0, 4 * way), (3, 1 * way));
    }

    public static void ArrowRight(Vector2 middle, Vector4 color)
    {
        Stroke(middle, color, 2, (-6, 0), (6, 0));
        Stroke(middle, color, 2, (1.5f, -4.5f), (6, 0), (1.5f, 4.5f));
    }

    /// <summary>"₊˚⊹♡", drawn because neither font has it. Starts at the left, unlike the others.</summary>
    public static void Sparkles(Vector2 left, Vector4 color)
    {
        Stroke(left + Scaled(3.5f, 4), color, 1.4f, (-2.5f, 0), (2.5f, 0));
        Stroke(left + Scaled(3.5f, 4), color, 1.4f, (0, -2.5f), (0, 2.5f));
        Ui.Draw.AddCircle(left + Scaled(11, -5), Theme.Scale * 2, Theme.Packed(color), 16, Theme.Scale * 1.3f);

        var star = left + Scaled(20, 0);
        foreach (var (x, y) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            Stroke(star, color, 1.5f, (x * 1.8f, y * 1.8f), (x * 5, y * 5));

        var heart = left + Scaled(35, 0);
        var draw = Ui.Draw;
        draw.PathLineTo(heart + Scaled(0, 5.5f));
        draw.PathBezierCubicCurveTo(heart + Scaled(-11, -1.5f), heart + Scaled(-4.5f, -9), heart + Scaled(0, -2.8f), 16);
        draw.PathBezierCubicCurveTo(heart + Scaled(4.5f, -9), heart + Scaled(11, -1.5f), heart + Scaled(0, 5.5f), 16);
        draw.PathStroke(Theme.Packed(color), ImDrawFlags.None, Theme.Scale * 1.5f);
    }

    public static void Magnifier(Vector2 middle, Vector4 color)
    {
        Ui.Draw.AddCircle(middle + Scaled(-1.2f, -1.2f), Theme.Scale * 4.3f, Theme.Packed(color), 24, Theme.Scale * 1.7f);
        Stroke(middle, color, 2, (2.5f, 2.5f), (6, 6));
    }

    public static void Info(Vector2 middle, Vector4 color)
    {
        Ui.Draw.AddCircle(middle, Theme.Scale * 6.4f, Theme.Packed(color), 28, Theme.Scale * 1.4f);
        Stroke(middle, color, 1.7f, (0, -0.9f), (0, 3.5f));
        Stroke(middle, color, 1.7f, (0, -3.8f), (0, -2.2f));
    }

    public static void Refresh(Vector2 middle, Vector4 color)
    {
        var draw = Ui.Draw;
        draw.PathArcTo(middle, Theme.Scale * 6, 0, MathF.PI * 1.72f, 28);
        draw.PathStroke(Theme.Packed(color), ImDrawFlags.None, Theme.Scale * 2);
        draw.AddTriangleFilled(
            middle + Scaled(1.2f, -3.4f),
            middle + Scaled(6.6f, -3.4f),
            middle + Scaled(6.6f, -8.8f),
            Theme.Packed(color));
    }

    public static void PopOut(Vector2 middle, Vector4 color)
    {
        Stroke(middle, color, 1.7f, (-1.5f, -5), (-6, -5), (-6, 6), (5, 6), (5, 1.5f));
        Stroke(middle, color, 1.7f, (1, -6), (6, -6), (6, -1));
        Stroke(middle, color, 1.7f, (6, -6), (-1, 1));
    }

    /// <summary>A newer price is on its way.</summary>
    public static void Spinner(Vector2 middle, Vector4 color, float size = 18)
    {
        var draw = Ui.Draw;
        var radius = Theme.Scale * size * 6.8f / 18;
        var thickness = Theme.Scale * size * 2.2f / 18;
        draw.AddCircle(middle, radius, Theme.Packed(color, 0.28f), 28, thickness);
        var start = (float)(ImGui.GetTime() % 1 * Math.Tau) - (MathF.PI / 2);
        draw.PathArcTo(middle, radius, start, start + (MathF.PI / 2), 12);
        draw.PathStroke(Theme.Packed(color), ImDrawFlags.None, thickness);
    }

    /// <summary>The last price couldn't be replaced with a newer one.</summary>
    public static void Warning(Vector2 middle, float size = 18)
    {
        var scale = size / 18;
        Ui.Draw.AddCircleFilled(middle, Theme.Scale * 8 * scale, Theme.Packed(Tokens.Color.BrassOnLining), 28);
        Stroke(middle, Tokens.Color.Wool, 2.2f * scale, (0, -4.8f * scale), (0, 1.3f * scale));
        Stroke(middle, Tokens.Color.Wool, 2.2f * scale, (0, 3 * scale), (0, 5.2f * scale));
    }

    /// <summary>Not read yet.</summary>
    public static void DashedCircle(Vector2 middle, Vector4 color)
    {
        var draw = Ui.Draw;
        const int Dashes = 6;
        for (var i = 0; i < Dashes; i++)
        {
            var start = MathF.Tau * i / Dashes;
            draw.PathArcTo(middle, Theme.Scale * 7.5f, start, start + (MathF.PI / Dashes), 6);
            draw.PathStroke(Theme.Packed(color), ImDrawFlags.None, Theme.Scale * 2.5f);
        }
    }

    private static Vector2 Scaled(float x, float y) => new(x * Theme.Scale, y * Theme.Scale);

    private static void Stroke(Vector2 middle, Vector4 color, float thickness, params ReadOnlySpan<(float X, float Y)> points)
    {
        var draw = Ui.Draw;
        foreach (var (x, y) in points)
            draw.PathLineTo(middle + Scaled(x, y));
        draw.PathStroke(Theme.Packed(color), ImDrawFlags.None, thickness * Theme.Scale);
    }
}
