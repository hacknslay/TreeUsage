using CommunityToolkit.Mvvm.ComponentModel;
using TreeUsage.Core.Model;

namespace TreeUsage.App.ViewModels.Tabs;

/// <summary>Which tab is shown on the right side.</summary>
public enum InfoTab
{
    Chart,
    Details,
    Extensions,
    Age,
    TopFiles,
    History,
}

/// <summary>
/// Base of the analysis tabs. Results are computed in the background, only while the tab is visible,
/// and a new folder cancels a running computation.
/// </summary>
public abstract partial class AnalysisTabViewModel<TResult> : ViewModelBase
    where TResult : class
{
    private CancellationTokenSource? _cts;
    private bool _dirty = true;

    [ObservableProperty]
    private bool _isActive;

    [ObservableProperty]
    private bool _isBusy;

    public DirectoryNode? Directory { get; private set; }

    public SizeMetric Metric { get; private set; } = SizeMetric.Allocated;

    /// <summary>The last started computation (completed task if nothing runs). Used by tests.</summary>
    public Task Completion { get; private set; } = Task.CompletedTask;

    /// <summary>Raised when the user opens an entry (e.g. double click in a table).</summary>
    public event EventHandler<FileSystemNode>? NavigationRequested;

    /// <summary>Sets the folder to analyze; computed now if the tab is visible, otherwise when it becomes visible.</summary>
    public void Show(DirectoryNode? directory, SizeMetric metric)
    {
        if (ReferenceEquals(directory, Directory) && metric == Metric && !_dirty)
        {
            return;
        }

        Directory = directory;
        Metric = metric;
        _dirty = true;
        if (IsActive)
        {
            Completion = RefreshAsync();
        }
    }

    /// <summary>Forces a recomputation (e.g. after items were deleted).</summary>
    public void Invalidate()
    {
        _dirty = true;
        if (IsActive)
        {
            Completion = RefreshAsync();
        }
    }

    public void Open(FileSystemNode? node)
    {
        if (node is not null)
        {
            NavigationRequested?.Invoke(this, node);
        }
    }

    partial void OnIsActiveChanged(bool value)
    {
        if (value && _dirty)
        {
            Completion = RefreshAsync();
        }
    }

    /// <summary>Computes the result; runs on a background thread.</summary>
    protected abstract TResult Compute(DirectoryNode directory, SizeMetric metric, CancellationToken cancellationToken);

    /// <summary>Shows the result (UI thread); null clears the tab.</summary>
    protected abstract void Apply(TResult? result);

    private async Task RefreshAsync()
    {
        _cts?.Cancel();
        var cts = new CancellationTokenSource();
        _cts = cts;
        _dirty = false;
        var directory = Directory;
        var metric = Metric;
        if (directory is null)
        {
            Apply(null);
            return;
        }

        IsBusy = true;
        try
        {
            var result = await Task.Run(() => Compute(directory, metric, cts.Token), cts.Token);
            if (!cts.IsCancellationRequested)
            {
                Apply(result);
            }
        }
        catch (OperationCanceledException)
        {
            // A newer folder was selected.
        }
        catch (InvalidOperationException)
        {
            // The tree changed while it was enumerated (an item was deleted); compute again next time.
            _dirty = true;
        }
        finally
        {
            if (ReferenceEquals(_cts, cts))
            {
                IsBusy = false;
            }
        }
    }
}
