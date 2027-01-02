using Stashcraft.Core.Crafting;

namespace Stashcraft.Models;

internal enum NoMatchesAction
{
    ShowHidden,
    ClearSearch,
    ResetFilters,
    ShowAllRecipes,
}

/// <summary>What an empty list says, and the ways out of it.</summary>
internal sealed record NoMatches(string Title, string Explanation, IReadOnlyList<(NoMatchesAction Action, string Label)> Actions)
{
    private static readonly (NoMatchesAction, string) ClearSearch = (NoMatchesAction.ClearSearch, "Clear the search");
    private static readonly (NoMatchesAction, string) ResetFilters = (NoMatchesAction.ResetFilters, "Reset filters");

    /// <param name="all">Every craft with a complete price.</param>
    public static NoMatches Explain(CraftFilter filter, bool isRecommendedOnly, IReadOnlyCollection<CraftAppraisal> all)
    {
        if (!filter.HasSearch)
        {
            return isRecommendedOnly && filter == CraftFilter.Default
                ? new NoMatches(
                    "Nothing to recommend yet",
                    "Open more of your storage, or look through every recipe.",
                    [(NoMatchesAction.ShowAllRecipes, "All recipes")])
                : new NoMatches("No recipe matches your filters", "Try taking one off.", [ResetFilters]);
        }

        var search = filter.Search.Trim();
        var hidden = all.Where(filter.MatchesSearch).ToList();
        var byClass = filter.Classes.Count == 1;
        var title = byClass
            ? $"No {Text.Name(filter.Classes[0])} recipe matches “{search}”"
            : $"No recipe matches “{search}”";
        if (hidden.Count == 0)
            return new NoMatches(title, "Check the spelling, or try a shorter word.", [ClearSearch]);

        var classes = hidden.Select(craft => craft.Recipe.Class).Distinct().ToList();
        var kind = classes.Count == 1 ? $"{Text.Name(classes[0])} " : string.Empty;
        var found = hidden.Count == 1
            ? $"There’s one {kind}recipe with that name"
            : $"There are {hidden.Count} {kind}recipes with that name";
        var it = hidden.Count == 1 ? "it" : "them";
        var reason = (filter with { Classes = [] }) == (CraftFilter.Default with { Search = filter.Search }) && !filter.Classes.IsEmpty
            && hidden.TrueForAll(craft => !filter.Classes.Contains(craft.Recipe.Class))
            ? $"but your class filter is hiding {it}."
            : isRecommendedOnly && filter == (CraftFilter.Default with { Search = filter.Search })
                ? $"but {(hidden.Count == 1 ? "it isn’t" : "they aren’t")} recommended."
                : $"but your filters are hiding {it}.";
        var show = hidden.Count == 1 ? "Show the hidden recipe" : "Show the hidden recipes";
        return new NoMatches(title, $"{found}, {reason}", [(NoMatchesAction.ShowHidden, show), ClearSearch]);
    }
}
