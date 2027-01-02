using System.Numerics;
using Dalamud.Bindings.ImGui;
using Stashcraft.Core.Storage;
using Stashcraft.Models;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Components;

/// <summary>Every storage the player has and whether it's been read, with what to do about it.</summary>
internal static class StorageGuidePanel
{
    public const float LowestHeight = 520;
    private const float Edge = 5;
    private const float StitchInset = 13;
    private const float RowsX = 96;
    private const float RowsTop = 44;
    private const float RowHeight = 64;
    private const float RowPitch = 66;
    private const float RowsWidth = 560;
    private const float NameX = 42;
    private const float GridX = 194;
    private const float TextWidth = 360;
    private const float TextFromRight = 72;
    private const float Gap = 20;
    private const float LineHeight = 25.5f;
    private const float MascotRoom = 72;
    private const string Greeting = "Once you show me what you have, I’ll help you find good crafts!";

    /// <summary>The height that fits every row, before scaling.</summary>
    public static float HeightFor(StorageGuide guide) =>
        Math.Max(LowestHeight, (RowsTop * 2) + (RowPitch * guide.Rows.Count) - (RowPitch - RowHeight));

    /// <returns>True when the player moves on to the list.</returns>
    public static bool Draw(Ui ui, Vector2 corner, Vector2 size, StorageGuide guide)
    {
        var width = size.X;
        Ui.Fill(corner, size, Tokens.Color.Facing);
        Ui.Fill(corner + new Vector2(0, Theme.Px(Edge)), size - new Vector2(0, Theme.Px(Edge * 2)), Tokens.Color.Lining);
        Stitch.Across(corner + new Vector2(0, Theme.Px(StitchInset)), width, Tokens.Color.Chalk, 0.75f);
        Stitch.Across(corner + new Vector2(0, size.Y - Theme.Px(StitchInset)), width, Tokens.Color.Chalk, 0.75f);

        // Ten retainers don't fit, so the rows scroll on their own.
        ImGui.SetCursorScreenPos(Ui.At(corner, RowsX, RowsTop));
        ImGui.BeginChild("storages", new Vector2(Theme.Px(RowsWidth), size.Y - Theme.Px(RowsTop * 2) + Theme.Px(12)));
        try
        {
            var top = ImGui.GetCursorScreenPos();
            for (var i = 0; i < guide.Rows.Count; i++)
                DrawRow(ui, top + new Vector2(0, Theme.Px(RowPitch) * i), guide.Rows[i], isLast: i == guide.Rows.Count - 1);
            ImGui.Dummy(new Vector2(1, Math.Max(0, (Theme.Px(RowPitch) * guide.Rows.Count) - Theme.Px(4))));
        }
        finally
        {
            ImGui.EndChild();
        }

        // The button ends level with the last row's bags.
        var bags = BagStrip.Height(BagStrip.Large, StorageLayout.Retainer);
        var bottom = corner.Y + size.Y - Theme.Px(RowsTop) - ((Theme.Px(RowHeight) - bags) / 2);
        return DrawText(ui, new Vector2(corner.X + width - Theme.Px(TextFromRight + TextWidth), corner.Y + Theme.Px(48)), bottom, guide);
    }

    private static void DrawRow(Ui ui, Vector2 corner, GuideRow row, bool isLast)
    {
        var middle = corner.Y + Theme.Px(RowHeight / 2);
        var mark = new Vector2(corner.X + Theme.Px(10), middle);
        switch (row.State)
        {
            case GuideState.Read:
                Glyphs.Check(mark, Tokens.Color.Chalk);
                break;
            case GuideState.Reading:
                Glyphs.Spinner(mark, Tokens.Color.Chalk, 20);
                break;
            case GuideState.Unreadable:
                Glyphs.Warning(mark);
                break;
            default:
                Glyphs.DashedCircle(mark, Tokens.Color.Soft);
                break;
        }

        ui.Line(TextStyle.StorageName, new Vector2(corner.X + Theme.Px(NameX), middle), row.Name, Tokens.Color.Chalk, room: Theme.Px(GridX - NameX - 8));
        var gridHeight = BagStrip.Height(BagStrip.Large, row.Layout);
        BagStrip.Filled(new Vector2(corner.X + Theme.Px(GridX), MathF.Round(middle - (gridHeight / 2))), row.Layout, row.Filled, row.State == GuideState.Read);

        // Everything lines up with a retainer's five bags, the widest there is.
        var statusX = GridX + ((StorageLayout.Retainer.BagCount - 1) * BagStrip.Large.BagPitch) + 57;
        ui.Line(
            TextStyle.Body,
            new Vector2(corner.X + Theme.Px(statusX), middle),
            row.Status,
            row.State == GuideState.NotOpened ? Tokens.Color.Soft : Tokens.Color.Chalk);
        if (!isLast)
            Stitch.Across(corner + new Vector2(0, Theme.Px(RowHeight + 1)), Theme.Px(RowsWidth - 6), Tokens.Color.Chalk, 0.45f);
    }

    private static bool DrawText(Ui ui, Vector2 corner, float bottom, StorageGuide guide)
    {
        var width = Theme.Px(TextWidth);
        var line = Theme.Px(LineHeight);
        var gap = new Vector2(0, Theme.Px(Gap));
        corner.Y += ui.Paragraph(TextStyle.Heading, corner, "Open your storages", Tokens.Color.Chalk, Theme.Px(260), Theme.Px(46));
        corner += gap;
        corner.Y += ui.Paragraph(
            TextStyle.Lead,
            corner,
            "To get started, please take a look at all of your inventories so we can see what you have.",
            Tokens.Color.Chalk,
            width,
            line);
        corner += gap;

        var mascot = ui.Icons.MascotSize(MascotPose.Smirk);
        if (mascot > 0)
        {
            var room = Math.Max(mascot, Theme.Px(MascotRoom));
            var bubble = corner + new Vector2(room, 0);
            var height = Math.Max(mascot, SpeechBubble.Draw(ui, bubble, width - room, Greeting));
            ui.Icons.DrawMascot(Ui.Draw, MascotPose.Smirk, corner + new Vector2((room - mascot) / 2, height - mascot));
            corner.Y += height;
            corner += gap;
        }

        const string Label = "See my crafts";
        var button = Buttons.SizeOf(ui, Label, hasGlyph: true);
        var place = new Vector2(corner.X + width - button.X, MathF.Round(bottom - button.Y));
        if (ui.Measure(TextStyle.Lead, guide.Progress).X <= width - button.X - gap.Y)
        {
            ui.Line(TextStyle.Lead, new Vector2(place.X - gap.Y, place.Y + (button.Y / 2)), guide.Progress, Tokens.Color.Chalk, Align.Right);
        }
        else
        {
            // The longer messages don't fit beside the button.
            ui.Paragraph(TextStyle.Lead, corner, guide.Progress, Tokens.Color.Chalk, width, line);
        }

        return Buttons.Draw(
            ui,
            "see-crafts",
            place,
            Label,
            ButtonLook.Filled,
            Glyphs.ArrowRight,
            guide.CanStart ? null : "Open every retainer at a summoning bell first");
    }
}
