using System.Net;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Microsoft.Extensions.DependencyInjection;
using Stashcraft.Core;
using Stashcraft.Core.Pricing;
using Stashcraft.Core.Storage;
using Stashcraft.Game;
using Stashcraft.Infrastructure.Sqlite;
using Stashcraft.Infrastructure.Universalis;
using Stashcraft.Models;
using Stashcraft.Services;
using Stashcraft.UI;
using Stashcraft.UI.Fonts;
using Stashcraft.UI.Windows;

namespace Stashcraft;

/// <summary>Builds the services, and takes them down again in reverse order.</summary>
public sealed class Plugin : IDalamudPlugin
{
    private const string RepoUrl = "https://github.com/malakada/stashcraft";

    private readonly ServiceProvider services;

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commands,
        IDataManager data,
        IAddonLifecycle addonLifecycle,
        IFramework framework,
        IGameGui gameGui,
        INotificationManager notifications,
        IPlayerState player,
        IPluginLog log,
        ITextureProvider textures)
    {
        var assets = Path.Combine(pluginInterface.AssemblyLocation.DirectoryName!, "Assets");
        var userAgent = $"Stashcraft/{pluginInterface.Manifest.AssemblyVersion} (+{RepoUrl})";

        var collection = new ServiceCollection()
            .AddSingleton(pluginInterface)
            .AddSingleton(pluginInterface.UiBuilder)
            .AddSingleton(commands)
            .AddSingleton(data)
            .AddSingleton(addonLifecycle)
            .AddSingleton(framework)
            .AddSingleton(gameGui)
            .AddSingleton(player)
            .AddSingleton(log)
            .AddSingleton(textures)
            .AddSingleton<IClock, SystemClock>()
            .AddSingleton(PricingRules.Default)
            .AddSingleton<SettingsStore>();

        // Saved data
        collection
            .AddSingleton(_ => OpenDatabase(pluginInterface.GetPluginConfigDirectory()))
            .AddSingleton<IStashRepository, SqliteStashRepository>()
            .AddSingleton<IPriceRepository, SqlitePriceRepository>();

        // Adapters. A new one takes a class and a place in its registry here.
        collection
            .AddSingleton<IPlayerSource, GamePlayerSource>()
            .AddSingleton(_ => Registry<IStockSource>(notifications, new GameStockSource(gameGui)))
            .AddSingleton(provider => new UniversalisPriceSource(
                new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All },
                userAgent,
                provider.GetRequiredService<IClock>(),
                PricingRules.Default))
            .AddSingleton(provider => Registry<IPriceSource>(notifications, provider.GetRequiredService<UniversalisPriceSource>()))
            .AddSingleton<Func<IPriceSource>>(provider => () =>
                provider.GetRequiredService<AdapterRegistry<IPriceSource>>().Choose(provider.GetRequiredService<SettingsStore>().Current.PriceSource));

        // What the windows show
        collection
            .AddSingleton<StashTracker>()
            .AddSingleton<PriceBook>()
            .AddSingleton<CraftBoard>()
            .AddSingleton<StorageGuideModel>()
            .AddSingleton<BoardWorker>()
            .AddSingleton<CatalogLoader>()
            .AddSingleton<StashWatcher>();

        // Windows
        collection
            .AddSingleton<IFontSet>(_ => new FontBook(pluginInterface.UiBuilder, Path.Combine(assets, "Fonts")))
            .AddSingleton<IIconSet>(_ => new GameIcons(textures, assets))
            .AddSingleton<Ui>()
            .AddSingleton<GameSlotFinder>()
            .AddSingleton<SlotHighlight>()
            .AddSingleton<ClassWindow>()
            .AddSingleton<FiltersWindow>()
            .AddSingleton<MaterialsWindow>()
            .AddSingleton<MainWindow>()
            .AddSingleton(provider => new WindowHost(
                pluginInterface.UiBuilder,
                commands,
                provider.GetRequiredService<MainWindow>(),
                provider.GetRequiredService<ClassWindow>(),
                provider.GetRequiredService<FiltersWindow>(),
                provider.GetRequiredService<MaterialsWindow>()));

        services = collection.BuildServiceProvider();
        try
        {
            services.GetRequiredService<WindowHost>();
            services.GetRequiredService<SlotHighlight>();
            services.GetRequiredService<CatalogLoader>().Start();
            services.GetRequiredService<StashWatcher>();
        }
        catch
        {
            services.Dispose();
            throw;
        }
    }

    public void Dispose() => services.Dispose();

    private static SqliteDatabase OpenDatabase(string folder)
    {
        Directory.CreateDirectory(folder);
        var database = new SqliteDatabase(Path.Combine(folder, "stashcraft.db"));
        Schema.Update(database);
        return database;
    }

    private static AdapterRegistry<T> Registry<T>(INotificationManager notifications, T builtIn)
        where T : class, IAdapter
    {
        var registry = new AdapterRegistry<T>(builtIn);
        registry.FellBack += missing => notifications.AddNotification(new Notification
        {
            Title = "Stashcraft",
            Content = $"{missing} isn’t available, so Stashcraft is using its own.",
            Type = NotificationType.Warning,
        });
        return registry;
    }
}
