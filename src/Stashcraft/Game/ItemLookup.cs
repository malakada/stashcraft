using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace Stashcraft.Game;

/// <summary>Item names and icons from the game's own files.</summary>
internal sealed class ItemLookup(IDataManager data)
{
    private readonly ExcelSheet<Item> items = data.GetExcelSheet<Item>();

    public (string Name, uint IconId) Find(uint itemId) =>
        items.GetRowOrDefault(itemId) is { } item ? (item.Name.ExtractText(), item.Icon) : ($"Item {itemId}", 0u);
}
