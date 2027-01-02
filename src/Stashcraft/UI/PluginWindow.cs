using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using Stashcraft.Services;

namespace Stashcraft.UI;

/// <summary>
/// What every window shares: the design's look, our own title bar, a height that comes from what's in it,
/// and never letting an error reach the game.
/// </summary>
internal abstract class PluginWindow : Window
{
    private const float TallestHeight = 4000;

    private const ImGuiWindowFlags Ours =
        ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoCollapse;

    private readonly IPluginLog log;
    private readonly Vector4 background;
    private readonly bool hasBorder;
    private readonly float width;
    private readonly SettingsStore? settings;
    private readonly WindowHeight height = new();
    private (float Wanted, float Actual)? measured;
    private bool hasGrown;
    private bool hasFailed;

    /// <param name="width">Before scaling. Only the height can change.</param>
    /// <param name="settings">Remembers that the player resized the window. Null when it can't be resized.</param>
    protected PluginWindow(string name, Ui ui, IPluginLog log, Vector4 background, bool hasBorder, float width, SettingsStore? settings = null)
        : base(name, settings is null ? Ours | ImGuiWindowFlags.NoResize : Ours)
    {
        Ui = ui;
        this.log = log;
        this.background = background;
        this.hasBorder = hasBorder;
        this.width = width;
        this.settings = settings;
        height.IsSetByPlayer = settings?.Current.ResizedWindows.Contains(Id) ?? false;
    }

    protected Ui Ui { get; }

    /// <summary>The shortest the player can make it, before scaling.</summary>
    protected virtual float LowestHeight => Tokens.Size.TitleBar * 2;

    private string Id => WindowName[(WindowName.LastIndexOf('#') + 1)..];

    public override void OnOpen()
    {
        height.Open();
        measured = null;
    }

    public sealed override void PreDraw()
    {
        Size = null;
        if (measured is { } last)
        {
            var wasSetByPlayer = height.IsSetByPlayer;
            if (height.Next(Math.Min(last.Wanted, ImGui.GetMainViewport().WorkSize.Y), last.Actual, Theme.Scale) is { } next)
            {
                // Dalamud scales it back up, and ImGui drops the fraction that can leave.
                Size = new Vector2(width, (next + 0.25f) / Theme.Scale);
                SizeCondition = ImGuiCond.Always;
                hasGrown = true;
            }

            if (height.IsSetByPlayer && !wasSetByPlayer && settings is not null)
            {
                settings.Current.ResizedWindows.Add(Id);
                settings.Save();
            }
        }

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(width, LowestHeight),
            MaximumSize = new Vector2(width, TallestHeight),
        };
        Theme.PushWindow(background, hasBorder);
    }

    public sealed override void PostDraw() => Theme.PopWindow();

    public sealed override void Draw()
    {
        try
        {
            if (hasGrown)
                KeepOnScreen();
            hasGrown = false;

            var size = ImGui.GetWindowSize();
            if (DrawContent(ImGui.GetWindowPos(), size) is { } wanted)
                measured = (Math.Max(wanted, Theme.Px(LowestHeight)), size.Y);
        }
        catch (Exception error)
        {
            if (!hasFailed)
                log.Error(error, "{Window} couldn't be drawn", GetType().Name);
            hasFailed = true;
        }
    }

    /// <returns>The height the content needs in pixels, or null when there's nothing to show yet.</returns>
    protected abstract float? DrawContent(Vector2 corner, Vector2 size);

    /// <summary>Moves the window up if growing took its bottom edge out of the game.</summary>
    private static void KeepOnScreen()
    {
        var screen = ImGui.GetMainViewport();
        if (ImGui.GetWindowViewport().ID != screen.ID)
            return;

        var corner = ImGui.GetWindowPos();
        var lowest = screen.WorkPos.Y + screen.WorkSize.Y - ImGui.GetWindowHeight();
        if (corner.Y > lowest)
            ImGui.SetWindowPos(new Vector2(corner.X, Math.Max(screen.WorkPos.Y, lowest)));
    }
}
