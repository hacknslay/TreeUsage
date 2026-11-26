using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using TreeUsage.App.Controls;
using TreeUsage.App.ViewModels;
using TreeUsage.App.ViewModels.Tabs;

namespace TreeUsage.App.Views;

public partial class MainWindow : Window
{
    private readonly Dictionary<DataGridColumn, (DataGridLength Width, double MinWidth)> _baseColumnWidths = [];
    private double _appliedScale = 1;

    public MainWindow()
    {
        InitializeComponent();

        // Pixel widths of columns follow the user's text size (font size resources).
        ResourcesChanged += (_, _) => ApplyTextScale();
        DataContextChanged += (_, _) => ApplyTextScale(force: true);
    }

    /// <summary>Current text scale (list text size / default size).</summary>
    internal double TextScale =>
        this.TryFindResource("ListFontSize", ActualThemeVariant, out var value) && value is double size
            ? size / TreeUsage.App.Theming.FontSizes.DefaultBase
            : 1;

    /// <summary>Scales tree and table column widths to the current text size.</summary>
    internal void ApplyTextScale(bool force = false)
    {
        var scale = TextScale;
        if (ViewModel is { } vm)
        {
            vm.Tree.Columns.Scale = scale;
        }

        if (!force && Math.Abs(scale - _appliedScale) < 0.001)
        {
            return;
        }

        _appliedScale = scale;

        // Table columns only grow: their header padding and sort glyph do not shrink with the text.
        var tableScale = Math.Max(1, scale);
        foreach (var grid in new[] { DetailsGrid, ExtensionsGrid, TopFilesGrid, HistoryScansGrid, HistoryChangesGrid })
        {
            foreach (var column in grid.Columns)
            {
                if (!_baseColumnWidths.TryGetValue(column, out var original))
                {
                    original = (column.Width, column.MinWidth);
                    _baseColumnWidths[column] = original;
                }

                column.MinWidth = Math.Round(original.MinWidth * tableScale);
                if (original.Width.IsAbsolute)
                {
                    column.Width = new DataGridLength(Math.Round(original.Width.Value * tableScale));
                }
            }
        }
    }

    /// <summary>Creates the options dialog; set by the composition root.</summary>
    public Func<Window>? OptionsWindowFactory { get; init; }

    private MainWindowViewModel? ViewModel => DataContext as MainWindowViewModel;

    private async void OnOptionsClick(object? sender, RoutedEventArgs e)
    {
        if (OptionsWindowFactory is { } factory)
        {
            await factory().ShowDialog(this);
        }
    }

    private async void OnBrowseClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Select folder to scan",
            AllowMultiple = false,
        });

        if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } path)
        {
            vm.Path = path;
        }
    }

    private void OnTreeKeyDown(object? sender, KeyEventArgs e)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Right:
                vm.Tree.NavigateRight();
                e.Handled = true;
                break;
            case Key.Left:
                vm.Tree.NavigateLeft();
                e.Handled = true;
                break;
            case Key.Delete when vm.DeleteCommand.CanExecute(null):
                vm.DeleteCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Enter when vm.Tree.SelectedRow is { } row:
                vm.Tree.Toggle(row);
                e.Handled = true;
                break;
        }
    }

    private void OnTreeDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (ViewModel?.Tree is { SelectedRow: { } row } tree)
        {
            tree.Toggle(row);
        }
    }

    private void OnDriveDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (ViewModel is { SelectedDrive: not null } vm && vm.ScanCommand.CanExecute(null))
        {
            vm.ScanCommand.Execute(null);
        }
    }

    private void OnLegendPointerEntered(object? sender, PointerEventArgs e)
    {
        if (ViewModel is { } vm && sender is Control { DataContext: PieSliceViewModel slice })
        {
            vm.Pie.HoveredSlice = slice;
        }
    }

    private void OnLegendPointerExited(object? sender, PointerEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.Pie.HoveredSlice = null;
        }
    }

    /// <summary>The visible chart view (pie, bar or treemap), as rendered by the export.</summary>
    internal Control? VisibleChartView => ViewModel?.ChartView switch
    {
        ChartView.Bar => BarView,
        ChartView.Treemap => TreemapView,
        _ => PieView,
    };

    private async void OnExportClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } vm || VisibleChartView is not { } chart)
        {
            return;
        }

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export chart as PNG",
            SuggestedFileName = ChartExporter.SuggestFileName(vm.ChartDirectory?.Name, vm.ChartView, DateTime.Now),
            DefaultExtension = "png",
            FileTypeChoices = [FilePickerFileTypes.ImagePng],
            ShowOverwritePrompt = true,
        });
        if (file is null)
        {
            return;
        }

        try
        {
            await using var stream = await file.OpenWriteAsync();
            var background = this.TryFindResource("PanelAltBrush", ActualThemeVariant, out var res) ? res as Avalonia.Media.IBrush : null;
            var size = ChartExporter.ExportPng(chart, background, stream);
            vm.StatusText = $"Chart exported to {file.Name} ({size.Width} x {size.Height} px).";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Diagnostics.FileLog.Current.Warning("Chart export failed.", ex);
            vm.StatusText = $"Export failed: {ex.Message}";
        }
    }

    private void OnColumnGripDelta(object? sender, VectorEventArgs e)
    {
        // The grip sits on the left edge of its column: dragging left makes the column wider.
        if (ViewModel is { } vm && sender is Thumb { Tag: string tag } && int.TryParse(tag, out var index))
        {
            vm.Tree.Columns.Resize(index, -e.Vector.X);
        }
    }

    private void OnColumnGripCompleted(object? sender, VectorEventArgs e) => ViewModel?.SaveColumnWidths();

    private void OnDetailsDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (ViewModel is { } vm && sender is DataGrid { SelectedItem: DetailsRow row })
        {
            vm.Details.Open(row.Node);
        }
    }

    private void OnTopFilesDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (ViewModel is { } vm && sender is DataGrid { SelectedItem: TopFileRow row })
        {
            vm.TopFiles.Open(row.File);
        }
    }

    private void OnHistoryDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (ViewModel is { } vm && sender is DataGrid { SelectedItem: HistoryChangeRow row })
        {
            vm.History.Open(row);
        }
    }
}
