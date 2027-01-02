using System.Numerics;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Components;

/// <summary>The line under the toolbar: how many match, and each filter that's on.</summary>
internal static class FilterChips
{
    public const float Height = 52;

    private const float SidePadding = 28;
    private const float ChipHeight = 32;
    private const float ChipPadding = 12;
    private const float CrossRoom = 20;
    private const float Gap = 10;

    /// <returns>The chip to take off, and whether to reset them all.</returns>
    public static (int? Removed, bool Reset) Draw(Ui ui, Vector2 corner, float width, string count, IReadOnlyList<string> chips)
    {
        var middle = corner.Y + Theme.Px(Height / 2);
        var x = corner.X + Theme.Px(SidePadding);
        x += ui.Line(TextStyle.ControlStrong, new Vector2(x, middle), count, Tokens.Color.Chalk) + Theme.Px(Gap * 2);
        if (chips.Count == 0)
            return (null, false);

        int? removed = null;
        var resetWidth = ui.Measure(TextStyle.Control, "Reset filters").X + Theme.Px(SidePadding + Gap);
        for (var i = 0; i < chips.Count; i++)
        {
            var size = new Vector2(ui.Measure(TextStyle.Control, chips[i]).X + Theme.Px((ChipPadding * 2) + CrossRoom), Theme.Px(ChipHeight));

            // Every filter is still listed in its own window, so the ones that don't fit are only counted.
            if (x + size.X + resetWidth > corner.X + width)
            {
                x += ui.Line(TextStyle.Control, new Vector2(x, middle), $"and {chips.Count - i} more", Tokens.Color.Chalk) + Theme.Px(Gap);
                break;
            }

            var start = new Vector2(x, MathF.Round(middle - (size.Y / 2)));
            if (Ui.Hit($"chip{i}", start, size, out var isHovered))
                removed = i;
            Ui.Fill(start, size, isHovered ? Tokens.Color.ControlBorder : Tokens.Color.Facing);
            ui.Line(TextStyle.Control, new Vector2(x + Theme.Px(ChipPadding), middle), chips[i], Tokens.Color.Chalk);
            Glyphs.Close(new Vector2(x + size.X - Theme.Px(ChipPadding + 5), middle), Tokens.Color.Chalk, 10);
            x += size.X + Theme.Px(Gap);
        }

        var textHeight = ui.Measure(TextStyle.Control, "Reset filters").Y;
        return (removed, Buttons.Link(ui, "reset", new Vector2(x + Theme.Px(Gap), MathF.Round(middle - (textHeight / 2))), "Reset filters"));
    }
}
