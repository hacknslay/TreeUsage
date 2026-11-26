using Avalonia;
using TreeUsage.App.Diagnostics;

namespace TreeUsage.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var log = new FileLog(FileLog.DefaultPath());
        FileLog.Current = log;
        var crashHandler = new CrashHandler(
            log,
            ex => Views.ErrorWindow.ShowFor(ex, log.FilePath, () => CrashHandler.Current?.DialogClosed()));
        CrashHandler.Current = crashHandler;
        crashHandler.InstallProcessHandlers();
        crashHandler.LogStartup();

        try
        {
            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            log.Fatal("The application could not start or ended with an error.", ex);
            throw;
        }
    }

    // Also used by the visual designer.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            // Matches StartupWMClass in the .desktop file, so docks group the window with the launcher.
            .With(new X11PlatformOptions { WmClass = "treeusage" })
            .WithInterFont()
            .LogToTrace();
}
