using System.Numerics;
using Dalamud.Plugin.Services;
using Stashcraft.Core;
using Stashcraft.Models;
using Stashcraft.Services;
using Stashcraft.UI.Components;
using Stashcraft.UI.Fonts;

namespace Stashcraft.UI.Windows;

/// <summary>The storage guide at first, and the craft list after that.</summary>
internal sealed class MainWindow : PluginWindow
{
    private const float GuideMargin = 62;
    private const float MessageMargin = 56;
    private const float SpinnerHeight = 36;

    private readonly CraftBoard board;
    private readonly BoardWorker worker;
    private readonly StorageGuideModel guide;
    private readonly SettingsStore settings;
    private readonly IClock clock;
    private readonly ClassWindow classWindow;
    private readonly FiltersWindow filtersWindow;
    private readonly MaterialsWindow materialsWindow;
    private readonly Toolbar toolbar = new();

    public MainWindow(
        Ui ui,
        IPluginLog log,
        CraftBoard board,
        BoardWorker worker,
        StorageGuideModel guide,
        SettingsStore settings,
        IClock clock,
        ClassWindow classWindow,
        FiltersWindow filtersWindow,
        MaterialsWindow materialsWindow)
        : base("Stashcraft###stashcraft-main", ui, log, Tokens.Color.Wool, hasBorder: false, Tokens.Size.MainWindowWidth, settings)
    {
        this.board = board;
        this.worker = worker;
        this.guide = guide;
        this.settings = settings;
        this.clock = clock;
        this.classWindow = classWindow;
        this.filtersWindow = filtersWindow;
        this.materialsWindow = materialsWindow;
    }

    /// <summary>The list is never shorter than what fills it when nothing matches.</summary>
    protected override float LowestHeight => settings.Current.IsSetUp
        ? Tokens.Size.TitleBar + Tokens.Size.Toolbar + FilterChips.Height + (MessageMargin * 2) + NoMatchesPanel.UsualHeight + Tokens.Size.Footer
        : Tokens.Size.TitleBar + (GuideMargin * 2) + StorageGuidePanel.LowestHeight;

    public override void OnOpen()
    {
        base.OnOpen();
        if (settings.Current.IsSetUp)
            worker.Open();
    }

    public override void OnClose() => worker.Close();

    protected override float? DrawContent(Vector2 corner, Vector2 size) =>
        settings.Current.IsSetUp ? DrawList(corner, size) : DrawGuide(corner, size);

    private float DrawGuide(Vector2 corner, Vector2 size)
    {
        if (TitleBar.Draw(Ui, "Stashcraft", isMain: true))
            IsOpen = false;

        // The same space above and below, whatever the window's height.
        var bar = Theme.Px(Tokens.Size.TitleBar);
        var margin = Theme.Px(GuideMargin);
        var wanted = Theme.Px(StorageGuidePanel.HeightFor(guide.Current));
        var height = Math.Min(wanted, size.Y - bar - (margin * 2));
        var top = bar + MathF.Floor((size.Y - bar - height) / 2);
        if (StorageGuidePanel.Draw(Ui, corner + new Vector2(0, top), new Vector2(size.X, height), guide.Current))
        {
            settings.Current.IsSetUp = true;
            settings.Save();
            worker.Open();
        }

        return bar + (margin * 2) + wanted;
    }

