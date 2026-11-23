using TreeUsage.App.Theming;

namespace TreeUsage.App.Settings;

/// <summary>User preferences persisted between sessions.</summary>
public sealed record AppSettings
{
    public AppTheme Theme { get; init; } = AppTheme.System;

    /// <summary>Pie slices smaller than this share of the total (in percent) are grouped into "Others".</summary>
    public decimal PieOthersThresholdPercent { get; init; } = ChartSettings.DefaultOthersThresholdPercent;

    /// <summary>Number of individual bars in the bar chart.</summary>
    public int BarTopCount { get; init; } = ChartSettings.DefaultBarTopCount;
}

/// <summary>Loads and saves <see cref="AppSettings"/>.</summary>
public interface ISettingsStore
{
    AppSettings Load();

    void Save(AppSettings settings);
}
