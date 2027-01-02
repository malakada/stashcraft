using System.Collections.Frozen;
using Lumina.Data;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using Stashcraft.Core.Catalog;
using CatalogWorld = Stashcraft.Core.Catalog.World;
using GameItem = Lumina.Excel.Sheets.Item;
using GameRecipe = Lumina.Excel.Sheets.Recipe;
using GameWorld = Lumina.Excel.Sheets.World;
using Recipe = Stashcraft.Core.Catalog.Recipe;

namespace Stashcraft.Game;

/// <summary>
/// Items, recipes, worlds and vendor prices from the game's own files, in the player's language.
/// It reads everything when it's built, which takes a moment, so build it off the game's thread.
/// </summary>
internal sealed class LuminaGameCatalog : IGameCatalog
{
    private const uint UnlockMount = 1322;
    private const uint UnlockMinion = 853;
    private const uint UnlockBarding = 1013;
    private const uint Medicine = 44;
    private const uint Meal = 46;
    private const uint Dye = 55;
    private const uint Furnishing = 57;
    private const uint Crystal = 59;
    private const uint FirstHousing = 64;
    private const uint LastHousing = 80;
    private const uint Gardening = 82;
    private const uint OrchestrionRoll = 94;
    private const uint Painting = 95;
    private const uint Outfit = 112;
    private const uint FirstTool = 12;
    private const uint LastTool = 33;
    private const uint SecondaryFishingTool = 99;

    // Fixed names, because the game's are translated. These are the ones players and price sites use.
    private static readonly Dictionary<uint, string> Regions = new()
    {
        [1] = "Japan",
        [2] = "North America",
        [3] = "Europe",
        [4] = "Oceania",
    };

    private readonly FrozenDictionary<uint, CatalogItem> items;
    private readonly FrozenDictionary<uint, IReadOnlyList<Recipe>> recipesByItem;

    public LuminaGameCatalog(ExcelModule excel, Language language)
    {
        ArgumentNullException.ThrowIfNull(excel);

        var recipes = excel.GetSheet<GameRecipe>(language)
            .Where(recipe => recipe.ItemResult.RowId != 0 && recipe.CraftType.RowId < (uint)Enum.GetValues<CraftClass>().Length)
            .Select(Convert)
            .Where(recipe => recipe.Ingredients.Count > 0)
            .ToList();
        var itemSheet = excel.GetSheet<GameItem>(language);
        var vendorItems = excel.GetSubrowSheet<GilShopItem>(language)
            .SelectMany(shop => shop)
            .Select(sold => sold.Item.RowId)
            .ToHashSet();

        var needed = recipes.SelectMany(recipe => recipe.Ingredients.Select(part => part.ItemId).Append(recipe.ItemId)).ToHashSet();
        var topLevel = recipes.Max(recipe => itemSheet.GetRowOrDefault(recipe.ItemId)?.LevelEquip ?? 0);
        items = needed
            .Select(itemId => itemSheet.GetRowOrDefault(itemId))
            .OfType<GameItem>()
            .Select(item => Convert(item, vendorItems.Contains(item.RowId), topLevel))
            .Where(item => item.Name.Length > 0)
            .ToFrozenDictionary(item => item.Id);

        // Recipes the game has dropped keep a row with no name.
        Recipes = [.. recipes.Where(recipe =>
            items.ContainsKey(recipe.ItemId) && recipe.Ingredients.All(part => items.ContainsKey(part.ItemId)))];
        recipesByItem = Recipes.GroupBy(recipe => recipe.ItemId)
            .ToFrozenDictionary(same => same.Key, same => (IReadOnlyList<Recipe>)[.. same]);
        Worlds = [.. excel.GetSheet<GameWorld>(language)
            .Where(world => world.IsPublic && world.DataCenter.ValueNullable is { } center && Regions.ContainsKey(center.Region.RowId))
            .Select(world => new CatalogWorld(
                world.RowId,
                world.Name.ExtractText(),
                world.DataCenter.Value.Name.ExtractText(),
                Regions[world.DataCenter.Value.Region.RowId]))];
    }

    public IReadOnlyList<Recipe> Recipes { get; }

    public IReadOnlyList<CatalogWorld> Worlds { get; }

    public CatalogItem? FindItem(uint itemId) => items.GetValueOrDefault(itemId);

    public IReadOnlyList<Recipe> RecipesFor(uint itemId) => recipesByItem.GetValueOrDefault(itemId) ?? [];

    private static Recipe Convert(GameRecipe recipe)
    {
        var parts = new List<Ingredient>();
        for (var i = 0; i < recipe.Ingredient.Count; i++)
        {
            // Unused places hold 0 or -1.
            var itemId = recipe.Ingredient[i].RowId;
            if (itemId is not 0 and < int.MaxValue && recipe.AmountIngredient[i] > 0)
                parts.Add(new Ingredient(itemId, recipe.AmountIngredient[i]));
        }

        return new Recipe(
            recipe.RowId,
            recipe.ItemResult.RowId,
            Math.Max((byte)1, recipe.AmountResult),
            (CraftClass)recipe.CraftType.RowId,
            recipe.RecipeLevelTable.ValueNullable?.ClassJobLevel ?? 1,
            parts);
    }

    private static CatalogItem Convert(GameItem item, bool isSoldByVendor, int topLevel) => new(
        item.RowId,
        item.Name.ExtractText(),
        item.Icon,
        TypeOf(item, topLevel),
        item.CanBeHq,
        item.ItemSearchCategory.RowId != 0,
        isSoldByVendor && item.PriceMid > 0 ? item.PriceMid : null,
        item.ItemUICategory.RowId == Crystal);

    private static ItemType TypeOf(GameItem item, int topLevel)
    {
        var category = item.ItemUICategory.RowId;
        if (item.ItemAction.ValueNullable?.Action.RowId is UnlockMount or UnlockMinion or UnlockBarding)
            return ItemType.MountsAndMinions;
        if (category is Medicine or Meal)
            return ItemType.FoodAndPotions;
        if (category is Furnishing or (>= FirstHousing and <= LastHousing) or Gardening or OrchestrionRoll or Painting)
            return ItemType.Housing;
        if (category is Dye or Outfit)
            return ItemType.Glamour;
        if (item.EquipSlotCategory.RowId == 0)
            return ItemType.Materials;

        // Tools and anything only crafters or gatherers can wear.
        if (category is (>= FirstTool and <= LastTool) or SecondaryFishingTool || IsForHandOrLand(item))
            return ItemType.CrafterGear;
        if (item.LevelEquip <= 1)
            return ItemType.Glamour;
        return item.LevelEquip >= topLevel ? ItemType.BattleGear : ItemType.OlderGear;
    }

    private static bool IsForHandOrLand(GameItem item) =>
        item.ClassJobCategory.ValueNullable is { } classes
        && (classes.CRP || classes.BSM || classes.ARM || classes.GSM || classes.LTW || classes.WVR || classes.ALC || classes.CUL
            || classes.MIN || classes.BTN || classes.FSH)
        && !(classes.GLA || classes.PGL || classes.MRD || classes.LNC || classes.ARC || classes.CNJ || classes.THM);
}
