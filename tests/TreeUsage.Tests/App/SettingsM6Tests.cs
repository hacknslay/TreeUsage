using System.IO.Abstractions.TestingHelpers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using TreeUsage.App.Settings;
using TreeUsage.App.Theming;
using TreeUsage.App.ViewModels;
using TreeUsage.App.Views;
using TreeUsage.Core.Scanning;
using XFS = System.IO.Abstractions.TestingHelpers.MockUnixSupport;

namespace TreeUsage.Tests.App;

public class SettingsM6Tests
{
    private static MainWindowViewModel CreateVm(MemorySettingsStore store, ScanSettings? scanSettings = null) =>
        new(
            new DiskScanner(TestTrees.CreateFileSystem(), new TestTrees.BlockSizeProvider(4096)),
            new TestTrees.FakeDriveProvider(),
            new ScanOptions { ExcludedPaths = ["/proc"], MaxDegreeOfParallelism = 4 },
            new ChartSettings(),
            scanSettings,
            store)
        {
            Path = TestTrees.Root,
        };

    [Fact]
    public void Scan_settings_extend_the_platform_defaults()
    {
        var settings = new ScanSettings { Parallelism = 2 };
        settings.ExcludedPaths.Add("/mnt/nas");
        settings.ExcludedPaths.Add("/proc");

        var options = settings.Apply(new ScanOptions { ExcludedPaths = ["/proc", "/sys"], MaxDegreeOfParallelism = 8 });

        options.ExcludedPaths.Should().BeEquivalentTo(["/proc", "/sys", "/mnt/nas"]);
        options.MaxDegreeOfParallelism.Should().Be(2);

        settings.Parallelism = 0;
        settings.Apply(new ScanOptions { MaxDegreeOfParallelism = 8 }).MaxDegreeOfParallelism.Should().Be(8, "0 means automatic");
    }

    [Fact]
    public async Task Excluded_folders_are_not_scanned()
    {
        var scanSettings = new ScanSettings();
        scanSettings.ExcludedPaths.Add(TestTrees.P("big"));
        var vm = CreateVm(new MemorySettingsStore(), scanSettings);

        await vm.ScanCommand.ExecuteAsync(null);

        vm.LastResult!.Root.Directories.Select(d => d.Name).Should().Equal("small");
        vm.EffectiveScanOptions.ExcludedPaths.Should().Contain(["/proc", TestTrees.P("big")]);
    }

    [Fact]
    public void View_is_saved_and_restored()
    {
        var store = new MemorySettingsStore();
        var vm = CreateVm(store);
        store.SaveCount.Should().Be(0, "restoring must not write");

        vm.IsTreemapView = true;
        vm.UseAllocatedSize = false;
        vm.Treemap.IsFileTypeColoring = true;

        store.Settings.ChartView.Should().Be(ChartView.Treemap);
        store.Settings.UseAllocatedSize.Should().BeFalse();
        store.Settings.TreemapColorMode.Should().Be(TreemapColorMode.FileType);

        var restored = CreateVm(store);
        restored.ChartView.Should().Be(ChartView.Treemap);
        restored.UseAllocatedSize.Should().BeFalse();
        restored.Tree.Metric.Should().Be(SizeMetric.Size);
        restored.Treemap.ColorMode.Should().Be(TreemapColorMode.FileType);
    }

    [Fact]
    public void Options_add_and_remove_excluded_folders()
    {
        var store = new MemorySettingsStore();
        var scanSettings = new ScanSettings();
        var vm = new OptionsViewModel(new ThemeService(store), new ChartSettings(), store, scanSettings, ["/proc", "/sys"]);
        vm.DefaultExcludedPathsText.Should().Contain("/proc").And.Contain("/sys");
        vm.AddExcludedPathCommand.CanExecute(null).Should().BeFalse();

        var folder = XFS.Path(@"C:\data\cache");
        vm.NewExcludedPath = folder + Path.DirectorySeparatorChar;
        vm.AddExcludedPathCommand.Execute(null);

        vm.ExcludedPaths.Should().Equal(folder);
        vm.NewExcludedPath.Should().BeEmpty();
        store.Settings.ExcludedPaths.Should().Equal(folder);

        vm.NewExcludedPath = folder;
        vm.AddExcludedPathCommand.Execute(null);
        vm.ExcludedPathError.Should().Contain("already");
        vm.ExcludedPaths.Should().HaveCount(1);

        vm.NewExcludedPath = "relative/path";
        vm.AddExcludedPathCommand.Execute(null);
        vm.ExcludedPathError.Should().Contain("absolute");

        vm.RemoveExcludedPathCommand.Execute(folder);
        vm.ExcludedPaths.Should().BeEmpty();
        store.Settings.ExcludedPaths.Should().BeEmpty();
        scanSettings.ExcludedPaths.Should().BeEmpty();
    }

    [Theory]
    [InlineData(4, 4)]
    [InlineData(0, 0)]
    [InlineData(99, 32)]
    [InlineData(-5, 0)]
    public void Options_parallelism_is_clamped_and_saved(decimal input, int expected)
    {
        var store = new MemorySettingsStore { Settings = new AppSettings { ScanParallelism = 7 } };
        var scanSettings = ScanSettings.FromAppSettings(store.Settings);
        var vm = new OptionsViewModel(new ThemeService(store), new ChartSettings(), store, scanSettings);

        vm.ScanParallelism = input;

        scanSettings.Parallelism.Should().Be(expected);
        store.Settings.ScanParallelism.Should().Be(expected);
    }

    [Fact]
    public void Settings_round_trip_through_json()
    {
        var fs = new MockFileSystem();
        var store = new JsonSettingsStore(fs, XFS.Path(@"C:\config\settings.json"));
        var settings = new AppSettings
        {
            ExcludedPaths = ["/mnt/nas", "/var/cache"],
            ScanParallelism = 3,
            ChartView = ChartView.Bar,
            UseAllocatedSize = false,
            TreemapColorMode = TreemapColorMode.FileType,
        };

        store.Save(settings);

        store.Load().Should().Be(settings);
        fs.File.ReadAllText(store.FilePath).Should().Contain("\"Bar\"").And.Contain("/mnt/nas");
    }

    [AvaloniaFact]
    public void Options_window_shows_scan_section()
    {
        var store = new MemorySettingsStore();
        var scanSettings = new ScanSettings();
        scanSettings.ExcludedPaths.Add("/mnt/nas_data");
        var vm = new OptionsViewModel(new ThemeService(store), new ChartSettings(), store, scanSettings, ["/proc", "/sys", "/dev", "/run"]);
        var window = new OptionsWindow { DataContext = vm };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        window.FindControl<ItemsControl>("ExcludedList")!.ItemCount.Should().Be(1);
        window.FindControl<NumericUpDown>("ParallelismBox")!.Value.Should().Be(0);

        using var frame = window.CaptureRenderedFrame();
        var dir = Path.Combine(AppContext.BaseDirectory, "TestResults");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "options-window.png"));
        window.Close();
    }
}
