using Dalamud.Interface;
using Dalamud.Interface.ManagedFontAtlas;

namespace Stashcraft.UI.Fonts;

internal enum TextStyle
{
    Caption,
    CaptionStrong,
    Control,
    ControlStrong,
    Body,
    BodyMedium,
    BodyStrong,
    Lead,
    StorageName,
    Verdict,
    Section,
    AppName,
    CraftName,
    RowProfit,
    OpenProfit,
    Message,
    Heading,
    Welcome,
}

/// <summary>Every text style in the design, in one atlas that Dalamud rebuilds when the interface scale changes.</summary>
internal sealed class FontBook : IFontSet, IDisposable
{
    private const string Display = "bodoni-moda/BodoniModa-SemiBold.ttf";
    private const string Regular = "hanken-grotesk/HankenGrotesk-Regular.ttf";
    private const string Medium = "hanken-grotesk/HankenGrotesk-Medium.ttf";
    private const string SemiBold = "hanken-grotesk/HankenGrotesk-SemiBold.ttf";

    // Only styles that show item names carry the game's font. Its Japanese set is large at every size.
    private static readonly Dictionary<TextStyle, FontSpec> Specs = new()
    {
        [TextStyle.Caption] = new(Regular, Tokens.TextSize.Caption),
        [TextStyle.CaptionStrong] = new(SemiBold, Tokens.TextSize.Caption),
        [TextStyle.Control] = new(Medium, Tokens.TextSize.Control),
        [TextStyle.ControlStrong] = new(SemiBold, Tokens.TextSize.Control, ShowsItemNames: true),
        [TextStyle.Body] = new(Regular, Tokens.TextSize.Body),
        [TextStyle.BodyMedium] = new(Medium, Tokens.TextSize.Body, ShowsItemNames: true),
        [TextStyle.BodyStrong] = new(SemiBold, Tokens.TextSize.Body),
        [TextStyle.Lead] = new(Regular, Tokens.TextSize.Lead),
        [TextStyle.StorageName] = new(SemiBold, Tokens.TextSize.StorageName),
        [TextStyle.Verdict] = new(Display, Tokens.TextSize.Verdict),
        [TextStyle.Section] = new(Display, Tokens.TextSize.Section),
        [TextStyle.AppName] = new(Display, Tokens.TextSize.AppName),
        [TextStyle.CraftName] = new(Display, Tokens.TextSize.CraftName, ShowsItemNames: true),
        [TextStyle.RowProfit] = new(Display, Tokens.TextSize.RowProfit),
        [TextStyle.OpenProfit] = new(Display, Tokens.TextSize.OpenProfit),
        [TextStyle.Message] = new(Display, Tokens.TextSize.Message),
        [TextStyle.Heading] = new(Display, Tokens.TextSize.Heading),
        [TextStyle.Welcome] = new(Display, Tokens.TextSize.Welcome),
    };

    private readonly IFontAtlas atlas;
    private readonly Dictionary<TextStyle, IFontHandle> handles = [];

    public FontBook(IUiBuilder uiBuilder, string fontFolder)
    {
        atlas = uiBuilder.CreateFontAtlas(FontAtlasAutoRebuildMode.Async, isGlobalScaled: true, debugName: "Stashcraft");
        try
        {
            var files = Specs.Values.Select(spec => spec.File).Distinct()
                .ToDictionary(file => file, file => TrueTypeFont.Read(Path.Combine(fontFolder, file)));
            using (atlas.SuppressAutoRebuild())
            {
                foreach (var (style, spec) in Specs)
                    handles[style] = CreateHandle(Path.Combine(fontFolder, spec.File), spec, files[spec.File]);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public Exception? LoadError => handles.Values.Select(handle => handle.LoadException).FirstOrDefault(error => error is not null);

    public bool IsReady => handles.Values.All(handle => handle.Available);

    public int TextureCount => atlas.HasBuiltAtlas ? atlas.ImAtlas.Textures.Size : 0;

    /// <summary>Uses a style until the result is disposed. Falls back to Dalamud's font while the atlas is building.</summary>
    public IDisposable Use(TextStyle style) => handles[style].Push();

    public void Dispose()
    {
        foreach (var handle in handles.Values)
            handle.Dispose();
        handles.Clear();
        atlas.Dispose();
    }

    private IFontHandle CreateHandle(string path, FontSpec spec, TrueTypeFont file) =>
        atlas.NewDelegateFontHandle(build => build.OnPreBuild(toolkit =>
        {
            var font = toolkit.AddFontFromFile(path, new SafeFontConfig
            {
                SizePx = spec.Size * file.LineHeightPerEm,
                GlyphRanges = file.OwnRanges,
            });
            if (spec.ShowsItemNames)
                GameGlyphs.AddTo(font, spec.Size, file.FallbackRanges, toolkit);
            toolkit.Font = font;
        }));

    private sealed record FontSpec(string File, float Size, bool ShowsItemNames = false);
}
