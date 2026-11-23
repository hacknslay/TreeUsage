using CommunityToolkit.Mvvm.ComponentModel;
using TreeUsage.App.Settings;
using TreeUsage.App.Theming;

namespace TreeUsage.App.ViewModels;

/// <summary>One entry of the theme selector.</summary>
public sealed record ThemeOption(AppTheme Theme, string DisplayName, string Description);

/// <summary>Backs the options dialog. Changes are applied and saved immediately.</summary>
public sealed partial class OptionsViewModel : ViewModelBase
{
    private readonly ThemeService _themeService;
    private readonly ISettingsStore? _store;

    [ObservableProperty]
    private ThemeOption _selectedTheme;

    [ObservableProperty]
    private decimal? _pieOthersThresholdPercent;

    [ObservableProperty]
    private decimal? _barTopCount;

    public OptionsViewModel(ThemeService themeService, ChartSettings? chartSettings = null, ISettingsStore? store = null)
    {
        _themeService = themeService;
        _store = store;
        ChartSettings = chartSettings ?? new ChartSettings();
        _pieOthersThresholdPercent = ChartSettings.OthersThresholdPercent;
        _barTopCount = ChartSettings.BarTopCount;
        Themes =
        [
            new ThemeOption(
                AppTheme.System,
                "Automatic (system)",
                $"Follows the system: {ThemePalettes.Get(ThemeResolver.DefaultDark).DisplayName} in dark mode, {ThemePalettes.Get(ThemeResolver.DefaultLight).DisplayName} in light mode."),
            .. ThemePalettes.All.Select(p => new ThemeOption(p.Id, p.DisplayName, p.IsDark ? "Dark theme" : "Light theme")),
        ];
        _selectedTheme = Themes.First(t => t.Theme == themeService.SelectedTheme);
    }

    public IReadOnlyList<ThemeOption> Themes { get; }

    public ChartSettings ChartSettings { get; }

    partial void OnPieOthersThresholdPercentChanged(decimal? value)
    {
        var percent = ChartSettings.Clamp(value ?? ChartSettings.DefaultOthersThresholdPercent);
        if (percent == ChartSettings.OthersThresholdPercent)
        {
            return;
        }

        ChartSettings.OthersThresholdPercent = percent;
        _store?.Save(_store.Load() with { PieOthersThresholdPercent = percent });
    }

    partial void OnBarTopCountChanged(decimal? value)
    {
        var count = ChartSettings.ClampBarTopCount((int)Math.Round(value ?? ChartSettings.DefaultBarTopCount));
        if (count == ChartSettings.BarTopCount)
        {
            return;
        }

        ChartSettings.BarTopCount = count;
        _store?.Save(_store.Load() with { BarTopCount = count });
    }

    partial void OnSelectedThemeChanged(ThemeOption value) => _themeService.SetTheme(value.Theme);
}
