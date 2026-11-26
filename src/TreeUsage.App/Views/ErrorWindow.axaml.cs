using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;

namespace TreeUsage.App.Views;

/// <summary>Reports an unexpected error (area F). Continue keeps the app running, Quit ends it.</summary>
public partial class ErrorWindow : Window
{
    public ErrorWindow()
        : this(new InvalidOperationException("Example error"), "treeusage.log")
    {
    }

    public ErrorWindow(Exception exception, string logPath)
    {
        InitializeComponent();
        ErrorMessageText.Text = $"{exception.GetType().Name}: {exception.Message}";
        LogPathText.Text = logPath;
    }

    /// <summary>True if the user chose Quit.</summary>
    public bool QuitRequested { get; private set; }

    /// <summary>Shows the dialog over the main window (or on its own if there is none yet).</summary>
    public static void ShowFor(Exception exception, string logPath, Action closed)
    {
        var window = new ErrorWindow(exception, logPath);
        window.Closed += (_, _) =>
        {
            closed();
            if (window.QuitRequested
                && Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.Shutdown(1);
            }
        };

        var owner = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        if (owner is { IsVisible: true })
        {
            _ = window.ShowDialog(owner);
        }
        else
        {
            window.Show();
        }
    }

    private void OnContinueClick(object? sender, RoutedEventArgs e) => Close();

    private void OnQuitClick(object? sender, RoutedEventArgs e)
    {
        QuitRequested = true;
        Close();
    }
}
