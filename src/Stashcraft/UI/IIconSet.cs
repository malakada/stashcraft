using System.Numerics;
using Dalamud.Bindings.ImGui;
using Stashcraft.Core.Catalog;

namespace Stashcraft.UI;

internal enum MascotPose
{
    Smirk,
    Puzzled,
}

/// <summary>Pictures, wherever they come from.</summary>
internal interface IIconSet
{
    void DrawItem(ImDrawListPtr draw, uint iconId, Vector2 corner, float size);

    void DrawClass(ImDrawListPtr draw, CraftClass craftClass, Vector2 corner, float size);

    /// <summary>Draws her at one of her own sizes, near the design's 72 px at this scale.</summary>
    /// <returns>The size she was drawn at, or 0 when there's no picture.</returns>
    float DrawMascot(ImDrawListPtr draw, MascotPose pose, Vector2 corner);

    /// <summary>The size she'll be drawn at, to leave room for her.</summary>
    float MascotSize(MascotPose pose);
}
