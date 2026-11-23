namespace TreeUsage.App.Theming;

/// <summary>Maps the stored theme choice to a concrete theme.</summary>
public static class ThemeResolver
{
    /// <summary>Theme used when the system is in dark mode (also the application default).</summary>
    public const AppTheme DefaultDark = AppTheme.GraphiteEmerald;

    /// <summary>Theme used when the system is in light mode.</summary>
    public const AppTheme DefaultLight = AppTheme.NordicLight;

    public static AppTheme Resolve(AppTheme selected, bool systemIsDark) => selected switch
    {
        AppTheme.System => systemIsDark ? DefaultDark : DefaultLight,
        _ when Enum.IsDefined(selected) => selected,
        _ => DefaultDark,
    };
}
