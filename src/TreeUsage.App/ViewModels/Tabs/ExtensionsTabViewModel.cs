using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using TreeUsage.App.Theming;
using TreeUsage.Core.Analysis;
using TreeUsage.Core.Formatting;
using TreeUsage.Core.Model;

namespace TreeUsage.App.ViewModels.Tabs;

/// <summary>Totals of one file extension.</summary>
public sealed record ExtensionRow(string Extension, long Files, long Size, long Allocated, long Value, double Percent, double Fraction, int Rank)
    : IChartColored
{
    public string Label => Extension.Length == 0 ? TreemapViewModel.NoExtensionLabel : Extension;

    public string FilesText => Files.ToString("N0", CultureInfo.CurrentCulture);

    public string SizeText => ByteSizeFormatter.Format(Size);

    public string AllocatedText => ByteSizeFormatter.Format(Allocated);

    /// <summary>Size in the selected metric (allocated or logical).</summary>
    public string ValueText => ByteSizeFormatter.Format(Value);

    public string PercentText => Percent.ToString("F1", CultureInfo.CurrentCulture) + " %";

    // Same colors as the treemap's file type mode: the largest extensions get a series color.
    public ChartColorKind ColorKind => Rank < ThemeResources.ChartSeriesCount ? ChartColorKind.Series : ChartColorKind.Others;

    public int ColorIndex => Rank;
}

/// <summary>Space used per file extension.</summary>
public sealed partial class ExtensionsTabViewModel : AnalysisTabViewModel<IReadOnlyList<ExtensionRow>>
{
    [ObservableProperty]
    private IReadOnlyList<ExtensionRow> _rows = [];

    protected override IReadOnlyList<ExtensionRow> Compute(DirectoryNode directory, SizeMetric metric, CancellationToken cancellationToken)
    {
        var stats = FileStatistics.ByExtension(directory, cancellationToken);
        long Value(ExtensionStat s) => metric == SizeMetric.Allocated ? s.Allocated : s.Size;
        var sorted = stats.OrderByDescending(Value).ThenBy(s => s.Extension, StringComparer.Ordinal).ToList();
        var total = sorted.Sum(Value);
        var max = sorted.Count > 0 ? Math.Max(1, Value(sorted[0])) : 1;
        return sorted
            .Select((s, i) => new ExtensionRow(s.Extension, s.FileCount, s.Size, s.Allocated, Value(s),
                total > 0 ? 100.0 * Value(s) / total : 0, (double)Value(s) / max, i))
            .ToList();
    }

    protected override void Apply(IReadOnlyList<ExtensionRow>? result) => Rows = result ?? [];
}
