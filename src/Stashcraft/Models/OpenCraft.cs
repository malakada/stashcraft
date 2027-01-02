using Stashcraft.Core.Catalog;
using Stashcraft.Core.Crafting;
using Stashcraft.Core.Storage;

namespace Stashcraft.Models;

/// <param name="ToSpend">Null when something on this route has no price.</param>
internal sealed record RouteLine(CraftRoute Route, string Name, long? ToSpend, long? Profit);

internal sealed record MaterialPick(uint ItemId, string Name, StockPick Pick);

internal sealed record MaterialGroup(StorageId Storage, string Name, IReadOnlyList<MaterialPick> Picks);

/// <summary>Everything an open craft shows, for the route the player picked.</summary>
internal sealed class OpenCraft
{
    private OpenCraft(CraftAppraisal craft, CraftRoute route, IReadOnlyList<RouteLine> routes, RouteResult result, PartsView parts)
    {
        Craft = craft;
        Route = route;
        Routes = routes;
        Result = result;
        Parts = parts;
        Path = new CraftPathLayout(parts);
    }

    public CraftAppraisal Craft { get; }

    public CraftRoute Route { get; }

    public IReadOnlyList<RouteLine> Routes { get; }

    public RouteResult Result { get; }

    public PartsView Parts { get; }

    public CraftPathLayout Path { get; }

    /// <summary>One plain line about what's left to do.</summary>
    public required string Verdict { get; init; }

    /// <summary>What to fetch next, once the player has started collecting.</summary>
    public required MaterialPick? Next { get; init; }

    /// <summary>"You're Leatherworker 92 and this needs 100." Null when the player can make it.</summary>
    public required string? LevelNote { get; init; }

    /// <summary>What to fetch from each storage, in the order to visit them. Leaves out what's already in the bags.</summary>
    public required IReadOnlyList<MaterialGroup> Groups { get; init; }

    public IEnumerable<PartRow> Purchases => Parts.Rows.Where(row => row.Source == PartSource.Bought);

    public IEnumerable<PartRow> Collected => Parts.Rows.Where(row => row.IsCollected);

    /// <returns>Null when the craft has lost a price it needs.</returns>
    public static OpenCraft? Create(
        CraftAppraisal craft,
        CraftRoute route,
        CraftAppraiser appraiser,
        PlayerStock stock,
        IReadOnlyDictionary<CraftClass, int>? classLevels,
        Func<uint, string> nameOf,
        bool isEnglish)
    {
        var results = Enum.GetValues<CraftRoute>().ToDictionary(each => each, each => appraiser.AppraiseRoute(craft.Recipe, each));
        if (results[route] is not { } result)
            return null;

        var routes = results.Select(entry => entry.Value is { Plan.IsComplete: true } complete
            ? new RouteLine(entry.Key, NameOf(entry.Key), complete.GilToSpend, complete.Profit)
            : new RouteLine(entry.Key, NameOf(entry.Key), null, null)).ToList();

        var parts = PartsView.Create(result.Plan, stock, nameOf);
        var groups = GroupPicks(parts.Rows);
        return new OpenCraft(craft, route, routes, result, parts)
        {
            Verdict = VerdictFor(parts.Rows, route, result, isEnglish),
            Next = parts.Rows.Any(row => row.IsCollected) ? groups.FirstOrDefault()?.Picks[0] : null,
            LevelNote = LevelNoteFor(craft.Recipe, classLevels),
            Groups = groups,
        };
    }

    private static string NameOf(CraftRoute route) => route switch
    {
        CraftRoute.Cheapest => "Cheapest",
        CraftRoute.CraftEverything => "Craft everything",
        _ => "Buy every part",
    };

    private static List<MaterialGroup> GroupPicks(IReadOnlyList<PartRow> rows) =>
    [
        .. rows
            .Where(row => row.Pick is { IsWithPlayer: false })
            .GroupBy(row => row.Pick!.Storage)
            .Select(storage => new MaterialGroup(
                storage.Key,
                PartsView.StorageName(storage.Key, storage.First().Pick!.StorageName),
                [.. storage
                    .OrderBy(row => row.Pick!.Bag)
                    .ThenBy(row => row.Pick!.Slots[0])
                    .Select(row => new MaterialPick(row.ItemId, row.Name, row.Pick!))]))
            .OrderBy(group => group.Storage.Kind)
            .ThenBy(group => group.Name, StringComparer.CurrentCulture),
    ];

    private static string VerdictFor(IReadOnlyList<PartRow> rows, CraftRoute route, RouteResult result, bool isEnglish)
    {
        var missing = rows.Where(row => row.Source == PartSource.Bought).ToList();
        var collected = rows.Count(row => row.IsCollected);
        var cost = $"({Text.Number(result.GilToSpend)} gil)";
        if (collected == rows.Count)
            return "Every part is in your bags";
        if (collected > 0)
            return $"{collected} of {rows.Count} parts collected";
        if (missing.Count == 0)
            return "You have every part";
        if (route == CraftRoute.BuyEveryPart)
            return $"Buying every part {cost}";
        return missing.Count == 1
            ? $"Just missing {Text.Short(missing[0].Name, isEnglish)} {cost}"
            : $"Missing {missing.Count} parts {cost}";
    }

    private static string? LevelNoteFor(Recipe recipe, IReadOnlyDictionary<CraftClass, int>? classLevels)
    {
        if (classLevels is null || classLevels.GetValueOrDefault(recipe.Class) >= recipe.Level)
            return null;
        var name = Text.Name(recipe.Class);
        var level = classLevels.GetValueOrDefault(recipe.Class);
        var article = recipe.Class is CraftClass.Armorer or CraftClass.Alchemist ? "an" : "a";
        return level > 0
            ? $"You’re {name} {level} and this needs {recipe.Level}. You can still collect the parts."
            : $"This needs {article} {name} at level {recipe.Level}. You can still collect the parts.";
    }
}
