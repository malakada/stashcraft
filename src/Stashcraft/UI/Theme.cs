using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace Stashcraft.UI;

/// <summary>The design's tokens, scaled and in the forms ImGui wants.</summary>
internal static class Theme
{
    /// <summary>Scales a size from the design to the player's interface scale.</summary>
    public static float Px(float designSize) => MathF.Round(designSize * ImGuiHelpers.GlobalScale);

    public static uint Packed(Vector4 color) => ImGui.ColorConvertFloat4ToU32(color);

    public static void PushWindow()
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, Tokens.Radius);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Tokens.Color.Wool);
        ImGui.PushStyleColor(ImGuiCol.TitleBg, Tokens.Color.Bar);
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive, Tokens.Color.Bar);
        ImGui.PushStyleColor(ImGuiCol.Text, Tokens.Color.Chalk);
    }

    public static void PopWindow()
    {
        ImGui.PopStyleColor(4);
        ImGui.PopStyleVar();
    }
}
