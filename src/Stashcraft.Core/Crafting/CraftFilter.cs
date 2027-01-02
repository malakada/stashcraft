using System.Collections.Immutable;
using System.Globalization;
using Stashcraft.Core.Catalog;

namespace Stashcraft.Core.Crafting;

public enum CraftColumn
{
    Craft,
    Class,
    Sold,
    ToSpend,
    Profit,
}

public sealed record CraftOrder(CraftColumn Column, bool Descending)
{
    public static readonly CraftOrder Default = new(CraftColumn.Profit, Descending: true);

    /// <summary>What a click on a column does: flip it, or start a new one with names up and numbers down.</summary>
    public CraftOrder After(CraftColumn clicked) => clicked == Column
        ? this with { Descending = !Descending }
        : new CraftOrder(clicked, clicked is not (CraftColumn.Craft or CraftColumn.Class));

    public IReadOnlyList<CraftAppraisal> Sort(IEnumerable<CraftAppraisal> crafts)
    {
        ArgumentNullException.ThrowIfNull(crafts);

        var byName = StringComparer.CurrentCultureIgnoreCase;
        var sorted = Column switch
        {
            CraftColumn.Craft => Descending
                ? crafts.OrderByDescending(craft => craft.Item.Name, byName)
                : crafts.OrderBy(craft => craft.Item.Name, byName),
            CraftColumn.Class => By(crafts, craft => (long)craft.Recipe.Class),
            CraftColumn.Sold => By(crafts, craft => craft.Sale.SaleCount),
            CraftColumn.ToSpend => By(crafts, craft => craft.Cheapest.GilToSpend),
            _ => By(crafts, craft => craft.Cheapest.Profit),
        };
        return [.. sorted.ThenBy(craft => craft.Item.Name, byName).ThenBy(craft => craft.Recipe.Id)];
    }

    private IOrderedEnumerable<CraftAppraisal> By(IEnumerable<CraftAppraisal> crafts, Func<CraftAppraisal, long> key) =>
        Descending ? crafts.OrderByDescending(key) : crafts.OrderBy(key);
}

public sealed record LevelRange(int From, int To);

/// <summary>What the player has narrowed the list to. The default hides only crafts their classes can't make.</summary>
public sealed record CraftFilter
{
    public static readonly CraftFilter Default = new();

    private const CompareOptions LooseMatch = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    public string Search { get; init; } = string.Empty;

    public ImmutableSortedSet<CraftClass> Classes { get; init; } = [];

    public ImmutableSortedSet<ItemType> Types { get; init; } = [];

    public bool OwnEveryPart { get; init; }

    public bool MyClassesOnly { get; init; } = true;

    public LevelRange? Level { get; init; }

    public int? MinimumSold { get; init; }

    public long? MaximumSpend { get; init; }

    public int? MinimumCanMake { get; init; }

    public bool HasSearch => !string.IsNullOrWhiteSpace(Search);

    /// <param name="classLevels">The player's levels. Null while they aren't known, when no craft is hidden for its level.</param>
    public bool Matches(CraftAppraisal craft, IReadOnlyDictionary<CraftClass, int>? classLevels)
    {
        ArgumentNullException.ThrowIfNull(craft);

        var recipe = craft.Recipe;
        return MatchesSearch(craft)
            && (Classes.IsEmpty || Classes.Contains(recipe.Class))
            && (Types.IsEmpty || Types.Contains(craft.Item.Type))
            && (!OwnEveryPart || craft.CanMake > 0)
            && (!MyClassesOnly || classLevels is null || classLevels.GetValueOrDefault(recipe.Class) >= recipe.Level)
            && (Level is null || (recipe.Level >= Level.From && recipe.Level <= Level.To))
            && (MinimumSold is null || craft.Sale.SaleCount >= MinimumSold)
            && (MaximumSpend is null || craft.Cheapest.GilToSpend <= MaximumSpend)
            && (MinimumCanMake is null || craft.CanMake >= MinimumCanMake);
    }

    public bool MatchesSearch(CraftAppraisal craft)
    {
        ArgumentNullException.ThrowIfNull(craft);

        return !HasSearch
            || CultureInfo.CurrentCulture.CompareInfo.IndexOf(craft.Item.Name, Search.Trim(), LooseMatch) >= 0;
    }
}
