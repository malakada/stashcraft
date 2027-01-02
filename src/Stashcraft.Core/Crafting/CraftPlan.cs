using Stashcraft.Core.Catalog;
using Stashcraft.Core.Pricing;

namespace Stashcraft.Core.Crafting;

public enum CraftRoute
{
    Cheapest,
    CraftEverything,
    BuyEveryPart,
}

/// <param name="Cost">Null when there's no price to buy it at.</param>
public sealed record Purchase(uint ItemId, int Quantity, long? Cost, PurchaseSource Source);

/// <summary>Crafting one of the parts along the way.</summary>
public sealed record CraftStep(Recipe Recipe, int Crafts, IReadOnlyList<PlannedPart> Parts)
{
    public int Made => Crafts * Recipe.Yield;
}

/// <summary>One ingredient, and everywhere its quantity comes from. The sources add up to the quantity.</summary>
/// <param name="FromLeftovers">Taken from an earlier step that had to make more than it needed.</param>
public sealed record PlannedPart(
    uint ItemId,
    int Quantity,
    int Owned,
    int FromLeftovers,
    CraftStep? Crafted,
    Purchase? Bought)
{
    public int FromCraft => Crafted is null ? 0 : Quantity - Owned - FromLeftovers;
}

public sealed record CraftPlan(Recipe Recipe, int Crafts, CraftRoute Route, IReadOnlyList<PlannedPart> Parts)
{
    /// <summary>Every part at every depth, a step's own parts after the step.</summary>
    public IEnumerable<PlannedPart> AllParts => Flatten(Parts);

    public IEnumerable<Purchase> Purchases => AllParts.Select(part => part.Bought).OfType<Purchase>();

    /// <summary>False when something has to be bought and has no price.</summary>
    public bool IsComplete => Purchases.All(purchase => purchase.Cost is not null);

    public long GilToSpend => Purchases.Sum(purchase => purchase.Cost ?? 0);

    private static IEnumerable<PlannedPart> Flatten(IReadOnlyList<PlannedPart> parts)
    {
        foreach (var part in parts)
        {
            yield return part;
            if (part.Crafted is null)
                continue;
            foreach (var inner in Flatten(part.Crafted.Parts))
                yield return inner;
        }
    }
}
