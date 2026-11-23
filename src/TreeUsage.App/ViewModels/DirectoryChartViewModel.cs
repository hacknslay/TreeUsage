using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TreeUsage.Core.Model;

namespace TreeUsage.App.ViewModels;

/// <summary>How a chart element is colored.</summary>
public enum ChartColorKind
{
    /// <summary>Categorical color by <see cref="IChartColored.ColorIndex"/>.</summary>
    Series,
    Others,
    FreeSpace,
}

/// <summary>A chart element (slice, bar, legend entry) with a theme color.</summary>
public interface IChartColored
{
    ChartColorKind ColorKind { get; }

    int ColorIndex { get; }
}

/// <summary>Base of all charts that show the contents of one directory and support drilldown.</summary>
public abstract partial class DirectoryChartViewModel : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGoUp))]
    private DirectoryNode? _directory;

    /// <summary>Raised when the user opens a folder or goes up.</summary>
    public event EventHandler<DirectoryNode>? NavigationRequested;

    public bool CanGoUp => Directory?.Parent is not null;

    protected SizeMetric Metric { get; private set; } = SizeMetric.Allocated;

    /// <summary>Free space of the volume (only set for volume roots).</summary>
    protected long FreeSpace { get; private set; }

    /// <summary>Shows the contents of <paramref name="directory"/>.</summary>
    /// <param name="freeSpace">Free space of the volume if the directory is a volume root, otherwise 0.</param>
    public void Show(DirectoryNode? directory, SizeMetric metric, long freeSpace = 0)
    {
        Metric = metric;
        FreeSpace = Math.Max(0, freeSpace);
        Directory = directory;
        Refresh();
    }

    /// <summary>Recomputes the chart elements from <see cref="Directory"/>.</summary>
    protected abstract void Refresh();

    protected void Open(FileSystemNode? node)
    {
        if (node is DirectoryNode directory)
        {
            NavigationRequested?.Invoke(this, directory);
        }
    }

    [RelayCommand]
    private void GoUp() => Open(Directory?.Parent);
}
