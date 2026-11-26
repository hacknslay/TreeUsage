using System.Globalization;
using System.Text;

namespace TreeUsage.App.Diagnostics;

public enum LogLevel
{
    Info,
    Warning,
    Error,
    Fatal,
}

/// <summary>
/// Minimal thread-safe text log. Writing never throws: a log that cannot be written is silently skipped,
/// because logging must not become a new source of crashes. When the file exceeds <see cref="MaxBytes"/>
/// it is renamed to <c>*.1.log</c> (one old generation is kept).
/// </summary>
public sealed class FileLog
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly object _lock = new();

    public FileLog(string filePath, long maxBytes = 1024 * 1024)
    {
        FilePath = filePath;
        MaxBytes = maxBytes;
    }

    /// <summary>A log that writes nothing.</summary>
    public static FileLog Disabled { get; } = new(string.Empty);

    /// <summary>
    /// Log of the running application. <see cref="Disabled"/> until <c>Program.Main</c> sets the real log
    /// (<see cref="DefaultPath"/>), so tests never write to the user's log.
    /// </summary>
    public static FileLog Current { get; set; } = Disabled;

    public string FilePath { get; }

    public long MaxBytes { get; }

    /// <summary><c>~/.local/share/TreeUsage/logs/treeusage.log</c> or <c>%LOCALAPPDATA%\TreeUsage\logs\treeusage.log</c>.</summary>
    public static string DefaultPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TreeUsage", "logs", "treeusage.log");

    public void Info(string message) => Write(LogLevel.Info, message, null);

    public void Warning(string message, Exception? exception = null) => Write(LogLevel.Warning, message, exception);

    public void Error(string message, Exception? exception = null) => Write(LogLevel.Error, message, exception);

    public void Fatal(string message, Exception? exception = null) => Write(LogLevel.Fatal, message, exception);

    public void Write(LogLevel level, string message, Exception? exception)
    {
        if (FilePath.Length == 0)
        {
            return;
        }

        var text = Format(DateTime.Now, level, message, exception);
        lock (_lock)
        {
            try
            {
                var directory = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                RotateIfNeeded();
                File.AppendAllText(FilePath, text, Utf8NoBom);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException)
            {
                // Logging is best effort.
            }
        }
    }

    internal static string Format(DateTime time, LogLevel level, string message, Exception? exception)
    {
        var builder = new StringBuilder();
        builder.Append(time.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture))
            .Append(' ')
            .Append(level.ToString().ToUpperInvariant())
            .Append(' ')
            .Append(message)
            .AppendLine();
        if (exception is not null)
        {
            builder.AppendLine(exception.ToString());
        }

        return builder.ToString();
    }

    private void RotateIfNeeded()
    {
        var info = new FileInfo(FilePath);
        if (!info.Exists || info.Length < MaxBytes)
        {
            return;
        }

        var old = Path.ChangeExtension(FilePath, ".1.log");
        File.Move(FilePath, old, overwrite: true);
    }
}
