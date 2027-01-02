using System.Numerics;
using Stashcraft.Core.Crafting;
using Stashcraft.Models;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Components;

/// <summary>The three ways to get a craft's parts, with what each costs.</summary>
internal static class RouteTable
{
    public const float Width = 320;

    private const float HeaderHeight = 28;
    private const float RowHeight = 46;
    private const float Padding = 12;
    private const float ProfitWidth = 88;

    public static float Height => HeaderHeight + (RowHeight * 3);

    /// <returns>The route the player picked.</returns>
    public static CraftRoute? Draw(Ui ui, Vector2 corner, IReadOnlyList<RouteLine> routes, CraftRoute chosen)
    {
        var left = corner.X + Theme.Px(Padding);
        var profit = corner.X + Theme.Px(Width - Padding);
        var spend = profit - Theme.Px(ProfitWidth);
        var middle = corner.Y + Theme.Px(HeaderHeight / 2);
        ui.Line(TextStyle.Caption, new Vector2(left, middle), "Route", Tokens.Color.Soft);
        ui.Line(TextStyle.Caption, new Vector2(spend, middle), "To spend", Tokens.Color.Soft, Align.Right);
        ui.Line(TextStyle.Caption, new Vector2(profit, middle), "Profit", Tokens.Color.Soft, Align.Right);

        CraftRoute? picked = null;
        var size = new Vector2(Theme.Px(Width), Theme.Px(RowHeight));
        for (var i = 0; i < routes.Count; i++)
        {
            var (route, name, toSpend, gain) = routes[i];
            var row = corner + new Vector2(0, Theme.Px(HeaderHeight) + (i * size.Y));
            var isChosen = route == chosen;

            // A route that needs a price nobody has can't be worked out, so there's nothing to pick.
            if (toSpend is not null && Ui.Hit($"route{i}", row, size, out var isHovered))
                picked = route;
            else
                isHovered = false;

            if (isChosen)
            {
                Ui.Fill(row, size, Tokens.Color.Pocket);
                Stitch.Across(row + new Vector2(0, Theme.Px(1)), size.X, Tokens.Color.Chalk, 1);
                Stitch.Across(row + new Vector2(0, size.Y - Theme.Px(1)), size.X, Tokens.Color.Chalk, 1);
            }
            else if (isHovered)
            {
                Ui.Fill(row, size, Tokens.Color.Pocket, 0.5f);
            }

            var style = isChosen ? TextStyle.BodyStrong : TextStyle.Body;
            middle = row.Y + (size.Y / 2);
            ui.Line(style, new Vector2(left, middle), name, toSpend is null ? Tokens.Color.Soft : Tokens.Color.Chalk);
            if (toSpend is null || gain is null)
            {
                ui.Line(TextStyle.Caption, new Vector2(profit, middle), "No price for a part", Tokens.Color.Soft, Align.Right);
                continue;
            }

            ui.Line(style, new Vector2(spend, middle), Text.Number(toSpend.Value), Tokens.Color.BrassOnLining, Align.Right);
            ui.Line(style, new Vector2(profit, middle), Text.Number(gain.Value), Tokens.Color.Chalk, Align.Right);
        }

        return picked;
    }
}
