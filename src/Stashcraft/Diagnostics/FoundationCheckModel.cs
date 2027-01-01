using Dalamud.Plugin.Services;
using Stashcraft.Core.Storage;
using Stashcraft.Game;
using Stashcraft.UI.Components;

namespace Stashcraft.Diagnostics;

internal sealed record StorageView(
    string Name,
    string Status,
    StorageLayout Layout,
    IReadOnlyDictionary<VisibleSlot, SlotView> Items);

/// <summary>What the milestone 0 window shows. Reads storage a few times a second while the window is open.</summary>
internal sealed class FoundationCheckModel : IDisposable
{
    private static readonly TimeSpan ReadInterval = TimeSpan.FromMilliseconds(250);

    private readonly IFramework framework;
    private readonly IPluginLog log;
    private readonly GameStorageReader reader;
    private readonly ItemLookup items;
    private readonly DatabaseCheck database;
    private TimeSpan sinceRead = ReadInterval;
    private bool failed;

    public FoundationCheckModel(
        IFramework framework,
        IPluginLog log,
        GameStorageReader reader,
        ItemLookup items,
        DatabaseCheck database)
    {
        this.framework = framework;
        this.log = log;
        this.reader = reader;
        this.items = items;
        this.database = database;
        framework.Update += OnUpdate;
    }

    public bool IsWatching { get; set; }

    public string DatabaseStatus => database.Status;

    public IReadOnlyList<StorageView> Storages { get; private set; } = [];

    public void Dispose() => framework.Update -= OnUpdate;

    private void OnUpdate(IFramework updated)
    {
        sinceRead += updated.UpdateDelta;
        if (!IsWatching || failed || sinceRead < ReadInterval)
            return;

        sinceRead = TimeSpan.Zero;
        try
        {
            Storages =
            [
                View("Open retainer", reader.ReadOpenRetainer(), StorageLayout.Retainer),
                View("Your bags", reader.ReadPlayerBags(), StorageLayout.PlayerBags),
                View("Saddlebag", reader.ReadSaddlebag(), StorageLayout.Saddlebag),
            ];
        }
        catch (Exception error)
        {
            failed = true;
            log.Error(error, "Reading storage failed, so the check has stopped reading");
        }
    }

    private StorageView View(string name, StorageReading reading, StorageLayout layout)
    {
        var status = reading.State switch
        {
            StorageReadState.NotOpen => "Not open",
            StorageReadState.Sorting => "The game is sorting",
            StorageReadState.UnexpectedLayout =>
                $"Doesn't fit {layout.BagCount} bags of {layout.SlotsPerBag}. The game shows {reading.Positions} slots.",
            _ => $"{reading.Stacks.Count} stacks, {reading.Positions} slots",
        };
        return new StorageView(name, status, layout, reading.Stacks.ToDictionary(stack => stack.Location, View));
    }

    private SlotView View(ItemStack stack)
    {
        var (name, icon) = items.Find(stack.ItemId);
        return new SlotView(icon, stack.IsHighQuality, name, stack.Quantity);
    }
}
