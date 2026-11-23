using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TreeUsage.App.Settings;
using TreeUsage.Charts.Pie;
using TreeUsage.Core.Formatting;
using TreeUsage.Core.Model;

namespace TreeUsage.App.ViewModels;

/// <summary>One slice as shown in the pie chart and its legend.</summary>
public sealed class PieSliceViewModel
{
    public PieSliceViewModel(PieSlice slice) => Slice = slice;

    public PieSlice Slice { get; }

    public PieSliceKind Kind => Slice.Kind;

    public int ColorIndex => Slice.ColorIndex;

    public FileSystemNode? Node => Slice.Tag as FileSystemNode;

    public bool IsDirectory => Node is DirectoryNode;

    /// <summary>Only folders can be drilled into.</summary>
    public bool CanDrillDown => Node is DirectoryNode;

    public string Label => Slice.Kind == PieSliceKind.Others
        ? $"{PieLayout.OthersLabel} ({Slice.Members.Count:N0})"
        : Slice.Label;

    public string SizeText => ByteSizeFormatter.Format(Slice.Value);

    public string PercentText => (Slice.Fraction * 100).ToString("F1", CultureInfo.CurrentCulture) + " %";

    public string ToolTip => Slice.Kind switch
    {
        PieSliceKind.Others => $"{Slice.Members.Count:N0} small items: " +
            string.Join(", ", Slice.Members.Take(8).Select(m => m.Label)) + (Slice.Members.Count > 8 ? ", ..." : string.Empty),
        PieSliceKind.FreeSpace => "Free space on the volume",
        _ => CanDrillDown ? $"{Node!.FullPath}\nClick to open" : Node?.FullPath ?? Label,
    };
}

/// <summary>Pie chart of the children of one directory, with drilldown.</summary>
public sealed partial class PieChartViewModel : ViewModelBase
{
    private readonly ChartSettings _settings;
    private SizeMetric _metric = SizeMetric.Allocated;
    private long _freeSpace;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CenterTitle), nameof(CenterValue), nameof(CenterDetail))]
    private IReadOnlyList<PieSliceViewModel> _slices = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CenterTitle), nameof(CenterValue), nameof(CenterDetail))]
    private PieSliceViewModel? _hoveredSlice;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CenterTitle), nameof(CenterValue), nameof(CenterDetail), nameof(CanGoUp))]
    private DirectoryNode? _directory;

    public PieChartViewModel(ChartSettings settings)
    {
        _settings = settings;
        _settings.PropertyChanged += (_, _) => Refresh();
    }

    /// <summary>Raised when the user clicks a folder slice or the center (to go up).</summary>
    public event EventHandler<DirectoryNode>? NavigationRequested;

    public bool CanGoUp => Directory?.Parent is not null;

    public string CenterTitle => HoveredSlice?.Label ?? Directory?.Name ?? "No scan yet";

    public string CenterValue => HoveredSlice?.SizeText
        ?? (Directory is null ? string.Empty : ByteSizeFormatter.Format(_metric.ValueOf(Directory) + _freeSpace));

    public string CenterDetail => HoveredSlice is { } s
        ? s.PercentText
        : Directory is null
            ? "Scan a folder to see its contents."
            : (_freeSpace > 0 ? $"{ByteSizeFormatter.Format(_freeSpace)} free" : $"{Directory.FileCount:N0} files")
              + (CanGoUp ? "  -  click to go up" : string.Empty);

    /// <summary>Shows the contents of <paramref name="directory"/>.</summary>
    /// <param name="freeSpace">Free space to show as own slice (only for volume roots), otherwise 0.</param>
    public void Show(DirectoryNode? directory, SizeMetric metric, long freeSpace = 0)
    {
        _metric = metric;
        _freeSpace = Math.Max(0, freeSpace);
        HoveredSlice = null;
        Directory = directory;
        Refresh();
    }

    private void Refresh()
    {
        if (Directory is null)
        {
            Slices = [];
            return;
        }

        var items = Directory.Children.Select(c => new PieItem(c.Name, _metric.ValueOf(c), c));
        var options = new PieLayoutOptions { OthersThreshold = (double)_settings.OthersThresholdPercent / 100 };
        HoveredSlice = null;
        Slices = PieLayout.Compute(items, _freeSpace, options).Select(s => new PieSliceViewModel(s)).ToList();
    }

    [RelayCommand]
    private void OpenSlice(PieSliceViewModel? slice)
    {
        if (slice?.Node is DirectoryNode directory)
        {
            NavigationRequested?.Invoke(this, directory);
        }
    }

    [RelayCommand]
    private void GoUp()
    {
        if (Directory?.Parent is { } parent)
        {
            NavigationRequested?.Invoke(this, parent);
        }
    }
}
