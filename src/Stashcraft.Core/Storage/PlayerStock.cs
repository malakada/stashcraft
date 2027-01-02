namespace Stashcraft.Core.Storage;

/// <summary>Where to take some of an item from: one bag in one storage.</summary>
/// <param name="Slots">The slots it's in, in the order to empty them.</param>
/// <param name="TotalThere">How many are in that bag altogether.</param>
public sealed record StockPick(
    uint ItemId,
    StorageId Storage,
    string StorageName,
    int Bag,
    IReadOnlyList<int> Slots,
    int Take,
    int TotalThere)
{
    public bool IsWithPlayer => Storage.Kind == StorageKind.Bags;
}

/// <summary>Everything the player has, across all their storage.</summary>
public sealed class PlayerStock
{
    public static readonly PlayerStock Empty = new([]);

    private readonly Dictionary<uint, List<Pile>> pilesByItem;

    public PlayerStock(IReadOnlyList<StashStorage> storages)
    {
        ArgumentNullException.ThrowIfNull(storages);

        Storages = storages;
        pilesByItem = storages
            .SelectMany(storage => storage.Stacks.Select(stack => (storage, stack)))
            .GroupBy(entry => entry.stack.ItemId)
            .ToDictionary(item => item.Key, item => item
                .GroupBy(entry => (entry.storage, entry.stack.Location.Bag))
                .Select(bag => new Pile(
                    bag.Key.storage,
                    bag.Key.Bag,
                    [.. bag.Select(entry => entry.stack).OrderBy(stack => stack.Location.Slot)]))
                .ToList());
        Counts = pilesByItem.ToDictionary(item => item.Key, item => item.Value.Sum(pile => pile.Total));
    }

    public IReadOnlyList<StashStorage> Storages { get; }

    /// <summary>How many of each item there are, both qualities together.</summary>
    public IReadOnlyDictionary<uint, int> Counts { get; }

    public PickList StartPicking() => new(this);

    /// <summary>Picks for one plan. Each pick leaves less for the next, so two parts never point at the same items.</summary>
    public sealed class PickList
    {
        private readonly PlayerStock stock;
        private readonly Dictionary<Pile, int> taken = [];

        internal PickList(PlayerStock stock) => this.stock = stock;

        /// <summary>Takes what's already with the player first, then from as few storages as it can.</summary>
        public IReadOnlyList<StockPick> Pick(uint itemId, int quantity)
        {
            if (!stock.pilesByItem.TryGetValue(itemId, out var piles))
                return [];

            var picks = new List<StockPick>();
            var byStorage = piles
                .GroupBy(pile => pile.Storage)
                .OrderBy(storage => storage.Key.Id.Kind switch
                {
                    StorageKind.Bags => 0,
                    StorageKind.Saddlebag or StorageKind.PremiumSaddlebag => 1,
                    _ => 2,
                })
                .ThenByDescending(storage => storage.Sum(Remaining))
                .ThenBy(storage => storage.Key.Name, StringComparer.CurrentCulture);
            foreach (var pile in byStorage.SelectMany(storage => storage.OrderByDescending(Remaining).ThenBy(pile => pile.Bag)))
            {
                var take = Math.Min(quantity, Remaining(pile));
                if (take == 0)
                    continue;

                picks.Add(new StockPick(
                    itemId,
                    pile.Storage.Id,
                    pile.Storage.Name,
                    pile.Bag,
                    SlotsFor(pile, take),
                    take,
                    pile.Total));
                taken[pile] = taken.GetValueOrDefault(pile) + take;
                quantity -= take;
                if (quantity == 0)
                    break;
            }

            return picks;
        }

        private int Remaining(Pile pile) => pile.Total - taken.GetValueOrDefault(pile);

        private List<int> SlotsFor(Pile pile, int take)
        {
            var skip = taken.GetValueOrDefault(pile);
            var slots = new List<int>();
            foreach (var stack in pile.Stacks)
            {
                var available = Math.Max(0, stack.Quantity - skip);
                skip = Math.Max(0, skip - stack.Quantity);
                if (available == 0)
                    continue;

                slots.Add(stack.Location.Slot);
                take -= available;
                if (take <= 0)
                    break;
            }

            return slots;
        }
    }

    internal sealed class Pile(StashStorage storage, int bag, IReadOnlyList<ItemStack> stacks)
    {
        public StashStorage Storage { get; } = storage;

        public int Bag { get; } = bag;

        public IReadOnlyList<ItemStack> Stacks { get; } = stacks;

        public int Total { get; } = stacks.Sum(stack => stack.Quantity);
    }
}
