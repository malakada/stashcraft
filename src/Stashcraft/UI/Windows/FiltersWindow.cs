using System.Numerics;
using Dalamud.Plugin.Services;
using Stashcraft.Core.Catalog;
using Stashcraft.Models;
using Stashcraft.UI.Components;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Windows;

/// <summary>Every filter that isn't the class.</summary>
internal sealed class FiltersWindow : PluginWindow
{
    private const float Padding = 26;
    private const float LinkHeight = 22;
    private const float SectionTop = 18;
    private const float SectionBottom = 20;
    private const float HeadingHeight = 24;
    private const float Gap = 14;
    private const float CheckHeight = 40;
    private const float CheckPitch = 44;
    private const float SwitchHeight = 26;
    private const float SelectHeight = 36;

    private static readonly ItemType[] Types = Enum.GetValues<ItemType>();

    private readonly CraftBoard board;

    public FiltersWindow(Ui ui, IPluginLog log, CraftBoard board)
        : base("Type and more filters###stashcraft-filters", ui, log, Tokens.Color.Wool, hasBorder: true, Tokens.Size.FloatWidth)
    {
        this.board = board;
        RespectCloseHotkey = false;
    }

    protected override float? DrawContent(Vector2 corner, Vector2 size)
    {
        if (TitleBar.Draw(Ui, "Type and more filters"))
            IsOpen = false;

        var filter = board.Request.Filter;
        var changed = filter;
        var width = size.X - Theme.Px(Padding * 2);
        var at = Ui.At(corner, Padding, Tokens.Size.TitleBar);

        DrawHeading(ref at, "Type");
        for (var i = 0; i < Types.Length; i++)
        {
            var type = Types[i];
            var isOn = filter.Types.Contains(type);
            var cell = at + new Vector2(i % 2 * ((width + Theme.Px(10)) / 2), i / 2 * Theme.Px(CheckPitch));
            if (Toggles.Checkbox(Ui, $"type{i}", cell, Theme.Px(CheckHeight), Text.Name(type), isOn))
                changed = filter with { Types = isOn ? filter.Types.Remove(type) : filter.Types.Add(type) };
        }

        at.Y += ((Types.Length + 1) / 2 * Theme.Px(CheckPitch)) - Theme.Px(CheckPitch - CheckHeight);
        EndSection(ref at, width);

        DrawHeading(ref at, "What I can do");
        if (Toggles.Switch(Ui, "own-every-part", at, width, "Only crafts I own every part for", filter.OwnEveryPart))
            changed = filter with { OwnEveryPart = !filter.OwnEveryPart };
        at.Y += Theme.Px(SwitchHeight + Gap);
        if (Toggles.Switch(Ui, "my-classes", at, width, "Only crafts my classes can make", filter.MyClassesOnly))
            changed = filter with { MyClassesOnly = !filter.MyClassesOnly };
        at.Y += Theme.Px(SwitchHeight);
        EndSection(ref at, width);

        DrawHeading(ref at, "Numbers");
        if (Pick(ref at, width, "Level", FilterView.Levels, filter.Level, FilterView.Label, out var level))
            changed = filter with { Level = level };
        if (Pick(ref at, width, "Sold in 30 days, at least", FilterView.Sold, filter.MinimumSold, number => FilterView.Label(number), out var sold))
            changed = filter with { MinimumSold = sold };
        if (Pick(ref at, width, "Spend, at most", FilterView.Spend, filter.MaximumSpend, FilterView.Label, out var spend))
            changed = filter with { MaximumSpend = spend };
        if (Pick(ref at, width, "Can make, at least", FilterView.CanMake, filter.MinimumCanMake, number => FilterView.Label(number), out var make))
            changed = filter with { MinimumCanMake = make };
        at.Y -= Theme.Px(Gap);
        EndSection(ref at, width);

        at.Y += Theme.Px(SectionTop);
        var view = board.View;
        if (view.State == BoardState.Ready)
            Ui.Line(TextStyle.Body, at + new Vector2(0, Theme.Px(10)), FilterView.MatchLabel(view.Rows.Count), Tokens.Color.Chalk);
        if (Buttons.Link(Ui, "reset", at + new Vector2(width, 0), "Reset filters", Align.Right))
            changed = FilterView.Reset(filter);

        if (!ReferenceEquals(changed, filter))
            board.Use(changed);
        return at.Y + Theme.Px(LinkHeight + Padding) - corner.Y;
    }

    private static void EndSection(ref Vector2 at, float width)
    {
        at.Y += Theme.Px(SectionBottom);
        Stitch.Across(at, width, Tokens.Color.Chalk, 0.45f);
        at.Y += Theme.Px(Tokens.Stitch.Thickness);
    }

    private void DrawHeading(ref Vector2 at, string name)
    {
        at.Y += Theme.Px(SectionTop);
        Ui.Line(TextStyle.Section, at + new Vector2(0, Theme.Px(HeadingHeight / 2)), name, Tokens.Color.Chalk);
        at.Y += Theme.Px(HeadingHeight + Gap);
    }

    private bool Pick<T>(ref Vector2 at, float width, string label, IReadOnlyList<T> options, T chosen, Func<T, string> name, out T picked)
    {
        var index = Math.Max(0, options.ToList().IndexOf(chosen));
        var result = Toggles.Select(Ui, label, at, width, label, [.. options.Select(name)], index);
        at.Y += Theme.Px(SelectHeight + Gap);
        picked = options[result ?? index];
        return result is not null;
    }
}