    /// <returns>The height that shows the whole list, up to the design's.</returns>
    private float DrawList(Vector2 corner, Vector2 size)
    {
        var view = board.View;
        if (TitleBar.Draw(Ui, "Stashcraft", PriceAge(), isMain: true))
            IsOpen = false;

        var top = corner + new Vector2(0, Theme.Px(Tokens.Size.TitleBar));
        DrawToolbar(top, size.X, view);
        top.Y += Theme.Px(Tokens.Size.Toolbar);

        var bottom = corner.Y + size.Y - Theme.Px(Tokens.Size.Footer);
        var (refresh, toggled) = FooterBar.Draw(
            Ui, new Vector2(corner.X, bottom), size.X, board.IsRefreshing, settings.Current.RegenerateOnRefresh);
        if (refresh)
            worker.RefreshPrices();
        if (toggled)
        {
            settings.Current.RegenerateOnRefresh = !settings.Current.RegenerateOnRefresh;
            settings.Save();
        }

        var middle = new Vector2(corner.X + (size.X / 2), (top.Y + bottom) / 2);
        switch (view.State)
        {
            case BoardState.LoggedOut:
                Ui.Line(TextStyle.Lead, middle, "Log in to a character to start.", Tokens.Color.Chalk, Align.Center);
                return 0;
            case BoardState.Starting:
                Glyphs.Spinner(middle - new Vector2(0, Theme.Px(SpinnerHeight / 2)), Tokens.Color.Chalk);
                Ui.Line(TextStyle.Lead, middle + new Vector2(0, Theme.Px(SpinnerHeight / 2)), "Loading prices", Tokens.Color.Chalk, Align.Center);
                return 0;
        }

        top.Y += DrawChips(top, size.X, view);
        if (view.NoMatches is { } message)
        {
            var height = NoMatchesPanel.HeightOf(Ui, size.X, message);
            var start = new Vector2(middle.X, MathF.Round((top.Y + bottom - height) / 2));
            if (NoMatchesPanel.Draw(Ui, start, size.X, message) is { } action)
                Follow(action);
            return top.Y - corner.Y + height + Theme.Px((MessageMargin * 2) + Tokens.Size.Footer);
        }

        if (ColumnHeader.Draw(Ui, top, size.X, view.Request.Order) is { } column)
            board.SortBy(column);
        top.Y += Theme.Px(Tokens.Size.ColumnHeader);

        var result = CraftTable.Draw(
            Ui, top, new Vector2(size.X, bottom - top.Y), view.Rows, view.Opened, board.StateOf, board.StateOf);
        if (board.IsRefreshing)
            board.LookAt(view.Rows.Take(result.Visible));
        if (result.Toggled is { } recipe)
            board.Toggle(recipe);
        if (result.Route is { } route)
            board.Pick(route);
        if (result.FindMaterials && view.Opened is { } opened)
            materialsWindow.Show(opened.Craft.Recipe.Id, opened.Route);

        var whole = top.Y - corner.Y + CraftTable.HeightOf(view.Rows, view.Opened) + Theme.Px(Tokens.Size.Footer);
        return Math.Min(whole, Theme.Px(Tokens.Size.MainWindowHeight));
    }

    private void DrawToolbar(Vector2 corner, float width, BoardView view)
    {
        // What was asked for, not what's on screen, so the controls answer at once.
        var request = board.Request;
        var filter = request.Filter;
        var isAll = request.Tab == CraftTab.AllRecipes;
        var recommended = view.State == BoardState.Ready ? Text.ShortNumber(view.RecommendedCount) : null;
        var result = toolbar.Draw(
            Ui,
            corner,
            width,
            [new TabView("Recommended", !isAll, recommended), new TabView("All recipes", isAll)],
            isAll ? "Search all recipes" : "Search crafts",
            filter.Search,
            [
                new FilterBoxView(FilterView.ClassLabel(filter), !filter.Classes.IsEmpty),
                new FilterBoxView(FilterView.TypeLabel(filter), !filter.Types.IsEmpty),
                new FilterBoxView("More filters", FilterView.HasMore(filter)),
            ]);

        if (result.Tab is { } tab)
            board.Show(tab == 0 ? CraftTab.Recommended : CraftTab.AllRecipes);
        if (result.Search is { } search)
            board.Use(filter with { Search = search });
        if (result.Filter == 0)
            classWindow.Toggle();
        else if (result.Filter is not null)
            filtersWindow.Toggle();
    }

    /// <returns>The height it took. Nothing shows while nothing is filtered.</returns>
    private float DrawChips(Vector2 corner, float width, BoardView view)
    {
        var filter = view.Request.Filter;
        var active = FilterView.Active(filter);
        if (active.Count == 0 && !filter.HasSearch)
            return 0;

        var (removed, reset) = FilterChips.Draw(
            Ui, corner, width, FilterView.CountLabel(view.Rows.Count, filter), [.. active.Select(each => each.Label)]);
        if (reset)
            board.Use(FilterView.Reset(board.Request.Filter));
        else if (removed is { } index)
            board.Use(active[index].Without);
        return Theme.Px(FilterChips.Height);
    }

    private void Follow(NoMatchesAction action)
    {
        var filter = board.Request.Filter;
        switch (action)
        {
            case NoMatchesAction.ShowHidden:
                // It may be hidden by its level or by not being recommended, so everything but the search goes.
                board.Show(CraftTab.AllRecipes);
                board.Use(FilterView.Reset(filter) with { MyClassesOnly = false });
                break;
            case NoMatchesAction.ClearSearch:
                board.Use(filter with { Search = string.Empty });
                break;
            case NoMatchesAction.ResetFilters:
                board.Use(FilterView.Reset(filter));
                break;
            default:
                board.Show(CraftTab.AllRecipes);
                break;
        }
    }

    private string PriceAge() => board.PricesUpdatedAt is { } updated
        ? $"Prices from {Text.Ago(clock.Now - updated)}"
        : string.Empty;
}
