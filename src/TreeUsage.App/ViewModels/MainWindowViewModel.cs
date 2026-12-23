using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TreeUsage.App.Diagnostics;
using TreeUsage.App.Navigation;
using TreeUsage.App.Settings;
using TreeUsage.App.ViewModels.Tabs;
using TreeUsage.Core.Deletion;
using TreeUsage.Data.History;
using TreeUsage.Core.Drives;
using TreeUsage.Core.Formatting;
using TreeUsage.Core.Model;
using TreeUsage.Core.Paths;
using TreeUsage.Core.Scanning;

namespace TreeUsage.App.ViewModels;

public sealed partial class MainWindowViewModel : ViewModelBase
{
    private readonly IDiskScanner _scanner;
    private readonly IDriveProvider _driveProvider;
    private readonly ScanOptions _scanOptions;
    private readonly ScanSettings? _scanSettings;
    private readonly ISettingsStore? _store;
    private readonly DeletionServices? _deletion;
    private readonly IHistoryRepository? _history;
    private readonly HistorySettings _historySettings;
    private bool _restoringView;
    private bool _keepTabScope;
    private readonly NavigationHistory<DirectoryNode> _navigation = new();
    private bool _navigatingHistory;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    private string _path;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    private bool _isScanning;

    [ObservableProperty]
    private string _statusText = "Ready";

    [ObservableProperty]
    private DriveViewModel? _selectedDrive;

