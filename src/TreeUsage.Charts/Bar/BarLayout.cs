namespace TreeUsage.Charts.Bar;

/// <summary>One input value of a bar chart.</summary>
public sealed record BarItem(string Label, long Value, object? Tag = null);

public enum BarKind
{
    Item,
    Others,
}

/// <summary>A computed bar.</summary>
/// <param name="LengthFraction">Bar length relative to the longest bar (0..1).</param>
/// <param name="ShareOfTotal">Share of the sum of all items (0..1).</param>
/// <param name="ColorIndex">Categorical color index (rank), -1 for "Others".</param>
public sealed record BarEntry(
    BarKind Kind,
    string Label,
    long Value,
    double LengthFraction,
    double ShareOfTotal,
    object? Tag,
    int ColorIndex,
    IReadOnlyList<BarItem> Members);

/// <summary>Computes a top-N bar chart: largest items first, the rest grouped into "Others".</summary>
public static class BarLayout
{
    public const string OthersLabel = "Others";

    public static IReadOnlyList<BarEntry> Compute(IEnumerable<BarItem> items, int topCount)
    {
        topCount = Math.Max(1, topCount);
        var sorted = items
            .Where(i => i.Value > 0)
            .OrderByDescending(i => i.Value)
            .ThenBy(i => i.Label, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var total = sorted.Sum(i => i.Value);
        if (total <= 0)
        {
            return [];
        }

        // Grouping a single remaining item makes no sense; show it instead.
        var shown = sorted.Count == topCount + 1 ? sorted : sorted.Take(topCount).ToList();
        var rest = sorted.Skip(shown.Count).ToList();

        var specs = shown
            .Select((item, rank) => (Kind: BarKind.Item, item.Label, item.Value, item.Tag, Color: rank, Members: (IReadOnlyList<BarItem>)[item]))
            .ToList();
        if (rest.Count > 0)
        {
            specs.Add((BarKind.Others, OthersLabel, rest.Sum(r => r.Value), null, -1, rest));
        }

        double max = specs.Max(s => s.Value);
        return specs
            .Select(s => new BarEntry(s.Kind, s.Label, s.Value, s.Value / max, (double)s.Value / total, s.Tag, s.Color, s.Members))
            .ToList();
    }
}
