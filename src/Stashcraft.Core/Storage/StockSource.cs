using Stashcraft.Core.Catalog;

namespace Stashcraft.Core.Storage;

/// <param name="Id">The retainer's ID in the game.</param>
/// <param name="City">The game's number for the city it sells from, which sets the sales tax. 0 when unknown.</param>
public sealed record RetainerInfo(string Id, string Name, int City = 0, bool CanOpen = true);

/// <param name="Retainers">Null until the game has loaded the list, which it does at a summoning bell.</param>
public sealed record PlayerInfo(
    ulong ContentId,
    uint HomeWorldId,
    IReadOnlyDictionary<CraftClass, int> ClassLevels,
    IReadOnlyList<RetainerInfo>? Retainers)
{
    public bool IsSameAs(PlayerInfo? other) =>
        other is not null
        && ContentId == other.ContentId
        && HomeWorldId == other.HomeWorldId
        && ClassLevels.Count == other.ClassLevels.Count
        && ClassLevels.All(level => other.ClassLevels.TryGetValue(level.Key, out var theirs) && theirs == level.Value)
        && (Retainers ?? []).SequenceEqual(other.Retainers ?? [])
        && (Retainers is null) == (other.Retainers is null);
}

/// <summary>Who is logged in.</summary>
public interface IPlayerSource
{
    /// <returns>Null when nobody is.</returns>
    PlayerInfo? Read();
}

public enum StockState
{
    /// <summary>The game isn't showing it, so the saved copy stands.</summary>
    NotOpen,

    /// <summary>It's loading or being sorted.</summary>
    Busy,

    /// <summary>Its slots aren't laid out the way we expect, so nothing was read.</summary>
    Unreadable,
    Read,
}

public sealed record StockReading(StorageId Id, StockState State, IReadOnlyList<ItemStack> Stacks);

/// <summary>Where stock is read from.</summary>
public interface IStockSource : IAdapter
{
    /// <summary>False when it knows what's in a storage but not which slot. The bag grids are left out then.</summary>
    bool HasSlotPositions { get; }

    bool Supports(StorageKind kind);

    /// <summary>Reads everything that can be read right now.</summary>
    IReadOnlyList<StockReading> Read();
}
