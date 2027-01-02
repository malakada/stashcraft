namespace Stashcraft.Core.Pricing;

public enum MarketScopeKind
{
    World,
    DataCenter,
    Region,
}

/// <param name="GameRef">The name the price source knows the world, data center or region by.</param>
public sealed record MarketScope(MarketScopeKind Kind, string GameRef);

public sealed record Listing(uint WorldId, bool IsHighQuality, long UnitPrice, int Quantity);

/// <summary>Sales of one quality at one price on one day.</summary>
public sealed record DailySales(DateOnly SoldOn, bool IsHighQuality, long UnitPrice, int SaleCount, int Quantity);

/// <summary>What the market looked like for one item in one scope, the last time it could be read.</summary>
/// <param name="WorldUpdatedAt">When each world's listings were last seen in the game.</param>
public sealed record MarketSnapshot(
    int BuyerCount,
    IReadOnlyList<Listing> Listings,
    IReadOnlyList<DailySales> Sales,
    IReadOnlyDictionary<uint, DateTimeOffset> WorldUpdatedAt)
{
    public static readonly MarketSnapshot Empty = new(0, [], [], new Dictionary<uint, DateTimeOffset>());
}

/// <param name="LastSuccessAt">Null when no price has ever been read.</param>
public sealed record PriceCheck(
    uint ItemId,
    MarketScope Scope,
    DateTimeOffset? LastSuccessAt,
    DateTimeOffset LastAttemptAt,
    bool LastAttemptOk,
    MarketSnapshot Market);
