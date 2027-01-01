using Dalamud.Bindings.ImGui;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Utility;

namespace Stashcraft.UI.Fonts;

/// <summary>
/// Adds the game font's characters to a design font, at the same size and on the same baseline.
/// Dalamud does neither: it draws them at three quarters of the em, and places them from the top of the line.
/// </summary>
internal static class GameGlyphs
{
    // A game font's size is the em in pixels, but Dalamud reads the size it's given as pixels and converts it to points.
    private const float SizePerEm = 4f / 3f;

    // From the headers of AXIS_18 (19 over 18) and AXIS_36 (38 over 36), which cover every size we draw from 100% up.
    private const float BaselinePerEm = 19f / 18f;

    public static void AddTo(ImFontPtr font, float emSize, ushort[] ranges, IFontAtlasBuildToolkitPreBuild toolkit)
    {
        var scale = toolkit.Scale;
        toolkit.AddGameGlyphs(new GameFontStyle(GameFontFamily.Axis, emSize * SizePerEm), ranges, font);

        // Dalamud writes the game's characters late in the build. This runs after it has.
        toolkit.RegisterPostBuild(() => MoveToBaseline(font, emSize, ranges, scale));
    }

    /// <summary>How far down to move the game's characters, in whole screen pixels so they stay sharp.</summary>
    internal static float Drop(float fontAscent, float emSize, float scale) =>
        MathF.Round((fontAscent - (emSize * BaselinePerEm)) * scale) / scale;

    private static void MoveToBaseline(ImFontPtr font, float emSize, ushort[] ranges, float scale)
    {
        var drop = Drop(font.Ascent, emSize, scale);
        foreach (ref var glyph in font.GlyphsWrapped().DataSpan)
        {
            if (!Contains(ranges, glyph.Codepoint))
                continue;

            glyph.Y0 += drop;
            glyph.Y1 += drop;
        }
    }

    private static bool Contains(ushort[] ranges, int character)
    {
        for (var i = 0; ranges[i] != 0; i += 2)
        {
            if (character >= ranges[i] && character <= ranges[i + 1])
                return true;
        }

        return false;
    }
}
