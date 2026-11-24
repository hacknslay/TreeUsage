using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace TreeUsage.App.Diagnostics;

/// <summary>
/// Catches exceptions nobody else handled. Errors on the UI thread are logged and reported in a dialog,
/// and the app keeps running (a disk usage viewer holds no unsaved data, so continuing is safe and
/// better than vanishing). Exceptions on other threads cannot be recovered; they are logged before the
/// process ends. Unobserved task exceptions are logged and marked as observed.
/// </summary>
public sealed class CrashHandler
{
    /// <summary>At most this many dialogs within <see cref="DialogWindow"/>; further errors are only logged.</summary>
    internal const int MaxDialogsPerWindow = 3;

    internal static readonly TimeSpan DialogWindow = TimeSpan.FromSeconds(30);

    private readonly FileLog _log;
    private readonly Action<Exception> _showDialog;
    private readonly Func<DateTime> _clock;
    private readonly Queue<DateTime> _recentDialogs = new();
    private bool _dialogOpen;

    public CrashHandler(FileLog log, Action<Exception> showDialog, Func<DateTime>? clock = null)
    {
        _log = log;
        _showDialog = showDialog;
        _clock = clock ?? (() => DateTime.UtcNow);
    }

    /// <summary>Handler of the running application (null in tests and the designer).</summary>
    public static CrashHandler? Current { get; set; }

    public static string VersionText =>
        typeof(CrashHandler).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            .Split('+')[0]
        ?? "unknown";

    /// <summary>Logs the start of the application with version and environment.</summary>
    public void LogStartup() => _log.Info(
        $"TreeUsage {VersionText} started on {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture}), " +
        $".NET {Environment.Version}");

    /// <summary>Hooks the process wide handlers (call once, before the UI starts).</summary>
    public void InstallProcessHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            _log.Fatal("Unhandled exception, the application terminates.", e.ExceptionObject as Exception);

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            _log.Error("Unobserved task exception.", e.Exception);
            e.SetObserved();
        };
    }

    /// <summary>Hooks the UI thread handler (call once the dispatcher exists). Dispose to unhook.</summary>
    public IDisposable InstallDispatcherHandler(Dispatcher dispatcher)
    {
        void OnUnhandled(object? sender, DispatcherUnhandledExceptionEventArgs e)
        {
            HandleUiException(e.Exception);
            e.Handled = true;
        }

        dispatcher.UnhandledException += OnUnhandled;
        return new Unhook(() => dispatcher.UnhandledException -= OnUnhandled);
    }

    /// <summary>Logs the exception and shows the error dialog unless one is open or too many were shown.</summary>
    /// <returns>True if the dialog is shown.</returns>
    internal bool HandleUiException(Exception exception)
    {
        _log.Error("Unhandled exception on the UI thread.", exception);
        if (_dialogOpen || !TryReserveDialog())
        {
            return false;
        }

        _dialogOpen = true;
        try
        {
            _showDialog(exception);
        }
        catch (Exception ex)
        {
            // The dialog itself failed (e.g. no window yet); the error is logged already.
            _log.Error("The error dialog could not be shown.", ex);
            _dialogOpen = false;
            return false;
        }

        return true;
    }

    /// <summary>Called by the dialog when it is closed.</summary>
    internal void DialogClosed() => _dialogOpen = false;

    private bool TryReserveDialog()
    {
        var now = _clock();
        while (_recentDialogs.Count > 0 && now - _recentDialogs.Peek() > DialogWindow)
        {
            _recentDialogs.Dequeue();
        }

        if (_recentDialogs.Count >= MaxDialogsPerWindow)
        {
            return false;
        }

        _recentDialogs.Enqueue(now);
        return true;
    }

    private sealed class Unhook(Action action) : IDisposable
    {
        public void Dispose() => action();
    }
}
