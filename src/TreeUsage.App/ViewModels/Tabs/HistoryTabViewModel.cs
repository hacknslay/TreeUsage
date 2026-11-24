using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using TreeUsage.Core.Formatting;
using TreeUsage.Data.History;

namespace TreeUsage.App.ViewModels.Tabs;

/// <summary>One saved scan in the history list.</summary>
public sealed record HistoryScanRow(ScanSummary Scan, long Value, double Fraction) : IChartColored
{
    public DateTime Started => Scan.StartedUtc.ToLocalTime();

    public string DateText => Started.ToString("g", CultureInfo.CurrentCulture);

    public string ValueText => ByteSizeFormatter.Format(Value);

    public string FilesText => Scan.FileCount.ToString("N0", CultureInfo.CurrentCulture);

    public string DurationText => Scan.Duration.TotalSeconds.ToString("F1", CultureInfo.CurrentCulture) + " s";

    /// <summary>Text for the compare selectors.</summary>
    public string Label => $"{DateText}  -  {ValueText}";

    public ChartColorKind ColorKind => ChartColorKind.Series;

    public int ColorIndex => 0;
}

/// <summary>One folder in the comparison of two scans.</summary>
public sealed record HistoryChangeRow(string RelativePath, long? Before, long? After)
{
    public long Delta => (After ?? 0) - (Before ?? 0);

    public string Folder => RelativePath.Length == 0 ? "(scanned folder)" : RelativePath;

    public string BeforeText => Before is { } b ? ByteSizeFormatter.Format(b) : "-";

    public string AfterText => After is { } a ? ByteSizeFormatter.Format(a) : "-";

    public string DeltaText => (Delta > 0 ? "+" : Delta < 0 ? "-" : string.Empty) + ByteSizeFormatter.Format(Math.Abs(Delta));

    public double? Percent => Before is > 0 ? 100.0 * Delta / Before.Value : null;

    /// <summary>"new" / "removed" for folders that are missing (or below 1 MiB) in one of the scans.</summary>
    public string PercentText => After is null ? "removed"
        : Before is null or 0 ? "new"
        : (Percent > 0 ? "+" : string.Empty) + Percent!.Value.ToString("F1", CultureInfo.CurrentCulture) + " %";

    public bool IsGrowth => Delta > 0;

    public bool IsShrink => Delta < 0;
}

/// <summary>
/// History tab (D7): saved scans of a path and the comparison of two of them.
/// Data is loaded in the background and only while the tab is visible.
/// </summary>
public sealed partial class HistoryTabViewModel : ViewModelBase
{
    /// <summary>Changed folders shown at most (largest changes first).</summary>
    public const int MaxChanges = 500;

    private readonly IHistoryRepository? _repository;
    private bool _dirty = true;
    private bool _loading;
    private CancellationTokenSource? _compareCts;

