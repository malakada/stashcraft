using Stashcraft.Core.Crafting;
using Stashcraft.Core.Pricing;
using Stashcraft.Core.Storage;

namespace Stashcraft.Models;

internal enum PartSource
{
    /// <summary>The player has it. <see cref="PartRow.Pick"/> says where.</summary>
    Owned,

    /// <summary>An earlier step makes more than it needs.</summary>
    LeftOver,
    Bought,
}

/// <summary>One line down the left of the craft path: some of one part, from one place.</summary>
internal sealed record PartRow(
    uint ItemId,
    string Name,
    int Quantity,
    PartSource Source,
    string Detail,
    StockPick? Pick = null,
    long? Cost = null,
    PurchaseSource PurchaseSource = PurchaseSource.Market)
{
    public bool IsCollected => Pick is { IsWithPlayer: true };
}

/// <summary>Something that gets crafted, from rows and from other steps.</summary>
internal sealed record PathStep(string Name, int Quantity, int Made, IReadOnlyList<PathInput> Inputs);

/// <summary>One thing that goes into a step. Exactly one of the two is set.</summary>
internal sealed record PathInput(int Quantity, PartRow? Row, PathStep? Step);

/// <summary>Turns a plan into the rows and steps the craft path draws, and says where every owned part is.</summary>
internal sealed class PartsView
{
    private readonly Func<uint, string> nameOf;
    private readonly PlayerStock.PickList picks;
    private readonly List<PartRow> rows = [];

    private PartsView(CraftPlan plan, PlayerStock stock, Func<uint, string> nameOf)
    {
        this.nameOf = nameOf;
        picks = stock.StartPicking();
        Finished = new PathStep(nameOf(plan.Recipe.ItemId), plan.Crafts, plan.Crafts * plan.Recipe.Yield, Inputs(plan.Parts));
    }

    /// <summary>The finished item, with everything that leads to it.</summary>
    public PathStep Finished { get; }

    /// <summary>Every row, top to bottom.</summary>
    public IReadOnlyList<PartRow> Rows => rows;

    public static PartsView Create(CraftPlan plan, PlayerStock stock, Func<uint, string> nameOf) => new(plan, stock, nameOf);

    /// <summary>Where a pick is, in the words the design uses everywhere.</summary>
    public static string LocationOf(StockPick pick) => pick.IsWithPlayer
        ? "In your bags"
        : $"{StorageName(pick.Storage, pick.StorageName)}, bag {pick.Bag} ({Text.Number(pick.TotalThere)})";

    public static string StorageName(StorageId storage, string name) => storage.Kind switch
    {
        StorageKind.Bags => "Your bags",
        StorageKind.Saddlebag => "Saddlebag",
        StorageKind.PremiumSaddlebag => "Premium saddlebag",
        StorageKind.FreeCompanyChest => "Free company chest",
        _ => name,
    };

    private List<PathInput> Inputs(IReadOnlyList<PlannedPart> parts)
    {
        var inputs = new List<PathInput>();
        foreach (var part in parts.OrderBy(Place))
        {
            if (part.Crafted is { } step)
                inputs.Add(new PathInput(part.FromCraft, null, new PathStep(nameOf(part.ItemId), step.Crafts, step.Made, Inputs(step.Parts))));

            foreach (var row in RowsFor(part))
            {
                rows.Add(row);
                inputs.Add(new PathInput(row.Quantity, row, null));
            }
        }

        return inputs;
    }

    /// <summary>Crafted parts first, then owned ones, then anything that needs a purchase, so the ribbons cross less.</summary>
    private static int Place(PlannedPart part) => (NeedsPurchase(part), part.Crafted is not null) switch
    {
        (false, true) => 0,
        (false, false) => 1,
        (true, true) => 2,
        _ => 3,
    };

    private static bool NeedsPurchase(PlannedPart part) =>
        part.Bought is not null || (part.Crafted is { } step && step.Parts.Any(NeedsPurchase));

    private IEnumerable<PartRow> RowsFor(PlannedPart part)
    {
        var name = nameOf(part.ItemId);
        if (part.Owned > 0)
        {
            var found = picks.Pick(part.ItemId, part.Owned);

            // In the player's own bags, which bag it is doesn't matter.
            var withPlayer = found.Where(pick => pick.IsWithPlayer).ToList();
            if (withPlayer.Count > 0)
                yield return Owned(withPlayer[0], withPlayer.Sum(pick => pick.Take));
            foreach (var pick in found.Where(pick => !pick.IsWithPlayer))
                yield return Owned(pick, pick.Take);
        }

        if (part.FromLeftovers > 0)
            yield return new PartRow(part.ItemId, name, part.FromLeftovers, PartSource.LeftOver, "Left over from crafting");

        if (part.Bought is { } bought)
        {
            var detail = bought.Cost is { } cost
                ? $"Buy {Text.Number(bought.Quantity)} for {Text.Number(cost)} gil"
                : $"Buy {Text.Number(bought.Quantity)}, no price";
            yield return new PartRow(part.ItemId, name, bought.Quantity, PartSource.Bought, detail, null, bought.Cost, bought.Source);
        }

        PartRow Owned(StockPick pick, int quantity) => new(part.ItemId, name, quantity, PartSource.Owned, LocationOf(pick), pick);
    }
}
