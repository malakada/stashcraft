namespace Stashcraft.Core.Pricing;

/// <summary>A listing as a price source reports it.</summary>
public sealed record RawListing(uint WorldId, bool IsHighQuality, long UnitPrice, int Quantity, bool OnMannequin);

/// <summary>A sale as a price source reports it. The buyer's name is only used to count buyers, and is never kept.</summary>
public sealed record RawSale(
    DateTimeOffset SoldAt,
    bool IsHighQuality,
    long UnitPrice,
    int Quantity,
    string? BuyerName,
    bool OnMannequin);

public static class MarketReading
{
    /// <summary>Drops mannequins, groups sales by day, and turns buyer names into a count.</summary>
    /// <param name="highQualityBuyersOnly">True for items sold as high quality, so the count covers the same sales the price does.</param>
    public static MarketSnapshot Summarize(
        IEnumerable<RawListing> listings,
        IEnumerable<RawSale> sales,
        IReadOnlyDictionary<uint, DateTimeOffset> worldUpdatedAt,
        bool highQualityBuyersOnly,
        DateTimeOffset now,
        PricingRules rules)
    {
        ArgumentNullException.ThrowIfNull(listings);
        ArgumentNullException.ThrowIfNull(sales);
        ArgumentNullException.ThrowIfNull(rules);

        var firstDay = SalePrices.FirstDay(now, rules.SaleWindowDays);
        var counted = sales.Where(sale => !sale.OnMannequin && Day(sale) >= firstDay).ToList();
        var buyers = counted
            .Where(sale => sale.IsHighQuality || !highQualityBuyersOnly)
            .Select(sale => sale.BuyerName)
            .Where(name => !string.IsNullOrEmpty(name))
            .Distinct(StringComparer.Ordinal)
            .Count();

        return new MarketSnapshot(
            buyers,
            [.. listings
                .Where(listing => !listing.OnMannequin && listing.Quantity > 0 && listing.UnitPrice > 0)
                .Select(listing => new Listing(listing.WorldId, listing.IsHighQuality, listing.UnitPrice, listing.Quantity))],
            [.. counted
                .GroupBy(sale => (Day: Day(sale), sale.IsHighQuality, sale.UnitPrice))
                .Select(group => new DailySales(
                    group.Key.Day,
                    group.Key.IsHighQuality,
                    group.Key.UnitPrice,
                    group.Count(),
                    group.Sum(sale => sale.Quantity)))],
            worldUpdatedAt);
    }

    private static DateOnly Day(RawSale sale) => DateOnly.FromDateTime(sale.SoldAt.UtcDateTime);
}
