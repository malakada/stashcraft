using System.Numerics;
using Dalamud.Bindings.ImGui;
using Stashcraft.Core.Pricing;

namespace Stashcraft.UI.Components;

/// <summary>The mark beside a price that's being replaced, or couldn't be.</summary>
internal static class PriceMark
{
    /// <param name="middle">The mark's own middle.</param>
    public static void Draw(Ui ui, Vector2 middle, PriceState state, float size = 18)
    {
        if (state == PriceState.Current)
            return;

        if (state == PriceState.Loading)
            Glyphs.Spinner(middle, Tokens.Color.Chalk, size);
        else
            Glyphs.Warning(middle, size);

        var reach = new Vector2(Theme.Px(size) / 2);
        if (ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(middle - reach, middle + reach))
            ui.Tooltip(state == PriceState.Loading ? "Loading a newer price" : "Couldn’t load a newer price");
    }
}
