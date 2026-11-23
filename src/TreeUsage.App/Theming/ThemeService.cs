using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using TreeUsage.App.Settings;

namespace TreeUsage.App.Theming;

/// <summary>Applies the selected theme to the application and follows the system dark mode in <see cref="AppTheme.System"/> mode.</summary>
public sealed class ThemeService
{
    private readonly ISettingsStore _store;
    private Application? _app;
    private ResourceDictionary? _applied;

    public ThemeService(ISettingsStore store)
    {
        _store = store;
        SelectedTheme = store.Load().Theme;
        ActivePalette = ThemePalettes.Get(ThemeResolver.Resolve(SelectedTheme, systemIsDark: true));
    }

    /// <summary>The stored choice, possibly <see cref="AppTheme.System"/>.</summary>
    public AppTheme SelectedTheme { get; private set; }

    /// <summary>The concrete theme currently shown.</summary>
    public ThemePalette ActivePalette { get; private set; }

    public event EventHandler? ActiveThemeChanged;

    /// <summary>Whether the operating system currently prefers a dark color scheme.</summary>
    public bool SystemIsDark =>
        _app?.PlatformSettings?.GetColorValues().ThemeVariant == PlatformThemeVariant.Dark;

    public void Attach(Application app)
    {
        if (_app is not null)
        {
            return;
        }

        _app = app;
        if (app.PlatformSettings is { } platformSettings)
        {
            platformSettings.ColorValuesChanged += OnSystemColorsChanged;
        }

        Apply();
    }

    /// <summary>Switches to <paramref name="theme"/>, saves it and applies it immediately.</summary>
    public void SetTheme(AppTheme theme)
    {
        if (theme == SelectedTheme)
        {
            return;
        }

        SelectedTheme = theme;
        _store.Save(_store.Load() with { Theme = theme });
        Apply();
    }

    private void OnSystemColorsChanged(object? sender, PlatformColorValues e)
    {
        if (SelectedTheme == AppTheme.System)
        {
            Dispatcher.UIThread.Post(Apply);
        }
    }

    private void Apply()
    {
        var palette = ThemePalettes.Get(ThemeResolver.Resolve(SelectedTheme, SystemIsDark));
        var changed = palette != ActivePalette;
        ActivePalette = palette;

        if (_app is not null)
        {
            var resources = ThemeResources.Build(palette);
            var merged = _app.Resources.MergedDictionaries;
            if (_applied is not null)
            {
                merged.Remove(_applied);
            }

            merged.Add(resources);
            _applied = resources;
            _app.RequestedThemeVariant = palette.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
        }

        if (changed)
        {
            ActiveThemeChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
