using Stashcraft.Core.Catalog;
using Stashcraft.Core.Pricing;

namespace Stashcraft.Core.Crafting;

/// <summary>Works out where every part of a craft comes from, for each of the three routes.</summary>
public sealed class RoutePlanner(IGameCatalog catalog, BuyingPrices prices)
{
    /// <param name="owned">How many of each item the player has, both qualities together.</param>
    public CraftPlan Plan(Recipe recipe, CraftRoute route, IReadOnlyDictionary<uint, int> owned, int crafts = 1)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(owned);
        ArgumentOutOfRangeException.ThrowIfLessThan(crafts, 1);

        return new CraftPlan(recipe, crafts, route, new Run(catalog, prices, route, owned).PlanRecipe(recipe, crafts));
    }

    private sealed class Run(
        IGameCatalog catalog,
        BuyingPrices prices,
        CraftRoute route,
        IReadOnlyDictionary<uint, int> owned)
    {
        private readonly PartsLedger ledger = new(owned);

        // What's being crafted right now, outermost first. A part that's already here would loop forever.
        private readonly List<uint> beingCrafted = [];

        public List<PlannedPart> PlanRecipe(Recipe recipe, int crafts)
        {
            beingCrafted.Add(recipe.ItemId);

            // Parts the player has go to the ingredients that need them directly,
            // before any step further back can use them up.
            var needs = Needs(recipe, crafts).Select(TakeWhatExists).ToList();
            var parts = needs.Select(FillTheRest).ToList();

            beingCrafted.RemoveAt(beingCrafted.Count - 1);
            return parts;
        }

        private IEnumerable<Ingredient> Needs(Recipe recipe, int crafts) => recipe.Ingredients
            .Where(ingredient => catalog.FindItem(ingredient.ItemId) is not { IsCrystal: true })
            .GroupBy(ingredient => ingredient.ItemId)
            .Select(same => new Ingredient(same.Key, same.Sum(ingredient => ingredient.Quantity) * crafts));

        private PlannedPart TakeWhatExists(Ingredient need)
        {
            if (route == CraftRoute.BuyEveryPart)
                return new PlannedPart(need.ItemId, need.Quantity, 0, 0, null, null);

            var fromLeftovers = ledger.TakeLeftovers(need.ItemId, need.Quantity);
            var fromOwned = ledger.TakeOwned(need.ItemId, need.Quantity - fromLeftovers);
            return new PlannedPart(need.ItemId, need.Quantity, fromOwned, fromLeftovers, null, null);
        }

        private PlannedPart FillTheRest(PlannedPart part)
        {
            var missing = part.Quantity - part.Owned - part.FromLeftovers;
            if (missing == 0)
                return part;

            // A step planned after this part was first looked at may have left some over.
            var fromLeftovers = ledger.TakeLeftovers(part.ItemId, missing);
            part = part with { FromLeftovers = part.FromLeftovers + fromLeftovers };
            missing -= fromLeftovers;
            if (missing == 0)
                return part;

            var purchase = Price(part.ItemId, missing);
            if (route != CraftRoute.BuyEveryPart && BestCraft(part.ItemId, missing) is { } craft && IsWorthCrafting(craft, purchase))
            {
                ledger.Reapply(craft.Changes);
                return part with { Crafted = craft.Step };
            }

            ledger.AddBought(part.ItemId, missing);
            return part with { Bought = purchase };
        }

        private bool IsWorthCrafting(CraftOption craft, Purchase purchase) =>
            route == CraftRoute.CraftEverything
            || (craft.IsComplete && (purchase.Cost is not { } price || craft.Cost < price));

        /// <summary>The price of this many more, on top of any the plan already buys.</summary>
        private Purchase Price(uint itemId, int quantity)
        {
            var already = ledger.Bought(itemId);
            var all = prices.Find(itemId, already + quantity);
            var before = already == 0 ? 0 : prices.Find(itemId, already)?.Cost ?? 0;
            return new Purchase(itemId, quantity, all?.Cost - before, all?.Source ?? PurchaseSource.Market);
        }

        private CraftOption? BestCraft(uint itemId, int quantity)
        {
            CraftOption? best = null;
            var tried = new List<Recipe>();
            if (beingCrafted.Contains(itemId))
                return null;

            foreach (var recipe in catalog.RecipesFor(itemId))
            {
                // Classes often share a recipe, and the same parts always cost the same.
                if (tried.Any(other => other.Yield == recipe.Yield && other.Ingredients.SequenceEqual(recipe.Ingredients)))
                    continue;

                tried.Add(recipe);
                var option = TryCraft(recipe, quantity);
                if (best is null || option.IsBetterThan(best))
                    best = option;
            }

            return best;
        }

        private CraftOption TryCraft(Recipe recipe, int quantity)
        {
            var checkpoint = ledger.Checkpoint;
            var crafts = (quantity + recipe.Yield - 1) / recipe.Yield;
            var step = new CraftStep(recipe, crafts, PlanRecipe(recipe, crafts));
            ledger.AddLeftovers(recipe.ItemId, step.Made - quantity);

            var plan = new CraftPlan(recipe, crafts, route, step.Parts);
            return new CraftOption(step, plan.IsComplete, plan.GilToSpend, ledger.RollBack(checkpoint));
        }
    }

    private sealed record CraftOption(
        CraftStep Step,
        bool IsComplete,
        long Cost,
        IReadOnlyList<PartsLedger.Change> Changes)
    {
        public bool IsBetterThan(CraftOption other) =>
            IsComplete != other.IsComplete ? IsComplete : Cost < other.Cost;
    }
}
