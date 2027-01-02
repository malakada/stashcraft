using System.Numerics;
using Stashcraft.Models;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Components;

/// <summary>What fills the list when it's empty.</summary>
internal static class NoMatchesPanel
{
    private const float Gap = 22;
    private const float TitleLine = 41;
    private const float TextLine = 27;
    private const float ButtonGap = 14;
    private const float MascotHeight = 72;

    /// <summary>Its height before scaling when the title and explanation fit on a line each.</summary>
    public const float UsualHeight = MascotHeight + TitleLine + TextLine + (Gap * 3) + 6 + Tokens.Size.Button;

    public static float HeightOf(Ui ui, float width, NoMatches message)
    {
        var mascot = ui.Icons.MascotSize(MascotPose.Puzzled);
        return (mascot > 0 ? mascot + Theme.Px(Gap) : 0)
            + (ui.Wrap(TextStyle.Message, message.Title, width).Count * Theme.Px(TitleLine))
            + (ui.Wrap(TextStyle.Lead, message.Explanation, width).Count * Theme.Px(TextLine))
            + Theme.Px((Gap * 2) + 6 + Tokens.Size.Button);
    }

    /// <param name="top">The middle of the window, at the height to start from.</param>
    public static NoMatchesAction? Draw(Ui ui, Vector2 top, float width, NoMatches message)
    {
        var mascot = ui.Icons.MascotSize(MascotPose.Puzzled);
        if (mascot > 0)
        {
            ui.Icons.DrawMascot(Ui.Draw, MascotPose.Puzzled, top - new Vector2(mascot / 2, 0));
            top.Y += mascot + Theme.Px(Gap);
        }

        var left = top - new Vector2(width / 2, 0);
        left.Y += ui.Paragraph(TextStyle.Message, left, message.Title, Tokens.Color.Chalk, width, Theme.Px(TitleLine), Align.Center) + Theme.Px(Gap);
        left.Y += ui.Paragraph(TextStyle.Lead, left, message.Explanation, Tokens.Color.Chalk, width, Theme.Px(TextLine), Align.Center)
            + Theme.Px(Gap + 6);

        var total = message.Actions.Sum(action => Buttons.SizeOf(ui, action.Label).X) + (Theme.Px(ButtonGap) * (message.Actions.Count - 1));
        var at = new Vector2(MathF.Round(top.X - (total / 2)), left.Y);
        NoMatchesAction? chosen = null;
        for (var i = 0; i < message.Actions.Count; i++)
        {
            var (action, label) = message.Actions[i];
            if (Buttons.Draw(ui, $"no-matches{i}", at, label, i == 0 ? ButtonLook.Filled : ButtonLook.Outlined))
                chosen = action;
            at.X += Buttons.SizeOf(ui, label).X + Theme.Px(ButtonGap);
        }

        return chosen;
    }
}
