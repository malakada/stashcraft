using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Stashcraft.Core.Storage;

namespace Stashcraft.Game;

/// <summary>
/// Reads storage straight from the game. Call it on the framework thread only. It copies plain values out,
/// so no pointer outlives a call.
/// </summary>
internal sealed unsafe class GameStockSource(IGameGui gameGui) : IStockSource
{
    private static readonly string[] RetainerWindows = ["InventoryRetainer", "InventoryRetainerLarge"];

    public string Key => "stashcraft";

    public string DisplayName => "Stashcraft";

    public bool IsAvailable => true;

    public bool HasSlotPositions => true;

    public bool Supports(StorageKind kind) => kind != StorageKind.FreeCompanyChest;

    public IReadOnlyList<StockReading> Read()
    {
        var order = ItemOrderModule.Instance();
        if (order == null)
            return [];

        var readings = new List<StockReading>
        {
            Read(new StorageId(StorageKind.Bags), order->InventorySorter, InventoryType.Inventory1, 4, StorageLayout.PlayerBags),
            Read(new StorageId(StorageKind.Saddlebag), order->SaddleBagSorter, InventoryType.SaddleBag1, 2, StorageLayout.Saddlebag),
            Read(
                new StorageId(StorageKind.PremiumSaddlebag),
                order->PremiumSaddleBagSorter,
                InventoryType.PremiumSaddleBag1,
                2,
                StorageLayout.Saddlebag),
        };

        // A retainer's pages stay in memory after the window closes, when they may belong to nobody.
        if (order->ActiveRetainerId != 0 && RetainerWindows.Any(IsVisible))
        {
            readings.Add(Read(
                new StorageId(StorageKind.Retainer, RetainerRef(order->ActiveRetainerId)),
                order->GetActiveRetainerSorter(),
                InventoryType.RetainerPage1,
                7,
                StorageLayout.Retainer));
        }

        return readings;
    }

    internal static string RetainerRef(ulong retainerId) =>
        retainerId.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static StockReading Read(
        StorageId id,
        ItemOrderModuleSorter* sorter,
        InventoryType firstPage,
        int pageCount,
        StorageLayout layout)
    {
        var inventory = InventoryManager.Instance();
        if (sorter == null || inventory == null)
            return Nothing(StockState.NotOpen);

        for (var page = 0; page < pageCount; page++)
        {
            var container = inventory->GetInventoryContainer(firstPage + (uint)page);
            if (container == null || !container->IsLoaded)
                return Nothing(StockState.NotOpen);
        }

        // The player just pressed sort, and the order is half finished.
        if (sorter->SortFunctionIndex != -1)
            return Nothing(StockState.Busy);

        var displayOrder = new List<StoredSlot>(layout.SlotCount);
        foreach (var entry in sorter->Items)
        {
            if (entry.Value != null)
                displayOrder.Add(new StoredSlot(entry.Value->Page, entry.Value->Slot));
        }

        if (!SlotMap.TryCreate(displayOrder, layout, out var map))
            return Nothing(StockState.Unreadable);

        var stacks = new List<ItemStack>();
        for (var page = 0; page < pageCount; page++)
        {
            var container = inventory->GetInventoryContainer(firstPage + (uint)page);
            for (var slot = 0; slot < container->Size; slot++)
            {
                var item = container->GetInventorySlot(slot);
                if (item == null || item->ItemId == 0 || item->Quantity <= 0)
                    continue;

                // An item with no visible slot means the map is wrong, and a wrong location is worse than none.
                if (!map.TryLocate(new StoredSlot(page, slot), out var visible))
                    return Nothing(StockState.Unreadable);

                stacks.Add(new ItemStack(
                    item->ItemId,
                    item->Flags.HasFlag(InventoryItem.ItemFlags.HighQuality),
                    item->Quantity,
                    visible));
            }
        }

        stacks.Sort((first, second) => (first.Location.Bag, first.Location.Slot).CompareTo((second.Location.Bag, second.Location.Slot)));
        return new StockReading(id, StockState.Read, stacks);

        StockReading Nothing(StockState state) => new(id, state, []);
    }

    private bool IsVisible(string window)
    {
        var addon = gameGui.GetAddonByName(window);
        return !addon.IsNull && addon.IsVisible;
    }
}