    [ObservableProperty]
    private ScanResult? _lastResult;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPieView), nameof(IsBarView), nameof(IsTreemapView))]
    private ChartView _chartView = ChartView.Pie;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedTabIndex))]
    private InfoTab _selectedTab = InfoTab.Chart;

    public MainWindowViewModel(
        IDiskScanner scanner,
        IDriveProvider driveProvider,
        ScanOptions scanOptions,
        ChartSettings? chartSettings = null,
        ScanSettings? scanSettings = null,
        ISettingsStore? store = null,
        DeletionServices? deletion = null,
        IHistoryRepository? history = null,
        HistorySettings? historySettings = null)
    {
        _deletion = deletion;
        _history = history;
        _historySettings = historySettings ?? new HistorySettings();
        History = new HistoryTabViewModel(history);
        History.NavigationRequested += (_, relativePath) => OpenHistoryFolder(relativePath);
        _scanner = scanner;
        _driveProvider = driveProvider;
        _scanOptions = scanOptions;
        _scanSettings = scanSettings;
        _store = store;
        _path = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        chartSettings ??= new ChartSettings();
        Pie = new PieChartViewModel(chartSettings);
        Bar = new BarChartViewModel(chartSettings);
        Pie.NavigationRequested += (_, directory) => Tree.SelectNode(directory);
        Bar.NavigationRequested += (_, directory) => Tree.SelectNode(directory);
        Treemap.NavigationRequested += (_, directory) => Tree.SelectNode(directory);
        Details.NavigationRequested += (_, node) => Tree.SelectNode(node);
        TopFiles.NavigationRequested += (_, node) => SelectKeepingTabScope(node);
        Tree.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DirectoryTreeViewModel.SelectedRow))
            {
                SyncPathWithSelection();
                UpdateCharts();
                DeleteCommand.NotifyCanExecuteChanged();
            }
        };
        RefreshDrives();
        RestoreView();
        Treemap.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TreemapViewModel.ColorMode))
            {
                SaveView();
            }
        };
    }

    /// <summary>The options used for the next scan (defaults plus user settings).</summary>
    public ScanOptions EffectiveScanOptions => _scanSettings?.Apply(_scanOptions) ?? _scanOptions;

    private void RestoreView()
    {
        if (_store is null)
        {
            return;
        }

        var settings = _store.Load();
        _restoringView = true;
        try
        {
            ChartView = settings.ChartView;
            UseAllocatedSize = settings.UseAllocatedSize;
            Treemap.ColorMode = settings.TreemapColorMode;
            SelectedTab = settings.SelectedTab;
            Tree.Columns.Apply(settings.TreeColumnWidths);
        }
        finally
        {
            _restoringView = false;
        }
    }

    private void SaveView()
    {
        if (_store is null || _restoringView)
        {
            return;
        }

        var current = _store.Load();
        var updated = current with
        {
            ChartView = ChartView,
            UseAllocatedSize = UseAllocatedSize,
            TreemapColorMode = Treemap.ColorMode,
            TreeColumnWidths = Tree.Columns.Widths.ToList(),
            SelectedTab = SelectedTab,
        };
        if (!updated.Equals(current))
        {
            _store.Save(updated);
        }
    }

    partial void OnChartViewChanged(ChartView value) => SaveView();

    /// <summary>Stores the tree column widths (called when the user finished resizing a column).</summary>
    public void SaveColumnWidths() => SaveView();

    public PieChartViewModel Pie { get; }

    public BarChartViewModel Bar { get; }

    public TreemapViewModel Treemap { get; } = new();

    public DetailsTabViewModel Details { get; } = new();

    public ExtensionsTabViewModel Extensions { get; } = new();

    public AgeTabViewModel Age { get; } = new();

    public TopFilesTabViewModel TopFiles { get; } = new();

    public HistoryTabViewModel History { get; }

    /// <summary>The last background save to the history (used by tests).</summary>
    public Task HistorySave { get; private set; } = Task.CompletedTask;

    /// <summary>Index for the TabControl (order of <see cref="InfoTab"/>).</summary>
    public int SelectedTabIndex
    {
        get => (int)SelectedTab;
        set
        {
            if (Enum.IsDefined(typeof(InfoTab), value))
            {
                SelectedTab = (InfoTab)value;
            }
        }
    }

    partial void OnSelectedTabChanged(InfoTab value)
    {
        Details.IsActive = value == InfoTab.Details;
        Extensions.IsActive = value == InfoTab.Extensions;
        Age.IsActive = value == InfoTab.Age;
        TopFiles.IsActive = value == InfoTab.TopFiles;
        History.IsActive = value == InfoTab.History;
        SaveView();
    }

    /// <summary>Opens a folder of the history comparison in the tree, if it exists in the current scan.</summary>
    private void OpenHistoryFolder(string relativePath)
    {
        if (Tree.Root is not { } root || History.SelectedRoot is not { } historyRoot
            || !string.Equals(SqliteHistoryRepository.NormalizeRoot(root.FullPath), historyRoot,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
        {
            StatusText = "Scan this path to open folders from its history.";
            return;
        }

        DirectoryNode? node = root;
        foreach (var name in relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            node = node?.Directories.FirstOrDefault(d => d.Name == name);
        }

        if (node is null)
        {
            StatusText = $"\"{relativePath}\" does not exist in the current scan.";
            return;
        }

        Tree.SelectNode(node);
    }

    /// <summary>Saves the scan to the history in the background and deletes old scans of the path.</summary>
    private async Task SaveToHistoryAsync(ScanResult result)
    {
        if (_history is not { } history || !_historySettings.SaveEveryScan)
        {
            return;
        }

        var keep = _historySettings.KeepPerRoot;
        try
        {
            await Task.Run(() =>
            {
                history.Save(result);
                history.Prune(result.Root.FullPath, keep);
            });
            History.Invalidate();
        }
        catch (Exception ex) when (ex is Microsoft.Data.Sqlite.SqliteException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            FileLog.Current.Warning("The scan could not be saved to the history.", ex);
            StatusText += $"  -  not saved to the history: {ex.Message}";
        }
    }

    /// <summary>Selects <paramref name="node"/> in the tree without changing the folder the tabs analyze.</summary>
    private void SelectKeepingTabScope(FileSystemNode node)
    {
        _keepTabScope = true;
        try
        {
            Tree.SelectNode(node);
        }
        finally
        {
            _keepTabScope = false;
        }
    }

    public bool IsTreemapView
    {
        get => ChartView == ChartView.Treemap;
        set
        {
            if (value)
            {
                ChartView = ChartView.Treemap;
            }
        }
    }

    public bool IsPieView
    {
        get => ChartView == ChartView.Pie;
        set
        {
            if (value)
            {
                ChartView = ChartView.Pie;
            }
        }
    }

    public bool IsBarView
    {
        get => ChartView == ChartView.Bar;
        set
        {
            if (value)
            {
                ChartView = ChartView.Bar;
            }
        }
    }

    public bool CanGoUp => ChartDirectory?.Parent is not null;

    public string Title { get; } = "TreeUsage";

    public DirectoryTreeViewModel Tree { get; } = new();

    public ObservableCollection<DriveViewModel> Drives { get; } = [];

    public bool UseAllocatedSize
    {
        get => Tree.Metric == SizeMetric.Allocated;
        set
        {
            var metric = value ? SizeMetric.Allocated : SizeMetric.Size;
            if (Tree.Metric != metric)
            {
                Tree.Metric = metric;
                OnPropertyChanged();
                UpdateCharts();
                SaveView();
            }
        }
    }

    /// <summary>The directory shown in the charts: the selected folder or the folder of the selected file.</summary>
    public DirectoryNode? ChartDirectory => Tree.SelectedRow?.Node switch
    {
        DirectoryNode d => d,
        FileNode f => f.Parent,
        _ => null,
    };

    private void UpdateCharts()
    {
        var directory = ChartDirectory;
        var freeSpace = directory is null ? 0 : FreeSpaceOf(directory);
        Pie.Show(directory, Tree.Metric, freeSpace);
        Bar.Show(directory, Tree.Metric, freeSpace);
        Treemap.Show(directory, Tree.Metric);
        History.Show(Tree.Root?.FullPath, Tree.Metric);
        if (!_keepTabScope)
        {
            Details.Show(directory, Tree.Metric);
            Extensions.Show(directory, Tree.Metric);
            Age.Show(directory, Tree.Metric);
            TopFiles.Show(directory, Tree.Metric);
        }
        if (directory is not null && !_navigatingHistory)
        {
            _navigation.Visit(directory);
        }

        OnPropertyChanged(nameof(CanGoUp));
        GoUpCommand.NotifyCanExecuteChanged();
        BackCommand.NotifyCanExecuteChanged();
        ForwardCommand.NotifyCanExecuteChanged();
    }

    public bool CanGoBack => _navigation.CanGoBack;

    public bool CanGoForward => _navigation.CanGoForward;

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Back() => NavigateHistory(_navigation.GoBack(IsInCurrentTree));

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private void Forward() => NavigateHistory(_navigation.GoForward(IsInCurrentTree));

    private void NavigateHistory(DirectoryNode? target)
    {
        if (target is null)
        {
            BackCommand.NotifyCanExecuteChanged();
            ForwardCommand.NotifyCanExecuteChanged();
            return;
        }

        _navigatingHistory = true;
        try
        {
            Tree.SelectNode(target);
        }
        finally
        {
            _navigatingHistory = false;
        }

        BackCommand.NotifyCanExecuteChanged();
        ForwardCommand.NotifyCanExecuteChanged();
    }

    public bool CanDelete => _deletion is not null && !IsScanning && Tree.SelectedRow is not null;

    /// <summary>Moves the selected file or folder to the trash after checks and confirmation.</summary>
    [RelayCommand(CanExecute = nameof(CanDelete))]
    private async Task DeleteAsync()
    {
        if (_deletion is null || Tree.SelectedRow?.Node is not { } node)
        {
            return;
        }

        var reason = DeletionGuard.Check(node.FullPath, Tree.Root?.FullPath, _deletion.ProtectedPaths);
        if (reason is not null)
        {
            StatusText = $"Cannot move \"{node.Name}\" to the trash: {reason}";
            return;
        }

        var request = node is DirectoryNode d
            ? new DeleteRequest(d.FullPath, d.Name, true, Tree.Metric.ValueOf(d), d.FileCount, d.FolderCount)
            : new DeleteRequest(node.FullPath, node.Name, false, Tree.Metric.ValueOf(node), 1, 0);
        if (!await _deletion.Confirmation.ConfirmAsync(request))
        {
            StatusText = "Nothing was deleted.";
            return;
        }

        var result = await Task.Run(() => _deletion.Trash.MoveToTrash(request.Path));
        if (!result.Success)
        {
            FileLog.Current.Warning($"Moving '{request.Path}' to the trash failed: {result.Error}");
            StatusText = $"Could not move \"{request.Name}\" to the trash: {result.Error}";
            return;
        }

        // Select the row above the deleted one (its parent if it was the first child).
        var index = Tree.SelectedRow is { } selected ? Tree.Rows.IndexOf(selected) : -1;
        var parent = node.Parent;
        FileSystemNode? next = index > 0 ? Tree.Rows[index - 1].Node : parent;
        parent?.RemoveChild(node);
        Tree.Refresh(next);
        UpdateCharts();
        Details.Invalidate();
        Extensions.Invalidate();
        Age.Invalidate();
        TopFiles.Invalidate();
        StatusText = $"Moved \"{request.Name}\" ({request.SizeText}) to the trash.";
    }

    /// <summary>True if <paramref name="node"/> still belongs to the loaded scan (not deleted, not from an older scan).</summary>
    private bool IsInCurrentTree(FileSystemNode node)
    {
        var current = node;
        while (current.Parent is { } parent)
        {
            if (parent is DirectoryNode d && !d.Directories.Contains(current) && !d.Files.Contains(current))
            {
                return false;
            }

            current = parent;
        }

        return ReferenceEquals(current, Tree.Root);
    }

    [RelayCommand(CanExecute = nameof(CanGoUp))]
    private void GoUp()
    {
        if (ChartDirectory?.Parent is { } parent)
        {
            Tree.SelectNode(parent);
        }
    }

    /// <summary>Free space of the volume if <paramref name="directory"/> is the root of a known drive, else 0.</summary>
    private long FreeSpaceOf(DirectoryNode directory)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var path = TrimSeparators(directory.FullPath);
        return Drives.FirstOrDefault(d => string.Equals(TrimSeparators(d.RootPath), path, comparison))?.Model.FreeSpace ?? 0;
    }

    private static string TrimSeparators(string path)
    {
        var trimmed = path.TrimEnd('/', '\\');
        return trimmed.Length == 0 ? path : trimmed;
    }

    /// <summary>Shows the selected folder (or the folder of the selected file) in the path bar.</summary>
    private void SyncPathWithSelection()
    {
        if (IsScanning)
        {
            return;
        }

        if (ChartDirectory is { } directory)
        {
            Path = directory.FullPath;
        }
    }

    partial void OnSelectedDriveChanged(DriveViewModel? value)
    {
        if (value is not null)
        {
            Path = value.RootPath;
        }
    }

    [RelayCommand]
    private void RefreshDrives()
    {
        ApplyDrives(_driveProvider.GetDrives());

        // The charts show the free space of the drive.
        if (ChartDirectory is { } directory)
        {
            var freeSpace = FreeSpaceOf(directory);
            Pie.Show(directory, Tree.Metric, freeSpace);
            Bar.Show(directory, Tree.Metric, freeSpace);
        }
    }

    private void ApplyDrives(IEnumerable<DriveModel> drives)
    {
        var sorted = drives.OrderBy(d => d.RootPath, StringComparer.OrdinalIgnoreCase).ToList();
        if (sorted.Select(d => d.RootPath).SequenceEqual(Drives.Select(d => d.RootPath)))
        {
            for (var i = 0; i < sorted.Count; i++)
            {
                Drives[i].Update(sorted[i]);
            }

            return;
        }

        Drives.Clear();
        foreach (var drive in sorted)
        {
            Drives.Add(new DriveViewModel(drive));
        }
    }

    private bool CanScan() => !string.IsNullOrWhiteSpace(Path);

    [RelayCommand(CanExecute = nameof(CanScan), IncludeCancelCommand = true)]
    private async Task ScanAsync(CancellationToken cancellationToken)
    {
        var path = PathNormalizer.NormalizeUserInput(Path, OperatingSystem.IsWindows());
        IsScanning = true;
        StatusText = $"Scanning {path} ...";
        var progress = new Progress<ScanProgress>(p => StatusText = ($"Scanning: {p.FilesScanned:N0} files, {p.FoldersScanned:N0} folders, " +
            $"{ByteSizeFormatter.Format(p.BytesScanned)}, {p.Elapsed.TotalSeconds:F0} s  -  {p.CurrentPath}"));

        try
        {
            var result = await _scanner.ScanAsync(path, EffectiveScanOptions, progress, cancellationToken);

            // Free space may have changed since the drives were read; the charts need it with the new tree.
            ApplyDrives(await Task.Run(_driveProvider.GetDrives));
            LastResult = result;
            _navigation.Clear();
            Tree.Load(result.Root);
            StatusText = ($"{result.Root.FileCount:N0} files, {result.Root.FolderCount:N0} folders, " +
                $"{ByteSizeFormatter.Format(result.Root.Size)} (allocated {ByteSizeFormatter.Format(result.Root.Allocated)}) " +
                $"in {result.Duration.TotalSeconds:F1} s" +
                (result.ErrorCount > 0 ? $", {result.ErrorCount:N0} folders could not be read" : string.Empty));

            // Not awaited: the scan is finished; saving runs in the background.
            HistorySave = SaveToHistoryAsync(result);
        }
        catch (OperationCanceledException)
        {
            StatusText = "Scan cancelled.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            FileLog.Current.Warning($"Scan of '{path}' failed.", ex);
            StatusText = $"Scan failed: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
        }
    }
}
