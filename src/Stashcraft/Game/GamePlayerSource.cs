using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using Stashcraft.Core.Catalog;
using Stashcraft.Core.Storage;

namespace Stashcraft.Game;

/// <summary>Reads who is logged in, their crafting levels and their retainers. Framework thread only.</summary>
internal sealed unsafe class GamePlayerSource(IPlayerState player, IDataManager data) : IPlayerSource
{
    // The game numbers its crafting classes in the same order, starting with Carpenter at 8.
    private const uint FirstCraftClass = 8;

    private readonly ExcelSheet<ClassJob> classes = data.GetExcelSheet<ClassJob>();

    public PlayerInfo? Read()
    {
        if (!player.IsLoaded || player.ContentId == 0)
            return null;

        var levels = Enum.GetValues<CraftClass>().ToDictionary(
            craftClass => craftClass,
            craftClass => (int)player.GetClassJobLevel(classes.GetRow(FirstCraftClass + (uint)craftClass)));
        return new PlayerInfo(player.ContentId, player.HomeWorld.RowId, levels, Retainers());
    }

    private static List<RetainerInfo>? Retainers()
    {
        var manager = RetainerManager.Instance();
        if (manager == null || !manager->IsReady)
            return null;

        var retainers = new List<RetainerInfo>();
        foreach (ref var retainer in manager->Retainers)
        {
            if (retainer.RetainerId != 0)
            {
                retainers.Add(new RetainerInfo(
                    GameStockSource.RetainerRef(retainer.RetainerId), retainer.NameString, (int)retainer.Town, retainer.Available));
            }
        }

        return retainers;
    }
}
