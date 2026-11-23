using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using TreeUsage.Core.Analysis;
using TreeUsage.Core.Formatting;
using TreeUsage.Core.Model;

namespace TreeUsage.App.ViewModels.Tabs;

/// <summary>One direct child of the analyzed folder.</summary>
public sealed record DetailsRow(
    FileSystemNode Node,
    string Name,
    string Type,
    bool IsDirectory,
    long Size,
    long Allocated,
    long Value,
    double Percent,
    long? Files,
    long? Folders,
    DateTime? Modified)
{
    public string SizeText => ByteSizeFormatter.Format(Size);

    /// <summary>Size in the selected metric (allocated or logical), like the tree.</summary>
    public string ValueText => ByteSizeFormatter.Format(Value);

    public string AllocatedText => ByteSizeFormatter.Format(Allocated);

    public string PercentText => Percent.ToString("F1", CultureInfo.CurrentCulture) + " %";

    public string FilesText => Files?.ToString("N0", CultureInfo.CurrentCulture) ?? string.Empty;

    public string FoldersText => Folders?.ToString("N0", CultureInfo.CurrentCulture) ?? string.Empty;

    public string ModifiedText => Modified?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) ?? string.Empty;
}

/// <summary>A key figure shown as small card above the table.</summary>
public sealed record DetailsStat(string Label, string Value);

public sealed record DetailsResult(IReadOnlyList<DetailsRow> Rows, DateTime? Newest, int FoldersWithErrors, int HardlinkDuplicates);

/// <summary>Key figures of the folder plus a table of its direct entries.</summary>
public sealed partial class DetailsTabViewModel : AnalysisTabViewModel<DetailsResult>
{
    [ObservableProperty]
    private IReadOnlyList<DetailsRow> _rows = [];

    [ObservableProperty]
    private IReadOnlyList<DetailsStat> _summary = [];

    public string Title => Directory?.FullPath ?? "No scan yet";

    protected override DetailsResult Compute(DirectoryNode directory, SizeMetric metric, CancellationToken cancellationToken)
    {
        var total = metric.ValueOf(directory);
        var rows = new List<DetailsRow>();
        foreach (var child in directory.Children)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var value = metric.ValueOf(child);
            var percent = total > 0 ? 100.0 * value / total : 0;
            rows.Add(child switch
            {
                DirectoryNode d => new DetailsRow(d, d.Name, "Folder", true, d.Size, d.Allocated, value, percent, d.FileCount, d.FolderCount,
                    FileStatistics.NewestModification(d, cancellationToken)),
                FileNode f => new DetailsRow(f, f.Name, f.Extension.Length > 0 ? f.Extension.ToLowerInvariant() + " file" : "File",
                    false, f.EffectiveSize, f.EffectiveAllocated, value, percent, null, null, f.LastWriteTimeUtc),
                _ => throw new InvalidOperationException("Unknown node type."),
            });
        }

        rows.Sort((a, b) => b.Value.CompareTo(a.Value));
        var directories = directory.DescendantsAndSelf().ToList();
        var errors = directories.Count(d => d.HasError);
        var duplicates = directories.Sum(d => d.Files.Count(f => f.IsHardlinkDuplicate));
        return new DetailsResult(rows, FileStatistics.NewestModification(directory, cancellationToken), errors, duplicates);
    }

    protected override void Apply(DetailsResult? result)
    {
        OnPropertyChanged(nameof(Title));
        if (result is null || Directory is not { } d)
        {
            Rows = [];
            Summary = [];
            return;
        }

        Rows = result.Rows;
        var culture = CultureInfo.CurrentCulture;
        Summary =
        [
            new("Size", ByteSizeFormatter.Format(d.Size)),
            new("Allocated", ByteSizeFormatter.Format(d.Allocated)),
            new("Files", d.FileCount.ToString("N0", culture)),
            new("Folders", d.FolderCount.ToString("N0", culture)),
            new("Last change", result.Newest?.ToLocalTime().ToString("g", culture) ?? "-"),
            new("Unreadable folders", result.FoldersWithErrors.ToString("N0", culture)),
            new("Hard link duplicates", result.HardlinkDuplicates.ToString("N0", culture)),
        ];
    }
}
