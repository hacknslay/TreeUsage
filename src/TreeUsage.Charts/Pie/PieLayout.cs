namespace TreeUsage.Charts.Pie;

/// <summary>One input value of a pie chart.</summary>
/// <param name="Label">Display label.</param>
/// <param name="Value">Non-negative value; zero values are ignored.</param>
/// <param name="Tag">Arbitrary payload (e.g. the file system node), passed through to the slice.</param>
public sealed record PieItem(string Label, long Value, object? Tag = null);

public enum PieSliceKind
{
    /// <summary>A single input item.</summary>
    Item,

    /// <summary>Small items grouped together.</summary>
    Others,

    /// <summary>Free space of the volume.</summary>
    FreeSpace,
}

/// <summary>A computed pie slice. Angles are in degrees, 0 = 12 o'clock, increasing clockwise.</summary>
public sealed record PieSlice(
    PieSliceKind Kind,
    string Label,
    long Value,
    double Fraction,
    double StartAngle,
    double SweepAngle,
    object? Tag,
    int ColorIndex,
    IReadOnlyList<PieItem> Members)
{
    public double EndAngle => StartAngle + SweepAngle;

    public bool Contains(double angle) => angle >= StartAngle && angle < EndAngle;
}

public sealed record PieLayoutOptions
{
    /// <summary>Items smaller than this fraction of the total (0..1) are grouped into "Others".</summary>
    public double OthersThreshold { get; init; } = 0.02;

    /// <summary>Maximum number of individual item slices; further items go to "Others".</summary>
    public int MaxItemSlices { get; init; } = 12;
}

/// <summary>Computes pie slices: sorting, grouping of small items into "Others", free space and angles.</summary>
public static class PieLayout
{
    public const string OthersLabel = "Others";
    public const string FreeSpaceLabel = "Free space";

    public static IReadOnlyList<PieSlice> Compute(
        IEnumerable<PieItem> items,
        long freeSpace = 0,
        PieLayoutOptions? options = null)
    {
        options ??= new PieLayoutOptions();
        freeSpace = Math.Max(0, freeSpace);

        var sorted = items
            .Where(i => i.Value > 0)
            .OrderByDescending(i => i.Value)
            .ThenBy(i => i.Label, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var total = sorted.Sum(i => i.Value) + freeSpace;
        if (total <= 0)
        {
            return [];
        }

        var shown = new List<PieItem>();
        var others = new List<PieItem>();
        foreach (var item in sorted)
        {
            var bigEnough = (double)item.Value / total >= options.OthersThreshold;
            if (bigEnough && shown.Count < Math.Max(0, options.MaxItemSlices))
            {
                shown.Add(item);
            }
            else
            {
                others.Add(item);
            }
        }

        // An "Others" group with a single member says nothing; show the item itself.
        if (others.Count == 1)
        {
            shown.Add(others[0]);
            others.Clear();
        }

        var specs = new List<(PieSliceKind Kind, string Label, long Value, object? Tag, int Color, IReadOnlyList<PieItem> Members)>();
        for (var i = 0; i < shown.Count; i++)
        {
            specs.Add((PieSliceKind.Item, shown[i].Label, shown[i].Value, shown[i].Tag, i, [shown[i]]));
        }

        if (others.Count > 0)
        {
            specs.Add((PieSliceKind.Others, OthersLabel, others.Sum(o => o.Value), null, -1, others));
        }

        if (freeSpace > 0)
        {
            specs.Add((PieSliceKind.FreeSpace, FreeSpaceLabel, freeSpace, null, -1, []));
        }

        var slices = new List<PieSlice>(specs.Count);
        double start = 0;
        for (var i = 0; i < specs.Count; i++)
        {
            var spec = specs[i];
            var fraction = (double)spec.Value / total;
            // The last slice closes the circle exactly (no floating point gap).
            var sweep = i == specs.Count - 1 ? 360 - start : fraction * 360;
            slices.Add(new PieSlice(spec.Kind, spec.Label, spec.Value, fraction, start, sweep, spec.Tag, spec.Color, spec.Members));
            start += sweep;
        }

        return slices;
    }

    /// <summary>Returns the slice at <paramref name="angle"/> (degrees, any range), or null.</summary>
    public static PieSlice? HitTest(IReadOnlyList<PieSlice> slices, double angle)
    {
        angle %= 360;
        if (angle < 0)
        {
            angle += 360;
        }

        return slices.FirstOrDefault(s => s.Contains(angle));
    }

    /// <summary>
    /// Converts a point relative to the pie center (screen coordinates, y down) to an angle
    /// (0 = up, clockwise) in degrees.
    /// </summary>
    public static double AngleOf(double dx, double dy)
    {
        var degrees = Math.Atan2(dx, -dy) * 180 / Math.PI;
        return degrees < 0 ? degrees + 360 : degrees;
    }
}
