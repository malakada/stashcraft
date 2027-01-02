using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Stashcraft.UI.Components;

/// <summary>The design's stitched line.</summary>
internal static class Stitch
{
    /// <param name="start">The left end, at the middle of the line's thickness.</param>
    public static void Across(Vector2 start, float width, Vector4 color, float opacity) => Along(
        [start, start + new Vector2(width, 0)],
        color,
        opacity,
        Tokens.Stitch.Thickness,
        Tokens.Stitch.Dash,
        Tokens.Stitch.Gap);

    public static void Box(Vector2 corner, Vector2 size, Vector4 color, float dash, float gap) => Along(
        [corner, corner + new Vector2(size.X, 0), corner + size, corner + new Vector2(0, size.Y), corner],
        color,
        1,
        Tokens.Stitch.Thickness,
        dash,
        gap);

    /// <summary>Stitches along any path. Sizes are in the design's pixels.</summary>
    public static void Along(ReadOnlySpan<Vector2> path, Vector4 color, float opacity, float thickness, float dash, float gap) =>
        Along(Ui.Draw, path, Theme.Packed(color, opacity), thickness * Theme.Scale, dash * Theme.Scale, gap * Theme.Scale);

    /// <summary>Stitches along any path. Sizes are in screen pixels.</summary>
    public static void Along(ImDrawListPtr draw, ReadOnlySpan<Vector2> path, uint color, float thickness, float dash, float gap)
    {
        var (isDash, left) = (true, dash);
        for (var i = 1; i < path.Length; i++)
        {
            var (from, to) = (path[i - 1], path[i]);
            var length = Vector2.Distance(from, to);
            for (var done = 0f; length - done > 0.01f;)
            {
                var step = Math.Min(left, length - done);
                if (isDash)
                    draw.AddLine(Vector2.Lerp(from, to, done / length), Vector2.Lerp(from, to, (done + step) / length), color, thickness);

                done += step;
                left -= step;
                if (left <= 0.01f)
                {
                    isDash = !isDash;
                    left = isDash ? dash : gap;
                }
            }
        }
    }
}
