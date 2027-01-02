using System.Numerics;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Stashcraft.Core.Storage;

namespace Stashcraft.Game;

/// <summary>A slot's item icon in one of the game's windows. Measured from the window's corner, so it holds wherever the window goes.</summary>
internal readonly record struct SlotPlace(string Window, int Index, Vector2 Corner, Vector2 Size);

/// <summary>Finds slots in the game's own windows.</summary>
internal sealed unsafe class GameSlotFinder(IGameGui gameGui)
{
    /// <summary>Every window that can hold a slot this finds.</summary>
    public static readonly string[] Windows =
        ["InventoryBuddy", "RetainerGrid", "RetainerGrid0", "RetainerGrid1", "RetainerGrid2", "RetainerGrid3", "RetainerGrid4"];

    private const int BagsPerLargeTab = 2;

    /// <summary>The slots of a pick that are showing right now. Call it on the game's thread.</summary>
    public List<SlotPlace> Find(StockPick pick)
    {
        var found = new List<SlotPlace>();
        switch (pick.Storage.Kind)
        {
            case StorageKind.Saddlebag:
                FindInSaddlebag(pick, 0, found);
                break;
            case StorageKind.PremiumSaddlebag:
                FindInSaddlebag(pick, 1, found);
                break;
            case StorageKind.Retainer:
                FindInRetainer(pick, found);
                break;
        }

        return found;
    }

    public AtkUnitBase* Visible(string name)
    {
        var window = gameGui.GetAddonByName(name);
        return window.IsNull || !window.IsReady || !window.IsVisible ? null : (AtkUnitBase*)window.Address;
    }

    private static void Add(AtkUnitBase* window, string name, int index, AtkComponentDragDrop* slot, List<SlotPlace> found)
    {
        if (slot == null || slot->AtkComponentIcon == null || slot->AtkComponentIcon->IconImage == null)
            return;

        // Every parent can move, resize or hide what's inside it.
        var icon = (AtkResNode*)slot->AtkComponentIcon->IconImage;
        var (corner, size) = (Vector2.Zero, new Vector2(icon->Width, icon->Height));
        for (var node = icon; node != window->RootNode; node = node->ParentNode)
        {
            if (node == null || !node->IsVisible())
                return;
            var scale = new Vector2(node->ScaleX, node->ScaleY);
            var origin = new Vector2(node->OriginX, node->OriginY);
            corner = new Vector2(node->X, node->Y) + origin + ((corner - origin) * scale);
            size *= scale;
        }

        found.Add(new SlotPlace(name, index, corner, size));
    }

    private void FindInSaddlebag(StockPick pick, int tab, List<SlotPlace> found)
    {
        const string Name = "InventoryBuddy";
        var window = (AddonInventoryBuddy*)Visible(Name);
        if (window == null || window->TabIndex != tab)
            return;

        var slots = window->Slots;
        foreach (var slot in pick.Slots)
        {
            var index = ((pick.Bag - 1) * StorageLayout.Saddlebag.SlotsPerBag) + slot - 1;
            if (index < slots.Length)
                Add(&window->AtkUnitBase, Name, index, slots[index].Value, found);
        }
    }

    private void FindInRetainer(StockPick pick, List<SlotPlace> found)
    {
        var order = ItemOrderModule.Instance();
        if (order == null || GameStockSource.RetainerRef(order->ActiveRetainerId) != pick.Storage.GameRef)
            return;

        // The small window shows one bag at a time in one grid. The large one has a grid for each bag, two to a tab, and
        // the grids on the other tabs still say they're visible.
        var small = (AddonInventoryRetainer*)Visible("InventoryRetainer");
        var large = (AddonInventoryRetainerLarge*)Visible("InventoryRetainerLarge");
        string name;
        if (small != null && small->TabIndex == pick.Bag - 1)
            name = "RetainerGrid";
        else if (small == null && large != null && large->TabIndex == (pick.Bag - 1) / BagsPerLargeTab)
            name = $"RetainerGrid{pick.Bag - 1}";
        else
            return;

        var grid = (AddonInventoryGrid*)Visible(name);
        if (grid == null)
            return;

        var slots = grid->Slots;
        foreach (var slot in pick.Slots)
        {
            if (slot <= slots.Length)
                Add(&grid->AtkUnitBase, name, slot - 1, slots[slot - 1].Value, found);
        }
    }
}
