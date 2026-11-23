using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using System.IO.Abstractions.TestingHelpers;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.Media;
using Avalonia.Styling;
using TreeUsage.App.Settings;
using TreeUsage.App.Theming;
using TreeUsage.App.ViewModels;
using TreeUsage.App.Views;
using TreeUsage.Core.Drives;
using TreeUsage.Core.Scanning;

namespace TreeUsage.Tests.App;

public class MainWindowRenderTests
{
    /// <summary>Renders the main window after a scan and stores a PNG (TestResults/main-window.png) for visual review.</summary>
    [AvaloniaFact]
    public async Task Main_window_renders_scanned_tree()
    {
        var drives = new[]
        {
            new DriveModel("/", "/", "ext4", DriveKind.Fixed, 750L << 30, 210L << 30),
            new DriveModel("/mnt/nas", "/mnt/nas", "cifs", DriveKind.Network, 3500L << 30, 3100L << 30),
        };
        var vm = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateFileSystem(), new TestTrees.BlockSizeProvider(4096)),
            new TestTrees.FakeDriveProvider(drives),
            new ScanOptions())
        {
            Path = TestTrees.Root,
        };
        var window = new MainWindow { DataContext = vm };
        window.Show();

        await vm.ScanCommand.ExecuteAsync(null);
        vm.Tree.Expand(vm.Tree.Rows.Single(r => r.Name == "big"));
        Dispatcher.UIThread.RunJobs();

        using var frame = window.CaptureRenderedFrame();
        frame.Should().NotBeNull();

        var dir = Path.Combine(AppContext.BaseDirectory, "TestResults");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "main-window.png"));

        window.Close();
    }

    /// <summary>Renders the main window in every theme (TestResults/theme-*.png) for visual review.</summary>
    [AvaloniaFact]
    public async Task Main_window_renders_in_every_theme()
    {
        var store = new InMemorySettingsStore();
        var themes = new ThemeService(store);
        themes.Attach(Application.Current!);

        var drives = new[]
        {
            new DriveModel("/", "/", "ext4", DriveKind.Fixed, 750L << 30, 210L << 30),
            new DriveModel("/mnt/nas", "/mnt/nas", "cifs", DriveKind.Network, 3500L << 30, 3100L << 30),
        };
        var vm = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateFileSystem(), new TestTrees.BlockSizeProvider(4096)),
            new TestTrees.FakeDriveProvider(drives),
            new ScanOptions())
        {
            Path = TestTrees.Root,
        };
        var window = new MainWindow { DataContext = vm };
        window.Show();
        await vm.ScanCommand.ExecuteAsync(null);
        vm.Tree.Expand(vm.Tree.Rows.Single(r => r.Name == "big"));
        vm.Tree.SelectedRow = vm.Tree.Rows[1];

        var dir = Path.Combine(AppContext.BaseDirectory, "TestResults");
        Directory.CreateDirectory(dir);
        try
        {
            foreach (var palette in ThemePalettes.All)
            {
                themes.SetTheme(palette.Id);
                Dispatcher.UIThread.RunJobs();

                window.Background.Should().BeOfType<SolidColorBrush>()
                    .Which.Color.Should().Be(palette.Background);
                Application.Current!.ActualThemeVariant.Should().Be(palette.IsDark ? ThemeVariant.Dark : ThemeVariant.Light);

                using var frame = window.CaptureRenderedFrame();
                frame!.Save(Path.Combine(dir, $"theme-{palette.Id}.png"));
            }
        }
        finally
        {
            themes.SetTheme(AppTheme.GraphiteEmerald);
            window.Close();
        }
    }

    private sealed class InMemorySettingsStore : ISettingsStore
    {
        private AppSettings _settings = new();

        public AppSettings Load() => _settings;

        public void Save(AppSettings settings) => _settings = settings;
    }

    [AvaloniaFact]
    public void Dragging_drive_splitter_resizes_drive_list()
    {
        var vm = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateFileSystem(), new TestTrees.BlockSizeProvider(4096)),
            new TestTrees.FakeDriveProvider(),
            new ScanOptions());
        var window = new MainWindow { DataContext = vm };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var splitter = window.FindControl<GridSplitter>("DriveSplitter")!;
        var driveList = window.FindControl<ListBox>("DriveList")!;
        var heightBefore = driveList.Bounds.Height;
        var start = splitter.TranslatePoint(new Point(splitter.Bounds.Width / 2, 2), window)!.Value;

        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(start - new Point(0, 50));
        window.MouseMove(start - new Point(0, 100));
        window.MouseUp(start - new Point(0, 100), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        driveList.Bounds.Height.Should().BeApproximately(heightBefore + 100, 2);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Expanding_a_row_does_not_scroll_the_tree()
    {
        var fs = new MockFileSystem();
        for (var i = 0; i < 100; i++)
        {
            for (var j = 0; j < 30; j++)
            {
                fs.AddFile(TestTrees.P($"dir{i:D3}", $"file{j:D2}.bin"), new MockFileData(new byte[1000 - i]));
            }
        }

        var vm = new MainWindowViewModel(
            new DiskScanner(fs, new TestTrees.BlockSizeProvider(1)),
            new TestTrees.FakeDriveProvider(),
            new ScanOptions())
        {
            Path = TestTrees.Root,
        };
        var window = new MainWindow { DataContext = vm };
        window.Show();
        await vm.ScanCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        var list = window.FindControl<ListBox>("TreeList")!;
        var scrollViewer = list.GetVisualDescendants().OfType<ScrollViewer>().First();
        scrollViewer.Offset = new Vector(0, 24 * 40);
        Dispatcher.UIThread.RunJobs();
        var offsetBefore = scrollViewer.Offset.Y;

        // Double-click a visible row near the top of the viewport, like a user does.
        var container = list.ContainerFromIndex(42)!;
        var point = container.TranslatePoint(new Point(200, container.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        offsetBefore = scrollViewer.Offset.Y;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        vm.Tree.Rows[42].IsExpanded.Should().BeTrue("the double click should expand the row");

        scrollViewer.Offset.Y.Should().BeApproximately(offsetBefore, 1);
        window.Close();
    }

    /// <summary>Renders the bar view (TestResults/main-window-bar.png) for visual review.</summary>
    [AvaloniaFact]
    public async Task Bar_view_renders_bars_and_hides_pie()
    {
        var vm = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateFileSystem(), new TestTrees.BlockSizeProvider(4096)),
            new TestTrees.FakeDriveProvider(),
            new ScanOptions())
        {
            Path = TestTrees.Root,
        };
        var window = new MainWindow { DataContext = vm };
        window.Show();
        await vm.ScanCommand.ExecuteAsync(null);

        var barButton = window.FindControl<RadioButton>("BarViewButton")!;
        barButton.IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        vm.ChartView.Should().Be(ChartView.Bar);
        window.FindControl<Control>("Pie")!.IsEffectivelyVisible.Should().BeFalse();
        var barList = window.FindControl<ItemsControl>("BarList")!;
        barList.IsEffectivelyVisible.Should().BeTrue();
        barList.ItemCount.Should().Be(3);

        using var frame = window.CaptureRenderedFrame();
        var dir = Path.Combine(AppContext.BaseDirectory, "TestResults");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "main-window-bar.png"));
        window.Close();
    }
}
