using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Stashcraft.Core.Storage;

namespace Stashcraft.Game;

internal enum StorageReadState
{
    /// <summary>The game hasn't loaded it, so there's nothing to read yet.</summary>
    NotOpen,

    /// <summary>The player just pressed sort. The order is half finished, so wait.</summary>
    Sorting,

    /// <summary>The order isn't the number of bags and slots we expect.</summary>
    UnexpectedLayout,
    Read,
}

internal sealed record StorageReading(StorageReadState State, int Positions, IReadOnlyList<ItemStack> Stacks)
{
    public static readonly StorageReading NotOpen = new(StorageReadState.NotOpen, 0, []);
}

/// <summary>Copies stacks out of game memory. Call it on the framework thread only. No pointer outlives a call.</summary>
internal sealed unsafe class GameStorageReader(IGameGui gameGui)
{
    private static readonly string[] RetainerWindows = ["InventoryRetainer", "InventoryRetainerLarge"];

    public StorageReading ReadPlayerBags()
    {
        var order = ItemOrderModule.Instance();
        return order == null
            ? StorageReading.NotOpen
            : Read(order->InventorySorter, InventoryType.Inventory1, 4, StorageLayout.PlayerBags);
    }

    public StorageReading ReadSaddlebag()
    {
        var order = ItemOrderModule.Instance();
        return order == null
            ? StorageReading.NotOpen
            : Read(order->SaddleBagSorter, InventoryType.SaddleBag1, 2, StorageLayout.Saddlebag);
    }

    public StorageReading ReadOpenRetainer()
    {
        // The pages stay in memory after the window closes, when they may belong to nobody.
        var order = ItemOrderModule.Instance();
        return order == null || order->ActiveRetainerId == 0 || !RetainerWindows.Any(IsVisible)
            ? StorageReading.NotOpen
            : Read(order->GetActiveRetainerSorter(), InventoryType.RetainerPage1, 7, StorageLayout.Retainer);
    }

    private static StorageReading Read(
        ItemOrderModuleSorter* sorter,
        InventoryType firstPage,
        int pageCount,
        StorageLayout layout)
    {
        var inventory = InventoryManager.Instance();
        if (sorter == null || inventory == null)
            return StorageReading.NotOpen;

        for (var page = 0; page < pageCount; page++)
        {
            var container = inventory->GetInventoryContainer(firstPage + (uint)page);
            if (container == null || !container->IsLoaded)
                return StorageReading.NotOpen;
        }

        if (sorter->SortFunctionIndex != -1)
            return new StorageReading(StorageReadState.Sorting, 0, []);

        var displayOrder = new List<StoredSlot>(layout.SlotCount);
        foreach (var entry in sorter->Items)
        {
            if (entry.Value != null)
                displayOrder.Add(new StoredSlot(entry.Value->Page, entry.Value->Slot));
        }

        if (!SlotMap.TryCreate(displayOrder, layout, out var map))
            return new StorageReading(StorageReadState.UnexpectedLayout, displayOrder.Count, []);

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
                    return new StorageReading(StorageReadState.UnexpectedLayout, displayOrder.Count, []);

                stacks.Add(new ItemStack(
                    item->ItemId,
                    item->Flags.HasFlag(InventoryItem.ItemFlags.HighQuality),
                    item->Quantity,
                    visible));
            }
        }

        return new StorageReading(StorageReadState.Read, displayOrder.Count, stacks);
    }

    private bool IsVisible(string window)
    {
        var addon = gameGui.GetAddonByName(window);
        return !addon.IsNull && addon.IsVisible;
    }
}
