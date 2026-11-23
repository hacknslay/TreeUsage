using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using TreeUsage.Core.Analysis;
using TreeUsage.Core.Formatting;
using TreeUsage.Core.Model;

namespace TreeUsage.App.ViewModels.Tabs;

/// <summary>Totals of one age range.</summary>
public sealed record AgeRow(string Label, long Files, long Size, long Allocated, long Value, double Percent, double Fraction, int Index)
    : IChartColored
{
    public string FilesText => Files.ToString("N0", CultureInfo.CurrentCulture) + " files";

    public string SizeText => ByteSizeFormatter.Format(Size);

    public string AllocatedText => ByteSizeFormatter.Format(Allocated);

    /// <summary>Size in the selected metric (allocated or logical).</summary>
    public string ValueText => ByteSizeFormatter.Format(Value);

    public string PercentText => Percent.ToString("F1", CultureInfo.CurrentCulture) + " %";

    public ChartColorKind ColorKind => ChartColorKind.Series;

    public int ColorIndex => 0;
}

/// <summary>Space by age of the last modification.</summary>
public sealed partial class AgeTabViewModel : AnalysisTabViewModel<IReadOnlyList<AgeRow>>
{
    private readonly Func<DateTime> _utcNow;

    [ObservableProperty]
    private IReadOnlyList<AgeRow> _rows = [];

    public AgeTabViewModel(Func<DateTime>? utcNow = null) => _utcNow = utcNow ?? (() => DateTime.UtcNow);

    protected override IReadOnlyList<AgeRow> Compute(DirectoryNode directory, SizeMetric metric, CancellationToken cancellationToken)
    {
        var stats = FileStatistics.ByAge(directory, _utcNow(), cancellationToken: cancellationToken);
        long Value(AgeBucketStat s) => metric == SizeMetric.Allocated ? s.Allocated : s.Size;
        var total = stats.Sum(Value);
        var max = Math.Max(1, stats.Select(Value).DefaultIfEmpty(0).Max());
        return stats
            .Select((s, i) => new AgeRow(s.Bucket.Label, s.FileCount, s.Size, s.Allocated, Value(s),
                total > 0 ? 100.0 * Value(s) / total : 0, (double)Value(s) / max, i))
            .ToList();
    }

    protected override void Apply(IReadOnlyList<AgeRow>? result) => Rows = result ?? [];
}
