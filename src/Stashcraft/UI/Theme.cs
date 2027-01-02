using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Stashcraft.UI;

/// <summary>The design's tokens, scaled and in the forms ImGui wants.</summary>
internal static class Theme
{
    /// <summary>The player's interface scale. The window host sets it before anything is drawn.</summary>
    public static float Scale { get; set; } = 1;

    /// <summary>Scales a size from the design to the player's interface scale, to a whole pixel.</summary>
    public static float Px(float designSize) => MathF.Round(designSize * Scale);

    /// <summary>Scales a line's thickness. It rounds down, as a browser does, so thin lines stay thin.</summary>
    public static float Line(float designSize) => Math.Max(1, MathF.Floor(designSize * Scale));

    public static uint Packed(Vector4 color, float opacity = 1) =>
        ImGui.ColorConvertFloat4ToU32(color with { W = color.W * opacity });

    /// <summary>Straight edges, no padding, and the design's colors. Pop it after the window ends.</summary>
    public static void PushWindow(Vector4 background, bool hasBorder)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, Tokens.Radius);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, Tokens.Radius);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, Tokens.Radius);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, Tokens.Radius);
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarRounding, Tokens.Radius);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, hasBorder ? Px(2) : 0);
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarSize, Px(10));
        ImGui.PushStyleColor(ImGuiCol.WindowBg, background);
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.PopupBg, Tokens.Color.Toolbar);
        ImGui.PushStyleColor(ImGuiCol.Border, Tokens.Color.Pewter);
        ImGui.PushStyleColor(ImGuiCol.Text, Tokens.Color.Chalk);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarBg, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrab, Tokens.Color.Facing);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabHovered, Tokens.Color.ControlBorder);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabActive, Tokens.Color.ControlBorder);
        ImGui.PushStyleColor(ImGuiCol.ResizeGrip, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ResizeGripHovered, Tokens.Color.ControlBorder);
        ImGui.PushStyleColor(ImGuiCol.ResizeGripActive, Tokens.Color.ControlBorder);
    }

    public static void PopWindow()
    {
        ImGui.PopStyleColor(12);
        ImGui.PopStyleVar(9);
    }
}
