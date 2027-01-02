namespace Stashcraft.UI;

/// <summary>
/// Decides when a window's height follows its content. It fits when it opens, then only grows.
/// Once the player resizes it, the height is theirs.
/// </summary>
internal sealed class WindowHeight
{
    // ImGui rounds sizes to whole pixels.
    private const float Tolerance = 1.5f;

    private bool isOpening = true;
    private float? asked;
    private float scale;

    public bool IsSetByPlayer { get; set; }

    public void Open() => isOpening = true;

    /// <param name="wanted">The content's height.</param>
    /// <param name="actual">The window's height in the last frame.</param>
    /// <returns>The height to change to, or null to leave it alone.</returns>
    public float? Next(float wanted, float actual, float interfaceScale)
    {
        if (IsSetByPlayer)
            return null;
        if (!isOpening && asked is { } last && Math.Abs(actual - last) > Tolerance)
        {
            IsSetByPlayer = true;
            return null;
        }

        var isRescaled = scale != interfaceScale;
        if (!isOpening && !isRescaled && wanted <= actual + Tolerance)
            return null;

        isOpening = false;
        scale = interfaceScale;
        asked = MathF.Ceiling(wanted);
        return asked;
    }
}
