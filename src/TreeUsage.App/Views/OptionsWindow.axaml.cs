using Avalonia.Controls;
using Avalonia.Interactivity;

namespace TreeUsage.App.Views;

public partial class OptionsWindow : Window
{
    public OptionsWindow() => InitializeComponent();

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
