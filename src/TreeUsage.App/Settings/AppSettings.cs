using TreeUsage.App.Theming;
using TreeUsage.App.ViewModels;
using TreeUsage.App.ViewModels.Tabs;

namespace TreeUsage.App.Settings;

/// <summary>User preferences persisted between sessions.</summary>
public sealed record AppSettings
{
    public AppTheme Theme { get; init; } = AppTheme.System;

    /// <summary>Base text size in px (11-18); all other sizes derive from it.</summary>
    public double FontSize { get; init; } = FontSizes.DefaultBase;

    /// <summary>Pie slices smaller than this share of the total (in percent) are grouped into "Others".</summary>
    public decimal PieOthersThresholdPercent { get; init; } = ChartSettings.DefaultOthersThresholdPercent;

    /// <summary>Number of individual bars in the bar chart.</summary>
    public int BarTopCount { get; init; } = ChartSettings.DefaultBarTopCount;

    /// <summary>User defined folders that are never scanned (in addition to the platform defaults).</summary>
    public IReadOnlyList<string> ExcludedPaths { get; init; } = [];

    /// <summary>Number of folders read concurrently; 0 = automatic.</summary>
    public int ScanParallelism { get; init; }

    // Last view, restored on start.
    public ChartView ChartView { get; init; } = ChartView.Pie;

    public bool UseAllocatedSize { get; init; } = true;

    public TreemapColorMode TreemapColorMode { get; init; } = TreemapColorMode.Folder;

    /// <summary>Save every completed scan to the history database.</summary>
    public bool HistoryEnabled { get; init; } = true;

    /// <summary>Scans kept per scanned path.</summary>
    public int HistoryKeepPerRoot { get; init; } = TreeUsage.Data.History.HistoryDefaults.KeepPerRoot;

    /// <summary>Tab shown on the right side.</summary>
    public InfoTab SelectedTab { get; init; } = InfoTab.Chart;

    /// <summary>Widths of the tree columns Size, bar, % parent, Files (empty = defaults).</summary>
    public IReadOnlyList<double> TreeColumnWidths { get; init; } = [];

    /// <summary>Value equality including the list contents (records compare lists by reference).</summary>
    public bool Equals(AppSettings? other) =>
        other is not null
        && Theme == other.Theme
        && FontSize.Equals(other.FontSize)
        && PieOthersThresholdPercent == other.PieOthersThresholdPercent
        && BarTopCount == other.BarTopCount
        && ExcludedPaths.SequenceEqual(other.ExcludedPaths)
        && ScanParallelism == other.ScanParallelism
        && ChartView == other.ChartView
        && UseAllocatedSize == other.UseAllocatedSize
        && TreemapColorMode == other.TreemapColorMode
        && SelectedTab == other.SelectedTab
        && HistoryEnabled == other.HistoryEnabled
        && HistoryKeepPerRoot == other.HistoryKeepPerRoot
        && TreeColumnWidths.SequenceEqual(other.TreeColumnWidths);

    public override int GetHashCode() => HashCode.Combine(Theme, PieOthersThresholdPercent, BarTopCount, ExcludedPaths.Count, ScanParallelism, ChartView, UseAllocatedSize, TreemapColorMode);
}

/// <summary>Loads and saves <see cref="AppSettings"/>.</summary>
public interface ISettingsStore
{
    AppSettings Load();

    void Save(AppSettings settings);
}
