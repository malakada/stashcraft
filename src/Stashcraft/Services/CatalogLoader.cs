using Dalamud.Game;
using Dalamud.Plugin.Services;
using Stashcraft.Game;
using Stashcraft.Models;

namespace Stashcraft.Services;

/// <summary>Reads the game's recipes in the background, once, as the plugin starts.</summary>
internal sealed class CatalogLoader(IDataManager data, CraftBoard board, IPluginLog log) : IDisposable
{
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(5);

    private Task loading = Task.CompletedTask;

    public void Start() => loading = Task.Run(() =>
    {
        try
        {
            board.UseCatalog(new LuminaGameCatalog(data.Excel, data.GameData.Options.DefaultExcelLanguage), data.Language == ClientLanguage.English);
        }
        catch (Exception error)
        {
            log.Error(error, "The game's recipes couldn't be read");
        }
    });

    public void Dispose() => loading.Wait(StopWait);
}
