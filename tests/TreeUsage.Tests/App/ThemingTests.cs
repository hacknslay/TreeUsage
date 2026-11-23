using System.IO.Abstractions.TestingHelpers;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using TreeUsage.App.Settings;
using TreeUsage.App.Theming;
using TreeUsage.App.ViewModels;

namespace TreeUsage.Tests.App;

public class ThemeResolverTests
{
    [Theory]
    [InlineData(true, AppTheme.GraphiteEmerald)]
    [InlineData(false, AppTheme.NordicLight)]
    public void System_choice_follows_dark_mode(bool systemIsDark, AppTheme expected) =>
        ThemeResolver.Resolve(AppTheme.System, systemIsDark).Should().Be(expected);

    [Theory]
    [InlineData(AppTheme.MidnightAzure)]
    [InlineData(AppTheme.CharcoalCopper)]
    [InlineData(AppTheme.NordicLight)]
    public void Explicit_choice_ignores_dark_mode(AppTheme theme)
    {
        ThemeResolver.Resolve(theme, systemIsDark: true).Should().Be(theme);
        ThemeResolver.Resolve(theme, systemIsDark: false).Should().Be(theme);
    }

    [Fact]
    public void Unknown_value_falls_back_to_default() =>
        ThemeResolver.Resolve((AppTheme)99, systemIsDark: false).Should().Be(AppTheme.GraphiteEmerald);
}

public class ThemePaletteTests
{
    public static TheoryData<AppTheme> Themes => new(ThemePalettes.All.Select(p => p.Id));

    [Fact]
    public void Every_concrete_theme_has_a_palette() =>
        Enum.GetValues<AppTheme>().Where(t => t != AppTheme.System)
            .Should().BeEquivalentTo(ThemePalettes.All.Select(p => p.Id));

    [Fact]
    public void Default_dark_and_light_themes_match_their_variant()
    {
        ThemePalettes.Get(ThemeResolver.DefaultDark).IsDark.Should().BeTrue();
        ThemePalettes.Get(ThemeResolver.DefaultLight).IsDark.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public void Text_meets_contrast_requirements(AppTheme theme)
    {
        var p = ThemePalettes.Get(theme);

        foreach (var surface in new[] { p.Background, p.Panel, p.PanelAlt, p.Toolbar, p.Card })
        {
            Contrast(p.TextPrimary, surface).Should().BeGreaterThanOrEqualTo(7, "primary text on {0}", surface);
            Contrast(p.TextSecondary, surface).Should().BeGreaterThanOrEqualTo(4.5, "secondary text on {0}", surface);
            Contrast(p.Warning, surface).Should().BeGreaterThanOrEqualTo(4.5, "warning text on {0}", surface);
        }

        p.ChartSeries.Should().HaveCount(ThemeResources.ChartSeriesCount);
        p.ChartSeries.Should().OnlyHaveUniqueItems();
        foreach (var color in p.ChartSeries)
        {
            Contrast(color, p.PanelAlt).Should().BeGreaterThanOrEqualTo(3, "chart color {0} on the chart panel", color);
            Contrast(color, p.Card).Should().BeGreaterThanOrEqualTo(3, "chart color {0} on cards", color);
        }

        Contrast(p.OnAccent, p.Accent).Should().BeGreaterThanOrEqualTo(4.5, "button label on accent");
        Contrast(p.SelectionText, p.Selection).Should().BeGreaterThanOrEqualTo(7, "selected row text");
        Contrast(p.TextSecondary, p.Selection).Should().BeGreaterThanOrEqualTo(3, "secondary text in a selected row");
    }

    // Builds Avalonia brushes, so it must run inside the headless Avalonia session.
    [AvaloniaTheory]
    [MemberData(nameof(Themes))]
    public void Resources_contain_all_app_brushes(AppTheme theme)
    {
        var resources = ThemeResources.Build(ThemePalettes.Get(theme));

        foreach (var key in ThemeResources.AppBrushKeys)
        {
            resources.ContainsKey(key).Should().BeTrue(key);
        }

        resources["SystemAccentColor"].Should().Be(ThemePalettes.Get(theme).Accent);
    }

    private static double Contrast(Color a, Color b)
    {
        static double Luminance(Color c)
        {
            static double Channel(byte v)
            {
                var s = v / 255.0;
                return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
            }

            return (0.2126 * Channel(c.R)) + (0.7152 * Channel(c.G)) + (0.0722 * Channel(c.B));
        }

        var (l1, l2) = (Luminance(a), Luminance(b));
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }
}

public class JsonSettingsStoreTests
{
    private const string FilePath = "/config/TreeUsage/settings.json";

    [Fact]
    public void Missing_file_returns_system_theme()
    {
        var store = new JsonSettingsStore(new MockFileSystem(), FilePath);

        store.Load().Theme.Should().Be(AppTheme.System);
    }

    [Fact]
    public void Saved_theme_is_loaded_again()
    {
        var fs = new MockFileSystem();
        new JsonSettingsStore(fs, FilePath).Save(new AppSettings { Theme = AppTheme.CharcoalCopper });

        fs.File.ReadAllText(FilePath).Should().Contain("\"CharcoalCopper\"");
        new JsonSettingsStore(fs, FilePath).Load().Theme.Should().Be(AppTheme.CharcoalCopper);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"Theme\":\"NoSuchTheme\"}")]
    public void Corrupt_file_falls_back_to_defaults(string content)
    {
        var fs = new MockFileSystem(new Dictionary<string, MockFileData> { [FilePath] = new(content) });

        new JsonSettingsStore(fs, FilePath).Load().Should().Be(new AppSettings());
    }
}

public class ThemeServiceTests
{
    private sealed class MemoryStore : ISettingsStore
    {
        public AppSettings Settings { get; set; } = new();

        public AppSettings Load() => Settings;

        public void Save(AppSettings settings) => Settings = settings;
    }

    [Fact]
    public void Default_is_system_and_resolves_to_graphite_before_attach()
    {
        var service = new ThemeService(new MemoryStore());

        service.SelectedTheme.Should().Be(AppTheme.System);
        service.ActivePalette.Should().BeSameAs(ThemePalettes.GraphiteEmerald);
    }

    [Fact]
    public void SetTheme_saves_and_activates_the_theme()
    {
        var store = new MemoryStore();
        var service = new ThemeService(store);
        var raised = 0;
        service.ActiveThemeChanged += (_, _) => raised++;

        service.SetTheme(AppTheme.MidnightAzure);

        store.Settings.Theme.Should().Be(AppTheme.MidnightAzure);
        service.ActivePalette.Should().BeSameAs(ThemePalettes.MidnightAzure);
        raised.Should().Be(1);
    }

    [Fact]
    public void OptionsViewModel_lists_system_and_all_themes_and_applies_selection()
    {
        var store = new MemoryStore { Settings = new AppSettings { Theme = AppTheme.NordicLight } };
        var service = new ThemeService(store);
        var vm = new OptionsViewModel(service);

        vm.Themes.Select(t => t.Theme).Should().Equal(
            AppTheme.System, AppTheme.GraphiteEmerald, AppTheme.MidnightAzure, AppTheme.NordicLight, AppTheme.CharcoalCopper);
        vm.SelectedTheme.Theme.Should().Be(AppTheme.NordicLight);

        vm.SelectedTheme = vm.Themes.Single(t => t.Theme == AppTheme.CharcoalCopper);

        store.Settings.Theme.Should().Be(AppTheme.CharcoalCopper);
        service.ActivePalette.Should().BeSameAs(ThemePalettes.CharcoalCopper);
    }
}
