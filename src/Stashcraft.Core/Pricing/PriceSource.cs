namespace Stashcraft.Core.Pricing;

/// <param name="HighQualityBuyersOnly">True for an item that's sold as high quality.</param>
public sealed record PriceRequest(uint ItemId, bool HighQualityBuyersOnly);

/// <param name="Market">Null when this item couldn't be read. Others in the same request may have been.</param>
public sealed record PriceResult(uint ItemId, MarketSnapshot? Market);

/// <summary>Where market prices come from.</summary>
public interface IPriceSource : IAdapter
{
    /// <summary>How many items one request can ask for.</summary>
    int ItemsPerRequest { get; }

    /// <summary>Reads one batch. A batch that fails comes back with no markets. It only throws when cancelled.</summary>
    Task<IReadOnlyList<PriceResult>> ReadAsync(
        MarketScope scope,
        IReadOnlyList<PriceRequest> items,
        CancellationToken cancellation);

    /// <summary>Each city's sales tax on a world, by the city's number in the game. Empty when it can't be read.</summary>
    Task<IReadOnlyDictionary<int, decimal>> ReadSalesTaxAsync(uint worldId, CancellationToken cancellation);
}

/// <summary>Keeps the last price of each item.</summary>
public interface IPriceRepository
{
    IReadOnlyList<PriceCheck> Load(MarketScope scope);

    /// <summary>Saves checks that worked and ones that didn't. A failed one keeps the last good price.</summary>
    void Save(IReadOnlyList<PriceCheck> checks);
}
