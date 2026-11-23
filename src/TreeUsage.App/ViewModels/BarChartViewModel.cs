using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TreeUsage.App.Settings;
using TreeUsage.Charts.Bar;
using TreeUsage.Core.Formatting;
using TreeUsage.Core.Model;

namespace TreeUsage.App.ViewModels;

/// <summary>One row of the bar chart.</summary>
public sealed class BarViewModel : IChartColored
{
    public BarViewModel(BarEntry entry) => Entry = entry;

    public BarEntry Entry { get; }

    public ChartColorKind ColorKind => Entry.Kind == BarKind.Others ? ChartColorKind.Others : ChartColorKind.Series;

    public int ColorIndex => Entry.ColorIndex;

    public FileSystemNode? Node => Entry.Tag as FileSystemNode;

    public bool IsDirectory => Node is DirectoryNode;

    public bool IsFile => Node is FileNode;

    public bool CanDrillDown => Node is DirectoryNode;

    public double LengthFraction => Entry.LengthFraction;

    public string Label => Entry.Kind == BarKind.Others
        ? $"{BarLayout.OthersLabel} ({Entry.Members.Count:N0})"
        : Entry.Label;

    public string SizeText => ByteSizeFormatter.Format(Entry.Value);

    public string PercentText => (Entry.ShareOfTotal * 100).ToString("F1", CultureInfo.CurrentCulture) + " %";

    public string ToolTip => Entry.Kind switch
    {
        BarKind.Others => $"{Entry.Members.Count:N0} smaller items: " +
            string.Join(", ", Entry.Members.Take(8).Select(m => m.Label)) + (Entry.Members.Count > 8 ? ", ..." : string.Empty),
        _ => CanDrillDown ? $"{Node!.FullPath}\nClick to open" : Node?.FullPath ?? Label,
    };
}

/// <summary>Horizontal bar chart of the largest entries of one directory.</summary>
public sealed partial class BarChartViewModel : DirectoryChartViewModel
{
    private readonly ChartSettings _settings;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(Subtitle))]
    private IReadOnlyList<BarViewModel> _bars = [];

    public BarChartViewModel(ChartSettings settings)
    {
        _settings = settings;
        _settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ChartSettings.BarTopCount))
            {
                Refresh();
            }
        };
    }

    public string Title => Directory?.Name ?? "No scan yet";

    public string Subtitle
    {
        get
        {
            if (Directory is null)
            {
                return "Scan a folder to see its largest entries.";
            }

            var items = Bars.Count(b => b.Entry.Kind == BarKind.Item);
            var total = Directory.Directories.Count + Directory.Files.Count;
            return $"{ByteSizeFormatter.Format(Metric.ValueOf(Directory))}  -  largest {items:N0} of {total:N0} entries";
        }
    }

    protected override void Refresh()
    {
        if (Directory is null)
        {
            Bars = [];
            return;
        }

        var items = Directory.Children.Select(c => new BarItem(c.Name, Metric.ValueOf(c), c));
        Bars = BarLayout.Compute(items, _settings.BarTopCount).Select(b => new BarViewModel(b)).ToList();
    }

    [RelayCommand]
    private void OpenBar(BarViewModel? bar) => Open(bar?.Node);
}
