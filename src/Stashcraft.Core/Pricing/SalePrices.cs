namespace Stashcraft.Core.Pricing;

/// <param name="UnitPrice">What one should sell for, before tax.</param>
/// <param name="SaleCount">Sales in the whole window, at the quality that's being sold.</param>
public sealed record SaleEstimate(long UnitPrice, int SaleCount, int BuyerCount);

public static class SalePrices
{
    /// <summary>
    /// The lowest of the long median, the recent median when enough sold, and the cheapest listing.
    /// Null when nothing sold in the window: an asking price nobody has paid isn't a sale price.
    /// </summary>
    public static SaleEstimate? Estimate(
        MarketSnapshot homeWorld,
        bool canBeHighQuality,
        DateTimeOffset now,
        PricingRules rules)
    {
        ArgumentNullException.ThrowIfNull(homeWorld);
        ArgumentNullException.ThrowIfNull(rules);

        var firstDay = FirstDay(now, rules.SaleWindowDays);
        var sales = homeWorld.Sales
            .Where(sale => sale.SoldOn >= firstDay && sale.IsHighQuality == canBeHighQuality)
            .OrderBy(sale => sale.UnitPrice)
            .ToList();
        if (sales.Count == 0)
            return null;

        var price = Median(sales);

        var firstRecentDay = FirstDay(now, rules.RecentWindowDays);
        var recent = sales.Where(sale => sale.SoldOn >= firstRecentDay).ToList();
        if (recent.Sum(sale => sale.SaleCount) >= rules.RecentMinimumSales)
            price = Math.Min(price, Median(recent));

        foreach (var listing in homeWorld.Listings)
        {
            if (listing.IsHighQuality == canBeHighQuality)
                price = Math.Min(price, listing.UnitPrice);
        }

        return new SaleEstimate(price, sales.Sum(sale => sale.SaleCount), homeWorld.BuyerCount);
    }

    /// <summary>The oldest day in a window that ends today.</summary>
    internal static DateOnly FirstDay(DateTimeOffset now, int days) =>
        DateOnly.FromDateTime(now.UtcDateTime).AddDays(1 - days);

    /// <summary>The middle sale. With an even number, halfway between the middle two, rounded down.</summary>
    private static long Median(List<DailySales> byPrice)
    {
        var count = byPrice.Sum(sale => sale.SaleCount);
        return (PriceAt(byPrice, (count - 1) / 2) + PriceAt(byPrice, count / 2)) / 2;
    }

    private static long PriceAt(List<DailySales> byPrice, int position)
    {
        foreach (var sale in byPrice)
        {
            position -= sale.SaleCount;
            if (position < 0)
                return sale.UnitPrice;
        }

        throw new ArgumentOutOfRangeException(nameof(position));
    }
}
