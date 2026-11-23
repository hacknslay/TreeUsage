using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TreeUsage.App.Theming;
using TreeUsage.Core.Formatting;
using TreeUsage.Core.Model;

namespace TreeUsage.App.ViewModels;

/// <summary>How treemap tiles are colored.</summary>
public enum TreemapColorMode
{
    /// <summary>Each top-level entry has its own color, inherited by its contents.</summary>
    Folder,

    /// <summary>Files are colored by extension (largest extensions get their own color).</summary>
    FileType,
}

/// <summary>A color assignment shown in the treemap legend.</summary>
public sealed record TreemapLegendItem(string Label, long Value, ChartColorKind ColorKind, int ColorIndex) : IChartColored
{
    public string SizeText => ByteSizeFormatter.Format(Value);
}

/// <summary>Treemap of all descendants of one directory.</summary>
public sealed partial class TreemapViewModel : DirectoryChartViewModel
{
    public const string NoExtensionLabel = "(no extension)";

    private static readonly IChartColored OthersColor = new TreemapLegendItem(string.Empty, 0, ChartColorKind.Others, -1);

    private readonly Dictionary<string, IChartColored> _extensionColors = new(StringComparer.OrdinalIgnoreCase);
    private readonly IChartColored[] _seriesColors = Enumerable.Range(0, ThemeResources.ChartSeriesCount)
        .Select(i => (IChartColored)new TreemapLegendItem(string.Empty, 0, ChartColorKind.Series, i))
        .ToArray();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFolderColoring), nameof(IsFileTypeColoring))]
    private TreemapColorMode _colorMode = TreemapColorMode.Folder;

    [ObservableProperty]
    private IReadOnlyList<TreemapLegendItem> _legend = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HoverText), nameof(HoverTitle), nameof(HoverDetail))]
    private FileSystemNode? _hoveredNode;

    /// <summary>Incremented whenever tiles or colors change, so the view re-renders.</summary>
    [ObservableProperty]
    private int _version;

    public bool IsFolderColoring
    {
        get => ColorMode == TreemapColorMode.Folder;
        set
        {
            if (value)
            {
                ColorMode = TreemapColorMode.Folder;
            }
        }
    }

    public bool IsFileTypeColoring
    {
        get => ColorMode == TreemapColorMode.FileType;
        set
        {
            if (value)
            {
                ColorMode = TreemapColorMode.FileType;
            }
        }
    }

    public string Title => Directory?.Name ?? "No scan yet";

    public string Subtitle => Directory is null
        ? "Scan a folder to see its contents as tiles."
        : $"{ByteSizeFormatter.Format(Metric.ValueOf(Directory))}  -  {Directory.FileCount:N0} files in {Directory.FolderCount:N0} folders";

    public string HoverText
    {
        get
        {
            if (HoveredNode is not { } node || Directory is null)
            {
                return "Point at a tile for details, click to open its top-level folder.";
            }

            var total = Metric.ValueOf(Directory);
            var share = total > 0 ? (100.0 * ValueOf(node) / total).ToString("F1", CultureInfo.CurrentCulture) : "0";
            return $"{node.FullPath}  -  {ByteSizeFormatter.Format(ValueOf(node))} ({share} %)";
        }
    }

    /// <summary>Name of the hovered tile (first line of the in-chart tooltip).</summary>
    public string HoverTitle => HoveredNode?.Name ?? string.Empty;

    /// <summary>Size and share of the hovered tile (second line of the in-chart tooltip).</summary>
    public string HoverDetail
    {
        get
        {
            if (HoveredNode is not { } node || Directory is null)
            {
                return string.Empty;
            }

            var total = Metric.ValueOf(Directory);
            var share = total > 0 ? (100.0 * ValueOf(node) / total).ToString("F1", CultureInfo.CurrentCulture) : "0";
            var kind = node is DirectoryNode d ? $"  -  {d.FileCount:N0} files" : string.Empty;
            return $"{ByteSizeFormatter.Format(ValueOf(node))}  ({share} %){kind}";
        }
    }

    public long ValueOf(FileSystemNode node) => Metric.ValueOf(node);

    /// <summary>Theme color of a tile.</summary>
    /// <param name="node">The tile's node.</param>
    /// <param name="topLevelIndex">Rank of its top-level ancestor (by size) within <see cref="DirectoryChartViewModel.Directory"/>.</param>
    public IChartColored ColorOf(FileSystemNode node, int topLevelIndex)
    {
        if (ColorMode == TreemapColorMode.Folder)
        {
            return topLevelIndex < _seriesColors.Length ? _seriesColors[topLevelIndex] : OthersColor;
        }

        return node is FileNode file && _extensionColors.TryGetValue(ExtensionKey(file), out var color)
            ? color
            : OthersColor;
    }

    partial void OnColorModeChanged(TreemapColorMode value) => Refresh();

    protected override void Refresh()
    {
        HoveredNode = null;
        _extensionColors.Clear();
        Legend = Directory is null
            ? []
            : ColorMode == TreemapColorMode.Folder ? FolderLegend(Directory) : FileTypeLegend(Directory);
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Subtitle));
        Version++;
    }

    private List<TreemapLegendItem> FolderLegend(DirectoryNode directory)
    {
        // Same order as the layout: by value, stable for equal values.
        var children = directory.Children.Where(c => ValueOf(c) > 0).OrderByDescending(ValueOf).ToList();
        var legend = children
            .Take(_seriesColors.Length)
            .Select((c, i) => new TreemapLegendItem(c.Name, ValueOf(c), ChartColorKind.Series, i))
            .ToList();
        AddOthers(legend, children.Skip(_seriesColors.Length).Select(ValueOf).ToList());
        return legend;
    }

    private List<TreemapLegendItem> FileTypeLegend(DirectoryNode directory)
    {
        var totals = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in directory.DescendantsAndSelf().SelectMany(d => d.Files))
        {
            var key = ExtensionKey(file);
            totals[key] = totals.GetValueOrDefault(key) + ValueOf(file);
        }

        var sorted = totals.Where(t => t.Value > 0)
            .OrderByDescending(t => t.Value)
            .ThenBy(t => t.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var legend = new List<TreemapLegendItem>();
        foreach (var (key, value) in sorted.Take(_seriesColors.Length))
        {
            var index = legend.Count;
            _extensionColors[key] = _seriesColors[index];
            legend.Add(new TreemapLegendItem(key.Length == 0 ? NoExtensionLabel : key, value, ChartColorKind.Series, index));
        }

        AddOthers(legend, sorted.Skip(_seriesColors.Length).Select(t => t.Value).ToList());
        return legend;
    }

    private static void AddOthers(List<TreemapLegendItem> legend, List<long> rest)
    {
        if (rest.Count > 0)
        {
            legend.Add(new TreemapLegendItem($"Others ({rest.Count:N0})", rest.Sum(), ChartColorKind.Others, -1));
        }
    }

    private static string ExtensionKey(FileNode file) => file.Extension.ToLowerInvariant();

    [RelayCommand]
    private void OpenNode(FileSystemNode? node) => Open(node);
}
