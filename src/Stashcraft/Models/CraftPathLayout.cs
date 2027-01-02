using Stashcraft.UI;

namespace Stashcraft.Models;

internal enum RibbonKind
{
    Owned,
    Crafted,
    Bought,
}

/// <summary>A band that flows from left to right. Its thickness is its quantity.</summary>
internal sealed record Ribbon(RibbonKind Kind, float FromX, float FromY, float ToX, float ToY, float Thickness);

/// <param name="LabelBelow">True when the label sits by the bottom edge, out of the way of the ribbon leaving it.</param>
internal sealed record StepBar(string Label, float X, float Top, float Bottom, float LabelWidth, bool LabelBelow);

/// <summary>Where everything in a craft path goes, in the design's pixels. Pure arithmetic, so it can be tested.</summary>
internal sealed class CraftPathLayout
{
    public const float FinishX = 662;
    public const float FinishWidth = 7;
    public const float StepWidth = 34;
    public const float GridX = 200;
    public const float Width = 764;

    private const float FirstRowCenter = 33;
    private const float OwnedStartX = 236;
    private const float BoughtStartX = 200;
    private const float RowPadding = 8;
    private const float SpaceBelow = 15;
    private const float MostPerItem = 12;
    private const float NeighborRoom = 54;
    private const float Thinnest = 2;
    private const float StepPadding = 5;
    private const float StepGap = 2;
    private const float FinishPadding = 8;
    private const float FinishGap = 5;
    private const float LabelGap = 10;

    private readonly List<Ribbon> ribbons = [];
    private readonly List<StepBar> steps = [];
    private readonly Dictionary<PartRow, int> rowIndex = new(ReferenceEqualityComparer.Instance);
    private readonly float perItem;
    private readonly int depth;

    public CraftPathLayout(PartsView parts)
    {
        ArgumentNullException.ThrowIfNull(parts);

        for (var i = 0; i < parts.Rows.Count; i++)
            rowIndex[parts.Rows[i]] = i;
        perItem = PerItem(parts.Rows);
        depth = Depth(parts.Finished);

        var lowest = parts.Rows.Count == 0
            ? 0
            : RowCenter(parts.Rows.Count - 1) + (Thickness(parts.Rows[^1].Quantity) / 2) + SpaceBelow;
        Height = Math.Max((parts.Rows.Count * Tokens.Size.CraftPathPitch) + RowPadding, lowest);

        var (height, _) = Stack(parts.Finished, FinishPadding, FinishGap);
        Height = Math.Max(Height, height);
        FinishTop = (Height - height) / 2;
        FinishBottom = FinishTop + height;
        Place(parts.Finished, 0, FinishX, FinishTop + FinishPadding, FinishGap);
    }

    public float Height { get; }

    public float FinishTop { get; }

    public float FinishBottom { get; }

    public IReadOnlyList<Ribbon> Ribbons => ribbons;

    public IReadOnlyList<StepBar> Steps => steps;

    public static float RowCenter(int row) => FirstRowCenter + (row * Tokens.Size.CraftPathPitch);

    private static int Depth(PathStep step) =>
        step.Inputs.Max(input => input.Step is null ? (int?)0 : 1 + Depth(input.Step)) ?? 0;

    /// <summary>As wide as the design allows, until two neighbors would touch.</summary>
    private static float PerItem(IReadOnlyList<PartRow> rows)
    {
        var most = MostPerItem;
        for (var i = 0; i < rows.Count; i++)
        {
            var next = i + 1 < rows.Count ? rows[i + 1].Quantity : 0;
            most = Math.Min(most, NeighborRoom * 2 / (rows[i].Quantity + next));
        }

        return most;
    }

    private float Thickness(int quantity) => Math.Max(Thinnest, quantity * perItem);

    private (float Height, float Inputs) Stack(PathStep step, float padding, float gap)
    {
        var inputs = step.Inputs.Sum(input => Thickness(input.Quantity)) + (gap * Math.Max(0, step.Inputs.Count - 1));
        return (inputs + (padding * 2), inputs);
    }

    /// <summary>The middle of the rows that lead to a step, which is where its bar goes.</summary>
    private float Center(PathStep step)
    {
        var centers = step.Inputs
            .Select(input => input.Row is { } row ? RowCenter(rowIndex[row]) : Center(input.Step!))
            .ToList();
        return centers.Count == 0 ? FirstRowCenter : (centers.Min() + centers.Max()) / 2;
    }

    /// <summary>Steps nearer the finished item sit further right.</summary>
    private float StepX(int level) => OwnedStartX + ((FinishX - OwnedStartX) * (depth + 1 - level) / (depth + 1)) - 25.56f;

    private void Place(PathStep step, int level, float toX, float inputTop, float gap)
    {
        foreach (var input in step.Inputs)
        {
            var thickness = Thickness(input.Quantity);
            var toY = inputTop + (thickness / 2);
            inputTop += thickness + gap;
            if (input.Row is { } row)
            {
                var (kind, fromX) = row.Source switch
                {
                    PartSource.Bought => (RibbonKind.Bought, BoughtStartX),
                    PartSource.LeftOver => (RibbonKind.Crafted, OwnedStartX),
                    _ => (RibbonKind.Owned, OwnedStartX),
                };
                ribbons.Add(new Ribbon(kind, fromX, RowCenter(rowIndex[row]), toX, toY, thickness));
                continue;
            }

            var made = input.Step!;
            var x = StepX(level + 1);
            var center = Center(made);
            var (height, _) = Stack(made, StepPadding, StepGap);
            var top = center - (height / 2);
            ribbons.Add(new Ribbon(RibbonKind.Crafted, x + StepWidth - 2, center, toX, toY, thickness));
            steps.Add(new StepBar(
                $"Craft {Text.Number(made.Quantity)} {made.Name}",
                x,
                top,
                top + height,
                toX - x - StepWidth - (LabelGap * 2),
                toY < center));
            Place(made, level + 1, x + 1, top + StepPadding, StepGap);
        }
    }
}
