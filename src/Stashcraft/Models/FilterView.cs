using Stashcraft.Core.Crafting;

namespace Stashcraft.Models;

/// <summary>A filter that's on, and the filter without it.</summary>
internal sealed record ActiveFilter(string Label, CraftFilter Without);

/// <summary>How the filters read on screen: the two boxes, the chips and the lists of numbers to pick from.</summary>
internal static class FilterView
{
    public static readonly IReadOnlyList<LevelRange?> Levels =
        [null, new(1, 50), new(51, 60), new(61, 70), new(71, 80), new(81, 90), new(91, 100)];

    public static readonly IReadOnlyList<int?> Sold = [null, 4, 10, 25, 50, 100];

    public static readonly IReadOnlyList<long?> Spend = [null, 0, 1_000, 10_000, 100_000, 1_000_000];

    public static readonly IReadOnlyList<int?> CanMake = [null, 1, 2, 5, 10];

    public static string ClassLabel(CraftFilter filter) => filter.Classes.Count switch
    {
        0 => "Any class",
        1 => Text.Name(filter.Classes[0]),
        var count => $"{count} classes",
    };

    public static string TypeLabel(CraftFilter filter) => filter.Types.Count switch
    {
        0 => "Any type",
        1 => Text.Name(filter.Types[0]),
        var count => $"{count} types",
    };

    /// <summary>True when a filter without its own box is on.</summary>
    public static bool HasMore(CraftFilter filter) => More(filter).Any();

    public static IReadOnlyList<ActiveFilter> Active(CraftFilter filter) =>
    [
        .. filter.Classes.Select(each => new ActiveFilter(Text.Name(each), filter with { Classes = filter.Classes.Remove(each) })),
        .. filter.Types.Select(each => new ActiveFilter(Text.Name(each), filter with { Types = filter.Types.Remove(each) })),
        .. More(filter),
    ];

    /// <summary>Everything back to how it starts, but still searching.</summary>
    public static CraftFilter Reset(CraftFilter filter) => CraftFilter.Default with { Search = filter.Search };

    public static string CountLabel(int count, CraftFilter filter) =>
        count > 0 && filter.HasSearch ? $"{MatchLabel(count)} “{filter.Search.Trim()}”" : Text.Recipes(count);

    public static string MatchLabel(int count) => count == 1 ? "1 recipe matches" : $"{Text.Recipes(count)} match";

    public static string Label(LevelRange? level) => level is null ? "Any" : $"{level.From} to {level.To}";

    public static string Label(long? number) => number is { } chosen ? Text.Number(chosen) : "Any";

    private static IEnumerable<ActiveFilter> More(CraftFilter filter)
    {
        if (filter.OwnEveryPart)
            yield return new ActiveFilter("Own every part", filter with { OwnEveryPart = false });
        if (filter.Level is { } level)
            yield return new ActiveFilter($"Level {Label(level)}", filter with { Level = null });
        if (filter.MinimumSold is { } sold)
            yield return new ActiveFilter($"Sold {Text.Number(sold)} or more", filter with { MinimumSold = null });
        if (filter.MaximumSpend is { } spend)
            yield return new ActiveFilter($"Spend {Text.Number(spend)} or less", filter with { MaximumSpend = null });
        if (filter.MinimumCanMake is { } make)
            yield return new ActiveFilter($"Can make {Text.Number(make)} or more", filter with { MinimumCanMake = null });
    }
}
