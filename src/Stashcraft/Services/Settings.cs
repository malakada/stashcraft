using Dalamud.Configuration;
using Dalamud.Plugin;

namespace Stashcraft.Services;

/// <summary>What the player has chosen. Saved by Dalamud, apart from the database.</summary>
[Serializable]
public sealed class Settings : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    /// <summary>True once the player has been through the storage guide.</summary>
    public bool IsSetUp { get; set; }

    public bool RegenerateOnRefresh { get; set; } = true;

    public bool HighlightSlots { get; set; } = true;

    /// <summary>The stock source for bags and saddlebags. Null means the built-in one.</summary>
    public string? BagsSource { get; set; }

    /// <summary>The stock source for retainers. Null means the built-in one.</summary>
    public string? RetainersSource { get; set; }

    public string? PriceSource { get; set; }

    /// <summary>Where parts are bought. Null means the region the player lives in.</summary>
    public string? BuyingRegion { get; set; }

    /// <summary>The windows whose height the player set by hand, so it no longer follows their content.</summary>
    public HashSet<string> ResizedWindows { get; set; } = [];
}

/// <summary>Loads the settings once and saves them when they change.</summary>
internal sealed class SettingsStore(IDalamudPluginInterface pluginInterface)
{
    public Settings Current { get; } = pluginInterface.GetPluginConfig() as Settings ?? new Settings();

    public void Save() => pluginInterface.SavePluginConfig(Current);
}
