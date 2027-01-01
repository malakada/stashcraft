using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;
using Stashcraft.Core.Storage;

namespace Stashcraft.UI.Components;

internal sealed record SlotView(uint IconId, bool IsHighQuality, string Name, int Quantity);

/// <summary>One bag, five slots wide like the game's.</summary>
internal sealed class BagGrid(ITextureProvider textures)
{
    private const int Columns = 5;
    private const float SlotSize = 32;
    private const float Gap = 3;

    /// <returns>The slot under the mouse, if any.</returns>
    public VisibleSlot? Draw(int bag, int slotCount, IReadOnlyDictionary<VisibleSlot, SlotView> items)
    {
        var size = Theme.Px(SlotSize);
        var pitch = size + Theme.Px(Gap);
        var rows = (slotCount + Columns - 1) / Columns;
        var origin = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();
        VisibleSlot? hovered = null;

        for (var index = 0; index < slotCount; index++)
        {
            var corner = origin + new Vector2(index % Columns * pitch, index / Columns * pitch);
            var end = corner + new Vector2(size);
            var slot = new VisibleSlot(bag, index + 1);
            draw.AddRectFilled(corner, end, Theme.Packed(Tokens.Color.Facing));
            if (items.TryGetValue(slot, out var item))
            {
                var icon = textures.GetFromGameIcon(new GameIconLookup(item.IconId, item.IsHighQuality)).GetWrapOrEmpty();
                draw.AddImage(icon.Handle, corner, end);
            }

            if (ImGui.IsMouseHoveringRect(corner, end))
                hovered = slot;
        }

        ImGui.Dummy(new Vector2((Columns * pitch) - Theme.Px(Gap), (rows * pitch) - Theme.Px(Gap)));
        return hovered;
    }
}
