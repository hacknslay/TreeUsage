using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using TreeUsage.App.ViewModels;

namespace TreeUsage.App.Views;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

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
}
