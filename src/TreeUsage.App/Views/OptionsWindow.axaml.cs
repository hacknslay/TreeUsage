using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using TreeUsage.App.ViewModels;

namespace TreeUsage.App.Views;

public partial class OptionsWindow : Window
{
    public OptionsWindow() => InitializeComponent();

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private async void OnBrowseExcludedClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not OptionsViewModel vm)
        {
            return;
        }

        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Select folder to exclude",
            AllowMultiple = false,
        });

        if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } path)
        {
            vm.NewExcludedPath = path;
            vm.AddExcludedPathCommand.Execute(null);
        }
    }
}
