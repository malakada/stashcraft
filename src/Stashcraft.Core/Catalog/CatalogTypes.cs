namespace Stashcraft.Core.Catalog;

/// <summary>In the game's own order, so a class's place here is its crafting type in the recipe sheet.</summary>
public enum CraftClass
{
    Carpenter,
    Blacksmith,
    Armorer,
    Goldsmith,
    Leatherworker,
    Weaver,
    Alchemist,
    Culinarian,
}

public enum ItemType
{
    Housing,
    Glamour,
    BattleGear,
    CrafterGear,
    OlderGear,
    MountsAndMinions,
    FoodAndPotions,
    Materials,
}

/// <param name="VendorPrice">What a vendor charges in gil, or null when none sells it.</param>
/// <param name="IsCrystal">Shards, crystals and clusters, which Stashcraft leaves out of everything.</param>
public sealed record CatalogItem(
    uint Id,
    string Name,
    uint IconId,
    ItemType Type,
    bool CanBeHighQuality = false,
    bool IsMarketable = true,
    long? VendorPrice = null,
    bool IsCrystal = false);

public sealed record Ingredient(uint ItemId, int Quantity);

/// <param name="Yield">How many one craft makes.</param>
/// <param name="Level">The class level the recipe needs.</param>
public sealed record Recipe(
    uint Id,
    uint ItemId,
    int Yield,
    CraftClass Class,
    int Level,
    IReadOnlyList<Ingredient> Ingredients);

public sealed record World(uint Id, string Name, string DataCenter, string Region);

/// <summary>Everything that comes from the game's own files.</summary>
public interface IGameCatalog
{
    IReadOnlyList<Recipe> Recipes { get; }

    IReadOnlyList<World> Worlds { get; }

    CatalogItem? FindItem(uint itemId);

    /// <summary>Every recipe that makes an item. Several classes can share one.</summary>
    IReadOnlyList<Recipe> RecipesFor(uint itemId);
}
