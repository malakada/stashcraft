using Stashcraft.Core.Catalog;
using Stashcraft.Core.Pricing;

namespace Stashcraft.Core.Crafting;

/// <param name="SellerTax">Taken from the sale, for everything the craft makes.</param>
public sealed record RouteResult(CraftPlan Plan, long SaleTotal, long SellerTax)
{
    public long GilToSpend => Plan.GilToSpend;

    public long Profit => SaleTotal - SellerTax - GilToSpend;
}

/// <summary>One row of the list, worked out for the cheapest route.</summary>
/// <param name="CanMake">How many crafts the player's own parts cover without buying anything.</param>
public sealed record CraftAppraisal(
    Recipe Recipe,
    CatalogItem Item,
    SaleEstimate Sale,
    RouteResult Cheapest,
    decimal OwnedShare,
    int CanMake,
    bool IsRecommended)
{
    /// <summary>The items whose prices this row's numbers come from.</summary>
    public IEnumerable<uint> PricedItems => Cheapest.Plan.Purchases.Select(purchase => purchase.ItemId).Prepend(Item.Id);
}

/// <summary>Decides which crafts are listed, and what each one is worth.</summary>
public sealed class CraftAppraiser(
    IGameCatalog catalog,
    BuyingPrices buyingPrices,
    Func<uint, MarketSnapshot?> findHomeMarket,
    IReadOnlyDictionary<uint, int> owned,
    DateTimeOffset now,
    PricingRules rules,
    decimal? sellerTaxRate = null)
{
    private const int MostCraftsCounted = 999;

    private readonly RoutePlanner planner = new(catalog, buyingPrices);

    /// <returns>Null when a price is missing, which keeps the craft out of every list.</returns>
    public CraftAppraisal? Appraise(Recipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);

        if (catalog.FindItem(recipe.ItemId) is not { IsMarketable: true } item || EstimateSale(item) is not { } sale)
            return null;

        var cheapest = Value(planner.Plan(recipe, CraftRoute.Cheapest, owned), sale);
        if (!cheapest.Plan.IsComplete)
            return null;

        var ownedShare = OwnedShare(cheapest.Plan);
        var isRecommended = cheapest.Profit > 0
            && sale.SaleCount >= rules.RecommendedMinimumSales
            && sale.BuyerCount >= rules.RecommendedMinimumBuyers
            && ownedShare >= rules.RecommendedMinimumOwnedShare;
        return new CraftAppraisal(recipe, item, sale, cheapest, ownedShare, CountCraftable(cheapest.Plan), isRecommended);
    }

    /// <summary>One route for an open craft. Check that the plan is complete before showing its numbers.</summary>
    public RouteResult? AppraiseRoute(Recipe recipe, CraftRoute route)
    {
        ArgumentNullException.ThrowIfNull(recipe);

        return catalog.FindItem(recipe.ItemId) is { } item && EstimateSale(item) is { } sale
            ? Value(planner.Plan(recipe, route, owned), sale)
            : null;
    }

    private SaleEstimate? EstimateSale(CatalogItem item) =>
        findHomeMarket(item.Id) is { } market ? SalePrices.Estimate(market, item.CanBeHighQuality, now, rules) : null;

    private RouteResult Value(CraftPlan plan, SaleEstimate sale)
    {
        var total = sale.UnitPrice * plan.Recipe.Yield * plan.Crafts;
        return new RouteResult(plan, total, (long)(total * (sellerTaxRate ?? rules.SellerTaxRate)));
    }

    /// <summary>How much of the materials' value the player already has. Owned parts with no price count as nothing.</summary>
    private decimal OwnedShare(CraftPlan plan)
    {
        if (plan.GilToSpend == 0)
            return 1;

        var ownedValue = plan.AllParts
            .Where(part => part.Owned > 0)
            .GroupBy(part => part.ItemId)
            .Sum(same => buyingPrices.Find(same.Key, same.Sum(part => part.Owned))?.Cost ?? 0);
        return ownedValue / (decimal)(ownedValue + plan.GilToSpend);
    }

    private int CountCraftable(CraftPlan one)
    {
        if (one.Purchases.Any())
            return 0;

        var possible = 1;
        var impossible = MostCraftsCounted + 1;
        for (var step = 1; possible + step < impossible; step *= 2)
        {
            if (!IsFree(one.Recipe, possible + step))
            {
                impossible = possible + step;
                break;
            }

            possible += step;
        }

        while (impossible - possible > 1)
        {
            var middle = (possible + impossible) / 2;
            if (IsFree(one.Recipe, middle))
                possible = middle;
            else
                impossible = middle;
        }

        return possible;
    }

    private bool IsFree(Recipe recipe, int crafts) =>
        !planner.Plan(recipe, CraftRoute.Cheapest, owned, crafts).Purchases.Any();
}
