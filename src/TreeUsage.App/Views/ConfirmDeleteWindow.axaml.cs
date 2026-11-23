using Avalonia.Controls;
using Avalonia.Interactivity;

namespace TreeUsage.App.Views;

/// <summary>Confirmation for moving an item to the trash. Cancel is the default (Enter/Escape).</summary>
public partial class ConfirmDeleteWindow : Window
{
    public ConfirmDeleteWindow() => InitializeComponent();

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(false);

    private void OnConfirmClick(object? sender, RoutedEventArgs e) => Close(true);
}
