using TreeUsage.App.Theming;

namespace TreeUsage.App.Settings;

/// <summary>User preferences persisted between sessions.</summary>
public sealed record AppSettings
{
    public AppTheme Theme { get; init; } = AppTheme.System;
}

/// <summary>Loads and saves <see cref="AppSettings"/>.</summary>
public interface ISettingsStore
{
    AppSettings Load();

    void Save(AppSettings settings);
}
