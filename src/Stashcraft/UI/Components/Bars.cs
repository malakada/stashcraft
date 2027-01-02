using System.Numerics;
using Dalamud.Bindings.ImGui;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Components;

/// <summary>The bar at the top of every window. Dragging it moves the window, as ImGui does for any empty space.</summary>
internal static class TitleBar
{
    private const float LeftPadding = 28;
    private const float CloseFromRight = 27;
    private const float StatusGap = 28;

    /// <param name="isMain">True for the window that carries the plugin's own name.</param>
    /// <returns>True when the player closes the window.</returns>
    public static bool Draw(Ui ui, string name, string status = "", bool isMain = false)
    {
        var corner = ImGui.GetWindowPos();
        var size = new Vector2(ImGui.GetWindowWidth(), Theme.Px(Tokens.Size.TitleBar));
        Ui.Fill(corner, size, Tokens.Color.Bar);

        var middle = corner.Y + (size.Y / 2);
        ui.Line(isMain ? TextStyle.AppName : TextStyle.BodyStrong, new Vector2(corner.X + Theme.Px(LeftPadding), middle), name, Tokens.Color.Chalk);
        var close = new Vector2(corner.X + size.X - Theme.Px(CloseFromRight), middle);
        if (status.Length > 0)
            ui.Line(TextStyle.Caption, close - new Vector2(Theme.Px(StatusGap), 0), status, Tokens.Color.Chalk, Align.Right);
        return Buttons.Icon(ui, "close", close, (at, color) => Glyphs.Close(at, color), "Close");
    }
}

/// <summary>The bar at the bottom of the main window.</summary>
internal static class FooterBar
{
    private const float RefreshX = 37;
    private const float CheckboxX = 68;

    /// <returns>Whether the player asked for new prices, and whether they changed the tick.</returns>
    public static (bool Refresh, bool Toggled) Draw(Ui ui, Vector2 corner, float width, bool isRefreshing, bool regenerates)
    {
        var size = new Vector2(width, Theme.Px(Tokens.Size.Footer));
        Ui.Fill(corner, size, Tokens.Color.Bar);
        var middle = corner.Y + (size.Y / 2);
        var refresh = Buttons.Icon(
            ui,
            "refresh",
            new Vector2(corner.X + Theme.Px(RefreshX), middle),
            (at, color) =>
            {
                if (isRefreshing)
                    Glyphs.Spinner(at, color);
                else
                    Glyphs.Refresh(at, color);
            },
            isRefreshing ? "Loading newer prices" : "Refresh prices");
        var toggled = Toggles.Checkbox(
            ui, "regenerate", new Vector2(corner.X + Theme.Px(CheckboxX), corner.Y), size.Y, "Regenerate recommendations?", regenerates, isSmall: true);
        return (refresh && !isRefreshing, toggled);
    }
}
