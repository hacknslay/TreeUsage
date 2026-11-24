using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using TreeUsage.Core.Analysis;
using TreeUsage.Core.Formatting;
using TreeUsage.Core.Model;

namespace TreeUsage.App.ViewModels.Tabs;

public sealed record TopFileRow(int Rank, FileNode File, long Size, long Allocated, long Value, DateTime Modified)
{
    public string Name => File.Name;

    public string Folder => File.Parent?.FullPath ?? string.Empty;

    public string SizeText => ByteSizeFormatter.Format(Size);

    public string AllocatedText => ByteSizeFormatter.Format(Allocated);

    /// <summary>Size in the selected metric (allocated or logical).</summary>
    public string ValueText => ByteSizeFormatter.Format(Value);

    public string ModifiedText => Modified.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
}

/// <summary>The largest files below the folder.</summary>
public sealed partial class TopFilesTabViewModel : AnalysisTabViewModel<IReadOnlyList<TopFileRow>>
{
    public const int Count = 100;

    [ObservableProperty]
    private IReadOnlyList<TopFileRow> _rows = [];

    protected override IReadOnlyList<TopFileRow> Compute(DirectoryNode directory, SizeMetric metric, CancellationToken cancellationToken) =>
        FileStatistics.TopFiles(directory, Count, f => metric.ValueOf(f), cancellationToken)
            .Select((f, i) => new TopFileRow(i + 1, f, f.EffectiveSize, f.EffectiveAllocated, metric.ValueOf(f), f.LastWriteTimeUtc))
            .ToList();

    protected override void Apply(IReadOnlyList<TopFileRow>? result) => Rows = result ?? [];
}
