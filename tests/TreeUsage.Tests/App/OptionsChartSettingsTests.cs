using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using TreeUsage.App.Settings;
using TreeUsage.App.Theming;
using TreeUsage.App.ViewModels;
using TreeUsage.App.Views;

namespace TreeUsage.Tests.App;

public class OptionsChartSettingsTests
{
    private sealed class MemoryStore : ISettingsStore
    {
        public AppSettings Settings { get; set; } = new();

        public AppSettings Load() => Settings;

        public void Save(AppSettings settings) => Settings = settings;
    }

    [Fact]
    public void Threshold_change_updates_chart_settings_and_is_saved()
    {
        var store = new MemoryStore();
        var chartSettings = ChartSettings.FromAppSettings(store.Load());
        var vm = new OptionsViewModel(new ThemeService(store), chartSettings, store);
        vm.PieOthersThresholdPercent.Should().Be(2);

        vm.PieOthersThresholdPercent = 5.5m;

        chartSettings.OthersThresholdPercent.Should().Be(5.5m);
        store.Settings.PieOthersThresholdPercent.Should().Be(5.5m);
    }

    [Theory]
    [InlineData(-3, 0)]
    [InlineData(99, 20)]
    public void Threshold_is_clamped(decimal input, decimal expected)
    {
        var store = new MemoryStore();
        var chartSettings = new ChartSettings();
        var vm = new OptionsViewModel(new ThemeService(store), chartSettings, store);

        vm.PieOthersThresholdPercent = input;

        chartSettings.OthersThresholdPercent.Should().Be(expected);
        ChartSettings.FromAppSettings(new AppSettings { PieOthersThresholdPercent = input })
            .OthersThresholdPercent.Should().Be(expected);
    }

    [Theory]
    [InlineData(20, 20)]
    [InlineData(1, 5)]
    [InlineData(500, 50)]
    public void Bar_count_is_clamped_applied_and_saved(decimal input, int expected)
    {
        var store = new MemoryStore();
        var chartSettings = new ChartSettings();
        var vm = new OptionsViewModel(new ThemeService(store), chartSettings, store);

        vm.BarTopCount = input;

        chartSettings.BarTopCount.Should().Be(expected);
        store.Settings.BarTopCount.Should().Be(expected);
        ChartSettings.FromAppSettings(new AppSettings { BarTopCount = (int)input }).BarTopCount.Should().Be(expected);
    }

    [AvaloniaFact]
    public void Options_window_binds_threshold_box()
    {
        var store = new MemoryStore();
        var vm = new OptionsViewModel(new ThemeService(store), new ChartSettings(), store);
        var window = new OptionsWindow { DataContext = vm };
        window.Show();

        var box = window.FindControl<NumericUpDown>("ThresholdBox")!;
        box.Value.Should().Be(2);
        box.Value = 4;

        vm.PieOthersThresholdPercent.Should().Be(4);
        store.Settings.PieOthersThresholdPercent.Should().Be(4);
        window.Close();
    }
}
