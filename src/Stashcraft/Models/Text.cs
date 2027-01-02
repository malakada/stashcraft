using System.Globalization;
using Stashcraft.Core.Catalog;

namespace Stashcraft.Models;

/// <summary>The words and numbers several screens share.</summary>
internal static class Text
{
    public static string Number(long number) => number.ToString("N0", CultureInfo.CurrentCulture);

    /// <summary>A count for a small space: "999", then "2.8k", then "12k".</summary>
    public static string ShortNumber(int number) => number switch
    {
        < 1000 => Number(number),
        < 10_000 => $"{(number / 1000m).ToString("0.#", CultureInfo.CurrentCulture)}k",
        _ => $"{Number((long)Math.Round(number / 1000m, MidpointRounding.AwayFromZero))}k",
    };

    public static string Name(CraftClass craftClass) => craftClass.ToString();

    public static string Name(ItemType type) => type switch
    {
        ItemType.BattleGear => "Battle gear",
        ItemType.CrafterGear => "Crafter gear",
        ItemType.OlderGear => "Older gear",
        ItemType.MountsAndMinions => "Mounts and minions",
        ItemType.FoodAndPotions => "Food and potions",
        _ => type.ToString(),
    };

    public static string Recipes(int count) => count == 1 ? "1 recipe" : $"{Number(count)} recipes";

    /// <summary>How long ago, in one unit. Anything under a minute is "just now".</summary>
    public static string Ago(TimeSpan age) => age switch
    {
        { TotalMinutes: < 1 } => "just now",
        { TotalHours: < 1 } => Count((int)age.TotalMinutes, "minute"),
        { TotalDays: < 1 } => Count((int)age.TotalHours, "hour"),
        _ => Count((int)age.TotalDays, "day"),
    };

    /// <summary>
    /// What to call a part in a sentence. In English that's its plain noun, so "Cronopio Leather" is "the leather".
    /// Other languages put the noun elsewhere, so they get the whole name.
    /// </summary>
    public static string Short(string itemName, bool isEnglish)
    {
        if (!isEnglish)
            return itemName;
        var end = itemName.IndexOf(" of ", StringComparison.Ordinal);
        var noun = (end < 0 ? itemName : itemName[..end]).Split(' ')[^1];
        return $"the {noun.ToLowerInvariant()}";
    }

    private static string Count(int count, string unit) => count == 1 ? $"1 {unit} ago" : $"{count} {unit}s ago";
}
