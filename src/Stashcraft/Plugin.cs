using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Microsoft.Extensions.DependencyInjection;
using Stashcraft.Diagnostics;
using Stashcraft.Game;
using Stashcraft.Infrastructure.Sqlite;
using Stashcraft.UI;
using Stashcraft.UI.Components;
using Stashcraft.UI.Fonts;
using Stashcraft.UI.Windows;

namespace Stashcraft;

/// <summary>Builds the services, and takes them down again in reverse order.</summary>
public sealed class Plugin : IDalamudPlugin
{
    private readonly ServiceProvider services;

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commands,
        IDataManager data,
        IFramework framework,
        IGameGui gameGui,
        IPluginLog log,
        ITextureProvider textures)
    {
        services = new ServiceCollection()
            .AddSingleton(_ => new SqliteDatabase(Path.Combine(pluginInterface.GetPluginConfigDirectory(), "sqlite-check.db")))
            .AddSingleton<SqliteCheck>()
            .AddSingleton(provider => new DatabaseCheck(provider.GetRequiredService<SqliteCheck>(), log))
            .AddSingleton(_ => new GameStorageReader(gameGui))
            .AddSingleton(_ => new ItemLookup(data))
            .AddSingleton(_ => new FontBook(
                pluginInterface.UiBuilder,
                Path.Combine(pluginInterface.AssemblyLocation.DirectoryName!, "Assets", "Fonts")))
            .AddSingleton(_ => new BagGrid(textures))
            .AddSingleton(provider => new FoundationCheckModel(
                framework,
                log,
                provider.GetRequiredService<GameStorageReader>(),
                provider.GetRequiredService<ItemLookup>(),
                provider.GetRequiredService<DatabaseCheck>()))
            .AddSingleton(provider => new FoundationCheckWindow(
                provider.GetRequiredService<FoundationCheckModel>(),
                provider.GetRequiredService<FontBook>(),
                provider.GetRequiredService<BagGrid>(),
                log))
            .AddSingleton(provider => new WindowHost(
                pluginInterface.UiBuilder,
                commands,
                provider.GetRequiredService<FoundationCheckWindow>()))
            .BuildServiceProvider();

        try
        {
            services.GetRequiredService<WindowHost>();
        }
        catch
        {
            services.Dispose();
            throw;
        }
    }

    public void Dispose() => services.Dispose();
}