    [ObservableProperty]
    private bool _isActive;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasScans), nameof(EmptyText))]
    private IReadOnlyList<HistoryScanRow> _scans = [];

    [ObservableProperty]
    private string? _selectedRoot;

    [ObservableProperty]
    private HistoryScanRow? _olderScan;

    [ObservableProperty]
    private HistoryScanRow? _newerScan;

    [ObservableProperty]
    private IReadOnlyList<HistoryChangeRow> _changes = [];

    [ObservableProperty]
    private string _comparisonSummary = string.Empty;

    [ObservableProperty]
    private string? _error;

    public HistoryTabViewModel(IHistoryRepository? repository) => _repository = repository;

    /// <summary>Paths that have saved scans, most recent first.</summary>
    public ObservableCollection<string> Roots { get; } = [];

    public SizeMetric Metric { get; private set; } = SizeMetric.Allocated;

    /// <summary>Path of the scan shown in the tree (preselected root).</summary>
    public string? CurrentRoot { get; private set; }

    public bool HasScans => Scans.Count > 0;

    public bool IsAvailable => _repository is not null;

    public string EmptyText => _repository is null
        ? "The history is not available."
        : "No saved scans for this path yet. Every completed scan is saved automatically (see Options).";

    /// <summary>The last started load (used by tests).</summary>
    public Task Completion { get; private set; } = Task.CompletedTask;

    /// <summary>Raised when the user opens a folder of the comparison (relative path to <see cref="SelectedRoot"/>).</summary>
    public event EventHandler<string>? NavigationRequested;

    /// <summary>Updates the current scan root and metric; reloads when visible.</summary>
    public void Show(string? currentRoot, SizeMetric metric)
    {
        var rootChanged = !string.Equals(currentRoot, CurrentRoot, StringComparison.Ordinal);
        if (!rootChanged && metric == Metric && !_dirty)
        {
            return;
        }

        CurrentRoot = currentRoot;
        Metric = metric;
        _dirty = true;
        if (rootChanged && currentRoot is not null)
        {
            SelectedRoot = null; // preselect the current root on the next load
        }

        if (IsActive)
        {
            Completion = LoadAsync();
        }
    }

    /// <summary>Reloads after a scan was saved.</summary>
    public void Invalidate()
    {
        _dirty = true;
        if (IsActive)
        {
            Completion = LoadAsync();
        }
    }

    public void Open(HistoryChangeRow? row)
    {
        if (row is not null)
        {
            NavigationRequested?.Invoke(this, row.RelativePath);
        }
    }

    partial void OnIsActiveChanged(bool value)
    {
        if (value && _dirty)
        {
            Completion = LoadAsync();
        }
    }

    partial void OnSelectedRootChanged(string? value)
    {
        if (!_loading && value is not null)
        {
            Completion = LoadScansAsync(value);
        }
    }

    partial void OnOlderScanChanged(HistoryScanRow? value)
    {
        if (!_loading)
        {
            Completion = CompareAsync();
        }
    }

    partial void OnNewerScanChanged(HistoryScanRow? value)
    {
        if (!_loading)
        {
            Completion = CompareAsync();
        }
    }

    private async Task LoadAsync()
    {
        _dirty = false;
        if (_repository is not { } repo)
        {
            return;
        }

        try
        {
            var roots = await Task.Run(repo.Roots);
            _loading = true;
            Roots.Clear();
            foreach (var root in roots)
            {
                Roots.Add(root);
            }

            var preferred = CurrentRoot is { } c ? SqliteHistoryRepository.NormalizeRoot(c) : null;
            SelectedRoot = SelectedRoot is { } s && roots.Contains(s) ? s
                : preferred is not null && roots.Contains(preferred) ? preferred
                : roots.Count > 0 ? roots[0] : null;
            _loading = false;
            await LoadScansAsync(SelectedRoot);
        }
        catch (Exception ex) when (IsDataError(ex))
        {
            Error = "The history could not be read: " + ex.Message;
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task LoadScansAsync(string? root)
    {
        if (_repository is not { } repo || root is null)
        {
            Scans = [];
            Changes = [];
            ComparisonSummary = string.Empty;
            return;
        }

        try
        {
            var scans = await Task.Run(() => repo.Scans(root));
            long Value(ScanSummary s) => Metric == SizeMetric.Allocated ? s.Allocated : s.Size;
            var max = Math.Max(1, scans.Select(Value).DefaultIfEmpty(0).Max());
            _loading = true;
            Scans = scans.Select(s => new HistoryScanRow(s, Value(s), (double)Value(s) / max)).ToList();
            NewerScan = Scans.ElementAtOrDefault(0);
            OlderScan = Scans.ElementAtOrDefault(1);
            _loading = false;
            Error = null;
            await CompareAsync();
        }
        catch (Exception ex) when (IsDataError(ex))
        {
            Error = "The history could not be read: " + ex.Message;
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task CompareAsync()
    {
        _compareCts?.Cancel();
        if (_repository is not { } repo || OlderScan is not { } older || NewerScan is not { } newer || older.Scan.Id == newer.Scan.Id)
        {
            Changes = [];
            ComparisonSummary = Scans.Count < 2 ? "Scan this path again later to compare two scans." : "Choose two different scans.";
            return;
        }

        var cts = new CancellationTokenSource();
        _compareCts = cts;
        var metric = Metric;
        try
        {
            var changes = await Task.Run(() => repo.Compare(older.Scan.Id, newer.Scan.Id), cts.Token);
            if (cts.IsCancellationRequested)
            {
                return;
            }

            var rows = changes
                .Select(c => metric == SizeMetric.Allocated
                    ? new HistoryChangeRow(c.RelativePath, c.Before?.Allocated, c.After?.Allocated)
                    : new HistoryChangeRow(c.RelativePath, c.Before?.Size, c.After?.Size))
                .Where(r => r.Delta != 0)
                .OrderByDescending(r => Math.Abs(r.Delta))
                .ThenBy(r => r.RelativePath, StringComparer.Ordinal)
                .ToList();
            Changes = rows.Take(MaxChanges).ToList();

            var total = new HistoryChangeRow(string.Empty, older.Value, newer.Value);
            var span = newer.Started - older.Started;
            var direction = span < TimeSpan.Zero ? " (the first scan is the newer one)" : string.Empty;
            ComparisonSummary = $"Total {total.DeltaText} ({total.PercentText}) from {older.DateText} to {newer.DateText}{direction}  -  "
                + (rows.Count == 0 ? "no folder changed" : $"{rows.Count:N0} folders changed"
                + (rows.Count > MaxChanges ? $", largest {MaxChanges:N0} shown" : string.Empty));
        }
        catch (OperationCanceledException)
        {
            // A newer selection replaced this comparison.
        }
        catch (Exception ex) when (IsDataError(ex))
        {
            Error = "The scans could not be compared: " + ex.Message;
        }
    }

    private static bool IsDataError(Exception ex) =>
        ex is Microsoft.Data.Sqlite.SqliteException or IOException or UnauthorizedAccessException or InvalidOperationException;
}
