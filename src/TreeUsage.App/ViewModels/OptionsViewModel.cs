using CommunityToolkit.Mvvm.ComponentModel;
using TreeUsage.App.Theming;

namespace TreeUsage.App.ViewModels;

/// <summary>One entry of the theme selector.</summary>
public sealed record ThemeOption(AppTheme Theme, string DisplayName, string Description);

/// <summary>Backs the options dialog. Theme changes are applied and saved immediately.</summary>
public sealed partial class OptionsViewModel : ViewModelBase
{
    private readonly ThemeService _themeService;

    [ObservableProperty]
    private ThemeOption _selectedTheme;

    public OptionsViewModel(ThemeService themeService)
    {
        _themeService = themeService;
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

    partial void OnSelectedThemeChanged(ThemeOption value) => _themeService.SetTheme(value.Theme);
}
