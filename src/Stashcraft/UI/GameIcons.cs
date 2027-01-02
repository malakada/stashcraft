using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;
using Stashcraft.Core.Catalog;

namespace Stashcraft.UI;

/// <summary>Item and class icons from the game, and the mascot from the plugin's own folder.</summary>
internal sealed class GameIcons(ITextureProvider textures, string assetFolder) : IIconSet
{
    private const uint FirstCraftClassIcon = 91031;
    private const float ClassIconMargin = 0.22f;
    private const float DesignMascotSize = 72;

    // Largest first. She's never stretched, so each size is its own picture.
    private static readonly int[] MascotSizes = [144, 96, 72, 48];

    private readonly Dictionary<(MascotPose Pose, int Size), string> mascots = FindMascots(assetFolder);

    public void DrawItem(ImDrawListPtr draw, uint iconId, Vector2 corner, float size) => Draw(draw, iconId, corner, size);

    /// <summary>These pictures are mostly empty margin, so only the middle is drawn.</summary>
    public void DrawClass(ImDrawListPtr draw, CraftClass craftClass, Vector2 corner, float size) =>
        Draw(draw, FirstCraftClassIcon + (uint)craftClass, corner, size, ClassIconMargin);

    public float MascotSize(MascotPose pose) => Pick(pose) is var (size, _) ? size : 0;

    public float DrawMascot(ImDrawListPtr draw, MascotPose pose, Vector2 corner)
    {
        if (Pick(pose) is not var (size, file))
            return 0;

        var start = new Vector2(MathF.Round(corner.X), MathF.Round(corner.Y));
        draw.AddImage(textures.GetFromFile(file).GetWrapOrEmpty().Handle, start, start + new Vector2(size));
        return size;
    }

    private static Dictionary<(MascotPose, int), string> FindMascots(string assetFolder)
    {
        var found = new Dictionary<(MascotPose, int), string>();
        foreach (var (pose, name) in new[] { (MascotPose.Smirk, "smirk-2"), (MascotPose.Puzzled, "puzzled") })
        {
            foreach (var size in MascotSizes)
            {
                var file = Path.Combine(assetFolder, "Mascot", string.Create(CultureInfo.InvariantCulture, $"mascot-{name}-{size}.png"));
                if (File.Exists(file))
                    found[(pose, size)] = file;
            }
        }

        return found;
    }

    private (int Size, string File)? Pick(MascotPose pose)
    {
        foreach (var size in MascotSizes)
        {
            if (size <= Theme.Px(DesignMascotSize) && mascots.TryGetValue((pose, size), out var file))
                return (size, file);
        }

        return null;
    }

    private void Draw(ImDrawListPtr draw, uint iconId, Vector2 corner, float size, float margin = 0)
    {
        var icon = textures.GetFromGameIcon(new GameIconLookup(iconId)).GetWrapOrEmpty();
        draw.AddImage(icon.Handle, corner, corner + new Vector2(size), new Vector2(margin), new Vector2(1 - margin));
    }
}
