using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TreeUsage.App.Settings;
using TreeUsage.Charts.Pie;
using TreeUsage.Core.Formatting;
using TreeUsage.Core.Model;

namespace TreeUsage.App.ViewModels;

/// <summary>One slice as shown in the pie chart and its legend.</summary>
public sealed class PieSliceViewModel : IChartColored
{
    public PieSliceViewModel(PieSlice slice) => Slice = slice;

    public PieSlice Slice { get; }

    public PieSliceKind Kind => Slice.Kind;

    public int ColorIndex => Slice.ColorIndex;

    public ChartColorKind ColorKind => Slice.Kind switch
    {
        PieSliceKind.Others => ChartColorKind.Others,
        PieSliceKind.FreeSpace => ChartColorKind.FreeSpace,
        _ => ChartColorKind.Series,
    };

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
public sealed partial class PieChartViewModel : DirectoryChartViewModel
{
    private readonly ChartSettings _settings;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CenterTitle), nameof(CenterValue), nameof(CenterDetail))]
    private IReadOnlyList<PieSliceViewModel> _slices = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CenterTitle), nameof(CenterValue), nameof(CenterDetail))]
    private PieSliceViewModel? _hoveredSlice;

    public PieChartViewModel(ChartSettings settings)
    {
        _settings = settings;
        _settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ChartSettings.OthersThresholdPercent))
            {
                Refresh();
            }
        };
    }

    public string CenterTitle => HoveredSlice?.Label ?? Directory?.Name ?? "No scan yet";

    public string CenterValue => HoveredSlice?.SizeText
        ?? (Directory is null ? string.Empty : ByteSizeFormatter.Format(Metric.ValueOf(Directory) + FreeSpace));

    public string CenterDetail => HoveredSlice is { } s
        ? s.PercentText
        : Directory is null
            ? "Scan a folder to see its contents."
            : (FreeSpace > 0 ? $"{ByteSizeFormatter.Format(FreeSpace)} free" : $"{Directory.FileCount:N0} files")
              + (CanGoUp ? "  -  click to go up" : string.Empty);

    protected override void Refresh()
    {
        HoveredSlice = null;
        if (Directory is null)
        {
            Slices = [];
            return;
        }

        var items = Directory.Children.Select(c => new PieItem(c.Name, Metric.ValueOf(c), c));
        var options = new PieLayoutOptions { OthersThreshold = (double)_settings.OthersThresholdPercent / 100 };
        Slices = PieLayout.Compute(items, FreeSpace, options).Select(s => new PieSliceViewModel(s)).ToList();
    }

    [RelayCommand]
    private void OpenSlice(PieSliceViewModel? slice) => Open(slice?.Node);
}
