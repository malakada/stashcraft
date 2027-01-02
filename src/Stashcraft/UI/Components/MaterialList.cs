using System.Numerics;
using Dalamud.Bindings.ImGui;
using Stashcraft.Core.Pricing;
using Stashcraft.Models;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Components;

/// <summary>What to fetch from each storage, then what to buy.</summary>
internal static class MaterialList
{
    private const float CardHeight = 60;
    private const float CardGap = 6;
    private const float HeadingTop = 14;
    private const float HeadingHeight = 20;
    private const float HeadingGap = 7;
    private const float CardPadding = 14;
    private const float TextX = 180;
    private const float TakeRoom = 76;
    private const float BuyHeight = 52;
    private const float BuyEdge = 4;

    /// <returns>The height it took.</returns>
    public static float Draw(Ui ui, Vector2 corner, float width, OpenCraft craft)
    {
        var top = corner.Y;
        foreach (var group in craft.Groups)
        {
            corner.Y += DrawHeading(ui, corner, group.Name);
            foreach (var material in group.Picks)
            {
                DrawPick(ui, corner, width, material);
                corner.Y += Theme.Px(CardHeight + CardGap);
            }
        }

        foreach (var source in craft.Purchases.GroupBy(part => part.PurchaseSource))
        {
            corner.Y += DrawHeading(ui, corner, source.Key == PurchaseSource.Vendor ? "Vendor" : "Market");
            foreach (var part in source)
            {
                DrawPurchase(ui, corner, width, part);
                corner.Y += Theme.Px(BuyHeight + CardGap);
            }
        }

        if (craft.Groups.Count == 0 && !craft.Purchases.Any())
        {
            var line = Theme.Px(HeadingTop + HeadingHeight);
            ui.Line(TextStyle.Body, corner + new Vector2(0, line), craft.Verdict, Tokens.Color.Chalk);
            corner.Y += line * 2;
        }

        return corner.Y - top;
    }

    private static float DrawHeading(Ui ui, Vector2 corner, string name)
    {
        ui.Line(TextStyle.ControlStrong, corner + new Vector2(0, Theme.Px(HeadingTop + (HeadingHeight / 2))), name, Tokens.Color.Chalk);
        return Theme.Px(HeadingTop + HeadingHeight + HeadingGap);
    }

    private static void DrawPick(Ui ui, Vector2 corner, float width, MaterialPick material)
    {
        var pick = material.Pick;
        var size = new Vector2(width, Theme.Px(CardHeight));
        Ui.Fill(corner, size, Tokens.Color.Pocket);
        Stitch.Across(corner + new Vector2(0, Theme.Px(1)), width, Tokens.Color.Chalk, 0.75f);

        var layout = StorageGuide.LayoutOf(pick.Storage.Kind);
        var middle = corner.Y + Theme.Px(1) + (size.Y / 2);
        BagStrip.Marked(
            new Vector2(corner.X + Theme.Px(CardPadding + 1), MathF.Round(middle - (BagStrip.Height(BagStrip.Small, layout) / 2))), layout, pick.Bag, pick.Slots);

        var room = width - Theme.Px(TextX + TakeRoom);
        var text = new Vector2(corner.X + Theme.Px(TextX), middle);
        var half = new Vector2(0, Theme.Px(10));
        ui.Line(TextStyle.ControlStrong, text - half, material.Name, Tokens.Color.Chalk, room: room);
        ui.Line(TextStyle.Control, text + half, $"Bag {pick.Bag} ({Text.Number(pick.TotalThere)})", Tokens.Color.Chalk);
        ui.Line(
            TextStyle.ControlStrong,
            new Vector2(corner.X + width - Theme.Px(CardPadding), middle),
            $"Take {Text.Number(pick.Take)}",
            Tokens.Color.Chalk,
            Align.Right);

        if (ImGui.IsWindowHovered()
            && ImGui.IsMouseHoveringRect(corner, corner + size)
            && ui.Measure(TextStyle.ControlStrong, material.Name).X > room)
        {
            ui.Tooltip(material.Name);
        }
    }

    private static void DrawPurchase(Ui ui, Vector2 corner, float width, PartRow part)
    {
        var height = Theme.Px(BuyHeight);
        var edge = new Vector2(width, Theme.Px(BuyEdge));
        Ui.Fill(corner, edge, Tokens.Color.Brass);
        Ui.Fill(corner + new Vector2(0, height - edge.Y), edge, Tokens.Color.Brass);

        var middle = corner.Y + (height / 2);
        var costWidth = part.Cost is { } cost
            ? ui.Line(
                TextStyle.ControlStrong,
                new Vector2(corner.X + width - Theme.Px(CardPadding), middle),
                $"{Text.Number(cost)} gil",
                Tokens.Color.Chalk,
                Align.Right)
            : 0;
        ui.Line(
            TextStyle.ControlStrong,
            new Vector2(corner.X + Theme.Px(CardPadding), middle),
            $"Buy {Text.Number(part.Quantity)} {part.Name}",
            Tokens.Color.Chalk,
            room: width - costWidth - Theme.Px(CardPadding * 3));
    }
}
