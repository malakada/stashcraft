using System.Numerics;
using Dalamud.Bindings.ImGui;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI;

internal enum Align
{
    Left,
    Center,
    Right,
}

/// <summary>Everything a component needs to draw: text, icons and things to click. Positions are screen pixels.</summary>
internal sealed class Ui(IFontSet fonts, IIconSet icons)
{
    private const char LastLatinLetter = '\u024F';
    private const char FirstPunctuation = '\u2000';
    private const char LastPunctuation = '\u206F';

    public IIconSet Icons => icons;

    public static ImDrawListPtr Draw => ImGui.GetWindowDrawList();

    public static Vector2 At(Vector2 origin, float x, float y) => origin + new Vector2(Theme.Px(x), Theme.Px(y));

    public static void Fill(Vector2 corner, Vector2 size, Vector4 color, float opacity = 1) =>
        Draw.AddRectFilled(corner, corner + size, Theme.Packed(color, opacity));

    public static void Outline(Vector2 corner, Vector2 size, Vector4 color, float thickness)
    {
        // ImGui already moves the line in by half a pixel.
        var inset = new Vector2((thickness - 1) / 2);
        Draw.AddRect(corner + inset, corner + size - inset, Theme.Packed(color), 0, ImDrawFlags.None, thickness);
    }

    /// <summary>A click target with nothing drawn. One that isn't enabled still says when it's hovered.</summary>
    public static bool Hit(string id, Vector2 corner, Vector2 size, out bool isHovered, bool isEnabled = true)
    {
        ImGui.SetCursorScreenPos(corner);
        var clicked = ImGui.InvisibleButton(id, Vector2.Max(size, Vector2.One));
        isHovered = ImGui.IsItemHovered();
        if (isHovered && isEnabled)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        return clicked && isEnabled;
    }

    public IDisposable Use(TextStyle style) => fonts.Use(style);

    public Vector2 Measure(TextStyle style, string text)
    {
        using (fonts.Use(StyleFor(style, text)))
            return ImGui.CalcTextSize(text);
    }

    /// <summary>Draws one line centered on <paramref name="middle"/>'s height.</summary>
    /// <param name="room">Anything wider is cut short with "…". 0 means there's no limit.</param>
    /// <returns>How wide the drawn text is.</returns>
    public float Line(TextStyle style, Vector2 middle, string text, Vector4 color, Align align = Align.Left, float room = 0)
    {
        using var font = fonts.Use(StyleFor(style, text));
        var size = ImGui.CalcTextSize(text);
        if (room > 0 && size.X > room)
        {
            text = Shorten(text, room);
            size = ImGui.CalcTextSize(text);
        }

        var left = align switch
        {
            Align.Center => middle.X - (size.X / 2),
            Align.Right => middle.X - size.X,
            _ => middle.X,
        };
        Draw.AddText(
            new Vector2(MathF.Round(left), MathF.Round(middle.Y - (size.Y / 2))),
            Theme.Packed(color),
            text);
        return size.X;
    }

    /// <summary>Draws text that wraps, with its first line at the top of the space.</summary>
    /// <returns>The height it took.</returns>
    public float Paragraph(TextStyle style, Vector2 corner, string text, Vector4 color, float width, float lineHeight, Align align = Align.Left)
    {
        var y = corner.Y;
        foreach (var line in Wrap(style, text, width))
        {
            var x = align == Align.Center ? corner.X + (width / 2) : corner.X;
            Line(style, new Vector2(x, y + (lineHeight / 2)), line, color, align);
            y += lineHeight;
        }

        return y - corner.Y;
    }

    public List<string> Wrap(TextStyle style, string text, float width)
    {
        using var font = fonts.Use(StyleFor(style, text));
        var lines = new List<string>();
        var line = string.Empty;
        foreach (var word in text.Split(' '))
        {
            var longer = line.Length == 0 ? word : $"{line} {word}";
            if (line.Length > 0 && ImGui.CalcTextSize(longer).X > width)
            {
                lines.Add(line);
                longer = word;
            }

            line = longer;
        }

        lines.Add(line);
        return lines;
    }

    public void Tooltip(string text)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(Theme.Px(10), Theme.Px(6)));
        ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, 0f);
        ImGui.PushStyleColor(ImGuiCol.PopupBg, Tokens.Color.Chalk);
        ImGui.PushStyleColor(ImGuiCol.Text, Tokens.Color.Wool);
        ImGui.BeginTooltip();
        using (fonts.Use(StyleFor(TextStyle.CaptionStrong, text)))
            ImGui.TextUnformatted(text);
        ImGui.EndTooltip();
        ImGui.PopStyleColor(2);
        ImGui.PopStyleVar(2);
    }

    /// <summary>Only some sizes carry the game's own letters, so Japanese text borrows the nearest one that does.</summary>
    public static TextStyle StyleFor(TextStyle style, string text)
    {
        foreach (var letter in text)
        {
            if (letter <= LastLatinLetter || letter is >= FirstPunctuation and <= LastPunctuation)
                continue;
            return style switch
            {
                TextStyle.Caption or TextStyle.CaptionStrong or TextStyle.Control => TextStyle.ControlStrong,
                TextStyle.Body or TextStyle.BodyStrong or TextStyle.Lead or TextStyle.StorageName => TextStyle.BodyMedium,
                TextStyle.Verdict or TextStyle.Section => TextStyle.BodyMedium,
                TextStyle.Message or TextStyle.Heading => TextStyle.CraftName,
                _ => style,
            };
        }

        return style;
    }

    private static string Shorten(string text, float room)
    {
        var (fits, tooLong) = (0, text.Length);
        while (tooLong - fits > 1)
        {
            var middle = (fits + tooLong) / 2;
            if (ImGui.CalcTextSize($"{text[..middle].TrimEnd()}…").X <= room)
                fits = middle;
            else
                tooLong = middle;
        }

        return $"{text[..fits].TrimEnd()}…";
    }
}
