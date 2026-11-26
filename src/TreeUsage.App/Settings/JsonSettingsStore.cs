using System.IO.Abstractions;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TreeUsage.App.Settings;

/// <summary>Stores settings as JSON, by default in the user's config folder (e.g. ~/.config/TreeUsage/settings.json).</summary>
public sealed class JsonSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly IFileSystem _fileSystem;

    public JsonSettingsStore(IFileSystem fileSystem)
        : this(fileSystem, DefaultPath(fileSystem))
    {
    }

    public JsonSettingsStore(IFileSystem fileSystem, string filePath)
    {
        _fileSystem = fileSystem;
        FilePath = filePath;
    }

    public string FilePath { get; }

    public static string DefaultPath(IFileSystem fileSystem) => fileSystem.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TreeUsage", "settings.json");

    /// <summary>Returns the stored settings, or defaults if the file is missing or unreadable.</summary>
    public AppSettings Load()
    {
        try
        {
            if (!_fileSystem.File.Exists(FilePath))
            {
                return new AppSettings();
            }

            var settings = JsonSerializer.Deserialize<AppSettings>(_fileSystem.File.ReadAllText(FilePath), JsonOptions);
            return settings ?? new AppSettings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            Diagnostics.FileLog.Current.Warning($"Settings could not be read from '{FilePath}', using defaults.", e);
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        try
        {
            var directory = _fileSystem.Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                _fileSystem.Directory.CreateDirectory(directory);
            }

            _fileSystem.File.WriteAllText(FilePath, JsonSerializer.Serialize(settings, JsonOptions));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Settings are a convenience; failing to save must not break the app.
            Diagnostics.FileLog.Current.Warning($"Settings could not be saved to '{FilePath}'.", e);
        }
    }
}
