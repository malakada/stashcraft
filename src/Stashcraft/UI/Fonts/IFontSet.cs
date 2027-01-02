namespace Stashcraft.UI.Fonts;

internal interface IFontSet
{
    /// <summary>Uses a style until the result is disposed.</summary>
    IDisposable Use(TextStyle style);
}
