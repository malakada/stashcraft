using Stashcraft.Core.Catalog;

namespace Stashcraft.Core.Pricing;

public enum PurchaseSource
{
    Market,
    Vendor,
}

/// <param name="Cost">All of them together, with the buyer's tax.</param>
public sealed record Quote(long Cost, PurchaseSource Source);

/// <summary>What it costs to buy items in the region the player picked.</summary>
public sealed class BuyingPrices
{
    private readonly IGameCatalog catalog;
    private readonly Func<uint, MarketSnapshot?> findMarket;
    private readonly DateTimeOffset now;
    private readonly PricingRules rules;
    private readonly Dictionary<uint, List<Listing>> listingsByItem = [];

    public BuyingPrices(
        IGameCatalog catalog,
        Func<uint, MarketSnapshot?> findMarket,
        DateTimeOffset now,
        PricingRules rules)
    {
        this.catalog = catalog;
        this.findMarket = findMarket;
        this.now = now;
        this.rules = rules;
    }

    /// <returns>Null when neither the market nor a vendor can cover the whole quantity.</returns>
    public Quote? Find(uint itemId, int quantity)
    {
        var item = catalog.FindItem(itemId);
        var market = item is { IsMarketable: true } ? MarketCost(itemId, quantity) : null;
        var vendor = item?.VendorPrice * quantity;

        if (market is { } marketCost && (vendor is null || marketCost < vendor))
            return new Quote(marketCost, PurchaseSource.Market);
        return vendor is { } vendorCost ? new Quote(vendorCost, PurchaseSource.Vendor) : null;
    }

    private long? MarketCost(uint itemId, int quantity)
    {
        long cost = 0;
        foreach (var listing in Listings(itemId))
        {
            var taken = Math.Min(quantity, listing.Quantity);
            cost += listing.UnitPrice * taken;
            quantity -= taken;
            if (quantity == 0)
                return cost + (long)(cost * rules.BuyerTaxRate);
        }

        return null;
    }

    private List<Listing> Listings(uint itemId)
    {
        if (listingsByItem.TryGetValue(itemId, out var listings))
            return listings;

        var market = findMarket(itemId) ?? MarketSnapshot.Empty;
        listings = [.. market.Listings
            .Where(listing => market.WorldUpdatedAt.TryGetValue(listing.WorldId, out var updatedAt)
                && now - updatedAt <= rules.MaximumWorldAge)
            .OrderBy(listing => listing.UnitPrice)];
        listingsByItem[itemId] = listings;
        return listings;
    }
}
