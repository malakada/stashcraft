namespace Stashcraft.Core.Pricing;

/// <summary>Every number the calculations use.</summary>
public sealed record PricingRules
{
    public static readonly PricingRules Default = new();

    public int SaleWindowDays { get; init; } = 30;

    public int RecentWindowDays { get; init; } = 14;

    public int RecentMinimumSales { get; init; } = 3;

    public decimal BuyerTaxRate { get; init; } = 0.05m;

    /// <summary>Used when the city's own rate isn't known.</summary>
    public decimal SellerTaxRate { get; init; } = 0.05m;

    public TimeSpan MaximumWorldAge { get; init; } = TimeSpan.FromDays(5);

    public int RecommendedMinimumSales { get; init; } = 4;

    public int RecommendedMinimumBuyers { get; init; } = 4;

    public decimal RecommendedMinimumOwnedShare { get; init; } = 0.30m;
}
