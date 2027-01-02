using System.Numerics;
using Stashcraft.Core.Crafting;
using Stashcraft.Core.Pricing;
using Stashcraft.Models;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Components;

internal sealed record OpenCraftResult(bool Close, CraftRoute? Route, bool FindMaterials);

/// <summary>A craft opened in its place in the list.</summary>
internal static class OpenCraftPanel
{
    private const float Edge = 5;
    private const float StitchInset = 13;
    private const float HeaderTop = 22;
    private const float HeaderHeight = 50;
    private const float PathTop = 84;
    private const float SideTop = 86;
    private const float SideHeight = 290;
    private const float BelowPath = 82;
    private const float ButtonFromBottom = 28;
    private const float NoteHeight = 72;
    private const float LeftPadding = 28;
    private const float RightPadding = 44;
    private const float IconSize = 28;
    private const float NameX = 70;
    private const float NameRoom = 365;
    private const float VerdictOverhang = 24;

    public static float HeightOf(OpenCraft craft) =>
        Theme.Px(PathTop + Math.Max(craft.Path.Height, SideHeight) + BelowPath) + NoteHeightOf(craft);

    public static OpenCraftResult Draw(
        Ui ui, Vector2 corner, float width, OpenCraft open, PriceState state, Func<PartRow, PriceState> stateOfPart)
    {
        var height = HeightOf(open);
        Ui.Fill(corner, new Vector2(width, height), Tokens.Color.Facing);
        Ui.Fill(corner + new Vector2(0, Theme.Px(Edge)), new Vector2(width, height - Theme.Px(Edge * 2)), Tokens.Color.Lining);

        var body = height - NoteHeightOf(open);
        DrawNote(ui, corner + new Vector2(0, body), width, open);
        Stitch.Across(corner + new Vector2(0, Theme.Px(StitchInset)), width, Tokens.Color.Chalk, 0.75f);
        Stitch.Across(corner + new Vector2(0, height - Theme.Px(StitchInset)), width, Tokens.Color.Chalk, 0.75f);

        var close = DrawHeader(ui, corner + new Vector2(0, Theme.Px(HeaderTop)), width, open, state);
        CraftPath.Draw(ui, Ui.At(corner, LeftPadding, PathTop), open, stateOfPart);
        var route = DrawSide(ui, new Vector2(corner.X + width - Theme.Px(RightPadding + RouteTable.Width), corner.Y + Theme.Px(SideTop)), open);
        var find = Buttons.Draw(
            ui,
            "find-materials",
            corner + new Vector2(Theme.Px(LeftPadding), body - Theme.Px(ButtonFromBottom + Tokens.Size.Button)),
            "Find my materials",
            ButtonLook.Outlined,
            Glyphs.PopOut);
        return new OpenCraftResult(close, route, find);
    }

    private static float NoteHeightOf(OpenCraft open) => open.LevelNote is null ? 0 : Theme.Px(NoteHeight);

    private static void DrawNote(Ui ui, Vector2 corner, float width, OpenCraft open)
    {
        if (open.LevelNote is not { } note)
            return;
        var height = Theme.Px(NoteHeight);
        Ui.Fill(corner, new Vector2(width, height - Theme.Px(Edge)), Tokens.Color.Pocket);
        Stitch.Across(corner, width, Tokens.Color.Chalk, 0.75f);
        ui.Line(TextStyle.Lead, corner + new Vector2(Theme.Px(LeftPadding), (height - Theme.Px(StitchInset)) / 2), note, Tokens.Color.Chalk);
    }

    private static bool DrawHeader(Ui ui, Vector2 corner, float width, OpenCraft open, PriceState state)
    {
        var craft = open.Craft;
        var height = Theme.Px(HeaderHeight);
        var middle = corner.Y + (height / 2);
        var close = Ui.Hit("open-craft", corner, new Vector2(width - Theme.Px(RightPadding), height), out _);

        var icon = Theme.Px(IconSize);
        ui.Icons.DrawItem(Ui.Draw, craft.Item.IconId, new Vector2(corner.X + Theme.Px(CraftColumns.IconX), MathF.Round(middle - (icon / 2))), icon);
        ui.Line(TextStyle.CraftName, new Vector2(corner.X + Theme.Px(NameX), middle), craft.Item.Name, Tokens.Color.Chalk, room: Theme.Px(NameRoom));
        var craftClass = craft.Recipe.Class;
        if (open.LevelNote is null)
            CraftTable.DrawClass(ui, corner.X, middle, craftClass, Text.Name(craftClass), TextStyle.Body, Tokens.Color.Soft);
        else
            CraftTable.DrawClass(ui, corner.X, middle, craftClass, $"Needs {Text.Name(craftClass)} {craft.Recipe.Level}", TextStyle.BodyStrong, Tokens.Color.BrassOnLining);

        ui.Line(
            TextStyle.Body, new Vector2(corner.X + Theme.Px(CraftColumns.SoldRight), middle), Text.Number(craft.Sale.SaleCount), Tokens.Color.Chalk, Align.Right);
        ui.Line(
            TextStyle.Body,
            new Vector2(corner.X + Theme.Px(CraftColumns.ToSpendRight), middle),
            Text.Number(craft.Cheapest.GilToSpend),
            Tokens.Color.BrassOnLining,
            Align.Right);
        ui.Line(
            TextStyle.OpenProfit,
            new Vector2(corner.X + width - Theme.Px(CraftColumns.ProfitFromRight), middle),
            Text.Number(craft.Cheapest.Profit),
            Tokens.Color.Chalk,
            Align.Right);
        PriceMark.Draw(ui, new Vector2(corner.X + width - Theme.Px(CraftColumns.MarkFromRight), middle), state);
        return close;
    }

    private static CraftRoute? DrawSide(Ui ui, Vector2 corner, OpenCraft open)
    {
        const float TextLeft = 12;
        const float TableTop = 38;
        const float LineHeight = 21;
        ui.Line(TextStyle.Verdict, Ui.At(corner, TextLeft, 13), open.Verdict, Tokens.Color.Chalk, room: Theme.Px(RouteTable.Width + VerdictOverhang - TextLeft));
        var picked = RouteTable.Draw(ui, Ui.At(corner, 0, TableTop), open.Routes, open.Route);

        var below = Ui.At(corner, TextLeft, TableTop + RouteTable.Height + 16 + (LineHeight / 2));
        if (open.Next is { } next)
        {
            var location = $"{PartsView.StorageName(next.Pick.Storage, next.Pick.StorageName)}, bag {next.Pick.Bag}";
            ui.Line(TextStyle.CaptionStrong, below, $"Next: {location}.", Tokens.Color.Chalk);
            ui.Line(
                TextStyle.Caption,
                below + new Vector2(0, Theme.Px(LineHeight)),
                $"Take {Text.Number(next.Pick.Take)} {next.Name}.",
                Tokens.Color.Soft,
                room: Theme.Px(RouteTable.Width - TextLeft));
            return picked;
        }

        var width = ui.Line(TextStyle.CaptionStrong, below, $"Sells for {Text.Number(open.Result.SaleTotal)}", Tokens.Color.Chalk);
        ui.Line(
            TextStyle.Caption,
            below + new Vector2(width, 0),
            $", less {Text.Number(open.Result.SellerTax)} market fee",
            Tokens.Color.Soft);
        return picked;
    }
}
