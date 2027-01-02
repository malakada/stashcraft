using System.Numerics;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Components;

/// <summary>What the mascot says, in a bubble with pixel-art corners and a tail that points left at her.</summary>
internal static class SpeechBubble
{
    private const float Step = 4;
    private const int TailSteps = 3;
    private const float TailFromBottom = 28;
    private const float SidePadding = 14;
    private const float TopPadding = 11;
    private const float LineHeight = 24;
    private const float SparklesWidth = 42;
    private const float SparklesGap = 7;

    /// <param name="corner">The top left of the space, tail included.</param>
    /// <returns>The height it took.</returns>
    public static float Draw(Ui ui, Vector2 corner, float width, string text)
    {
        // Whole pixels keep the steps even at every interface scale.
        var step = MathF.Max(1, MathF.Round(Theme.Px(Step)));
        corner = new Vector2(MathF.Round(corner.X), MathF.Round(corner.Y));
        var tail = step * TailSteps;
        var box = corner + new Vector2(tail, 0);
        var room = width - tail - Theme.Px(SidePadding * 2);

        var lines = ui.Wrap(TextStyle.Lead, text, room);
        var sparklesX = ui.Measure(TextStyle.Lead, lines[^1]).X + Theme.Px(SparklesGap);
        if (sparklesX + Theme.Px(SparklesWidth) > room)
        {
            lines.Add(string.Empty);
            sparklesX = 0;
        }

        var size = new Vector2(MathF.Round(width - tail), MathF.Round(Theme.Px((TopPadding * 2) + (LineHeight * lines.Count))));
        Ui.Fill(box + new Vector2(step, 0), size - new Vector2(step * 2, 0), Tokens.Color.Chalk);
        Ui.Fill(box + new Vector2(0, step), new Vector2(step, size.Y - (step * 2)), Tokens.Color.Chalk);
        Ui.Fill(box + new Vector2(size.X - step, step), new Vector2(step, size.Y - (step * 2)), Tokens.Color.Chalk);

        // Each column of the tail is shorter than the last, down to its tip.
        var tip = MathF.Round(size.Y - Theme.Px(TailFromBottom));
        for (var i = 0; i < TailSteps; i++)
        {
            var height = step * (TailSteps - i);
            Ui.Fill(new Vector2(box.X - (step * (i + 1)), box.Y + tip - height), new Vector2(step, height), Tokens.Color.Chalk);
        }

        var middle = new Vector2(box.X + Theme.Px(SidePadding), box.Y + Theme.Px(TopPadding + (LineHeight / 2)));
        foreach (var line in lines)
        {
            ui.Line(TextStyle.Lead, middle, line, Tokens.Color.Wool);
            middle.Y += Theme.Px(LineHeight);
        }

        Glyphs.Sparkles(middle + new Vector2(sparklesX, -Theme.Px(LineHeight)), Tokens.Color.Lining);
        return size.Y;
    }
}
