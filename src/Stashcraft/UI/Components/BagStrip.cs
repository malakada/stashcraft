using System.Numerics;
using Stashcraft.Core.Storage;

namespace Stashcraft.UI.Components;

/// <summary>A storage's bags side by side, or one of them, drawn as tiny slots five to a row like the game's.</summary>
internal static class BagStrip
{
    private const int Columns = 5;
    private const float Gap = 1.5f;

    // In screen pixels. With only one, the squares run together and it stops looking like a grid.
    private const float SmallestGap = 2;

    /// <summary>The storage guide's size.</summary>
    public static readonly Sizes Large = new(7, 45);

    /// <summary>The size beside a material.</summary>
    public static readonly Sizes Small = new(5, 31);

    public static float Height(Sizes sizes, StorageLayout layout) =>
        (Rows(layout) * PitchOf(sizes)) - GapOf();

    /// <summary>Draws every bag, with the filled slots bright.</summary>
    public static void Filled(Vector2 corner, StorageLayout layout, IReadOnlySet<VisibleSlot> filled, bool isRead)
    {
        for (var bag = 1; bag <= layout.BagCount; bag++)
        {
            for (var slot = 1; slot <= layout.SlotsPerBag; slot++)
            {
                var color = !isRead ? Tokens.Color.SlotUnread
                    : filled.Contains(new VisibleSlot(bag, slot)) ? Tokens.Color.Chalk : Tokens.Color.Slot;
                DrawSlot(BagCorner(corner, Large, bag), Large, slot, color);
            }
        }
    }

    /// <summary>Draws every bag with the slots to empty standing out, in size as well as color.</summary>
    public static void Marked(Vector2 corner, StorageLayout layout, int bag, IReadOnlyList<int> slots)
    {
        for (var each = 1; each <= layout.BagCount; each++)
            One(BagCorner(corner, Small, each), layout, each == bag ? slots : []);
    }

    /// <summary>Draws one bag on its own.</summary>
    public static void One(Vector2 corner, StorageLayout layout, IReadOnlyList<int> slots)
    {
        for (var slot = 1; slot <= layout.SlotsPerBag; slot++)
        {
            if (!slots.Contains(slot))
                DrawSlot(corner, Small, slot, Tokens.Color.Slot);
        }

        foreach (var slot in slots)
            DrawSlot(corner, Small, slot, Tokens.Color.Chalk, isMarked: true);
    }

    private static int Rows(StorageLayout layout) => (layout.SlotsPerBag + Columns - 1) / Columns;

    // Slots this small look uneven unless every one, and every gap, is the same whole number of pixels.
    private static float PitchOf(Sizes sizes) => Theme.Px(sizes.Pitch);

    private static float GapOf() => Math.Max(SmallestGap, Theme.Px(Gap));

    private static Vector2 BagCorner(Vector2 corner, Sizes sizes, int bag) => corner + new Vector2(Theme.Px((bag - 1) * sizes.BagPitch), 0);

    private static void DrawSlot(Vector2 corner, Sizes sizes, int slot, Vector4 color, bool isMarked = false)
    {
        var (pitch, gap) = (PitchOf(sizes), GapOf());
        var start = new Vector2(
            MathF.Round(corner.X) + ((slot - 1) % Columns * pitch),
            MathF.Round(corner.Y) + ((slot - 1) / Columns * pitch));
        var grow = new Vector2(isMarked ? MathF.Floor(gap / 2) : 0);
        Ui.Draw.AddRectFilled(start - grow, start + new Vector2(pitch - gap) + grow, Theme.Packed(color));
    }

    /// <param name="Pitch">From one slot to the next.</param>
    /// <param name="BagPitch">From one bag to the next.</param>
    internal sealed record Sizes(float Pitch, float BagPitch);
}
