using System.Numerics;

namespace Stashcraft.UI;

/// <summary>Paints the outline for a lit slot: a stitched band that glows. Sizes are in the game's own units, where an item's icon is 40 wide.</summary>
internal static class SlotArt
{
    /// <summary>How wide the game draws an item's icon.</summary>
    public const float Icon = 40;

    /// <summary>How far the picture reaches past the icon on every side.</summary>
    public const float Margin = 12;

    /// <summary>How wide and tall the picture is, in pixels.</summary>
    public const int Pixels = (int)(Icon + (Margin * 2)) * Detail;

    private const int Detail = 2;
    private const float Half = (Icon / 2) + 1.5f;
    private const float Radius = 5;
    private const float Band = 4;
    private const float Stitch = 1.8f;
    private const float Dash = 5;
    private const int Dashes = 20;
    private const float Reach = 8;
    private const float GlowOpacity = 0.65f;
    private const float WashOpacity = 0.18f;

    private const float Straight = (Half - Radius) * 2;
    private const float Side = Straight + (MathF.PI / 2 * Radius);

    /// <returns>Four bytes a pixel: blue, green, red and alpha.</returns>
    public static byte[] Paint()
    {
        var picture = new byte[Pixels * Pixels * 4];
        for (var y = 0; y < Pixels; y++)
        {
            for (var x = 0; x < Pixels; x++)
            {
                var color = At((new Vector2(x + 0.5f, y + 0.5f) / Detail) - new Vector2((Icon / 2) + Margin));
                var at = ((y * Pixels) + x) * 4;
                picture[at] = Packed(color.Z);
                picture[at + 1] = Packed(color.Y);
                picture[at + 2] = Packed(color.X);
                picture[at + 3] = Packed(color.W);
            }
        }

        return picture;
    }

    private static Vector4 At(Vector2 point)
    {
        // How far the point is outside the outline's middle. Negative is inside it.
        var past = Vector2.Abs(point) - new Vector2(Half - Radius);
        var outside = Vector2.Max(past, Vector2.Zero).Length() + Math.Min(0, Math.Max(past.X, past.Y)) - Radius;

        var left = Math.Clamp(1 - (outside / Reach), 0, 1);
        var band = Cover((Band / 2) - MathF.Abs(outside));
        var glow = Math.Max(outside < 0 ? WashOpacity : GlowOpacity * left * left, band);

        // A whole number of dashes fits around, with one in the middle of each side.
        const float Pitch = Side * 4 / Dashes;
        var along = MathF.IEEERemainder(Around(point) - (Straight / 2), Pitch);
        var stitch = Cover((Stitch / 2) - MathF.Abs(outside)) * Cover((Dash / 2) - MathF.Abs(along));

        var color = Vector4.Lerp(Tokens.Color.Glow, Tokens.Color.Chalk, stitch);
        return color with { W = glow };
    }

    /// <summary>How far along the outline a point near it is, clockwise from the top left.</summary>
    private static float Around(Vector2 point)
    {
        const float Turn = Half - Radius;
        for (var side = 0; side < 4; side++)
        {
            if (point.Y <= -Turn && point.X > -Turn)
            {
                return (side * Side) + (point.X <= Turn
                    ? point.X + Turn
                    : Straight + (Radius * MathF.Atan2(point.X - Turn, -(point.Y + Turn))));
            }

            // A quarter turn, so the next side is on top.
            point = new Vector2(point.Y, -point.X);
        }

        return 0;
    }

    private static float Cover(float inside) => Math.Clamp(0.5f + (inside * Detail), 0, 1);

    private static byte Packed(float value) => (byte)MathF.Round(Math.Clamp(value, 0, 1) * byte.MaxValue);
}
