using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using TreeUsage.App.Controls;
using TreeUsage.App.ViewModels;
using TreeUsage.App.Views;
using TreeUsage.Charts.Treemap;
using TreeUsage.Core.Model;
using TreeUsage.Core.Scanning;

namespace TreeUsage.Tests.App;

public class TreemapRenderTests
{
    private static async Task<(MainWindow Window, MainWindowViewModel Vm, TreemapChart Chart)> ShowTreemapAsync()
    {
        var vm = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateRichFileSystem(), LogicalSizeProvider.Instance),
            new TestTrees.FakeDriveProvider(),
            new ScanOptions())
        {
            Path = TestTrees.Root,
        };
        var window = new MainWindow { DataContext = vm };
        window.Show();
        await vm.ScanCommand.ExecuteAsync(null);
        window.FindControl<RadioButton>("TreemapViewButton")!.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        return (window, vm, window.FindControl<TreemapChart>("Treemap")!);
    }

    private static void Save(Window window, string name)
    {
        using var frame = window.CaptureRenderedFrame();
        var dir = Path.Combine(AppContext.BaseDirectory, "TestResults");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name));
    }

    [AvaloniaFact]
    public async Task Treemap_lays_out_all_files_and_renders_both_color_modes()
    {
        var (window, vm, chart) = await ShowTreemapAsync();

        chart.IsEffectivelyVisible.Should().BeTrue();
        chart.Bounds.Width.Should().BeGreaterThan(100);
        var cells = chart.Cells;
        cells.Count(c => c.Item is FileNode).Should().Be(240);
        cells.Where(c => c.Depth == 0).Sum(c => c.Rect.Area)
            .Should().BeApproximately(chart.Bounds.Width * chart.Bounds.Height, 1);
        Save(window, "main-window-treemap.png");

        window.FindControl<RadioButton>("ColorByTypeButton")!.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        vm.Treemap.ColorMode.Should().Be(TreemapColorMode.FileType);
        Save(window, "main-window-treemap-types.png");
        window.Close();
    }

    [AvaloniaFact]
    public async Task Clicking_a_tile_opens_its_top_level_folder()
    {
        var (window, vm, chart) = await ShowTreemapAsync();
        var tile = chart.Cells.First(c => c.Item is FileNode && c.TopLevel.Name == "projects" && c.Rect.Width > 6 && c.Rect.Height > 6);
        var local = new Point(tile.Rect.X + (tile.Rect.Width / 2), tile.Rect.Y + (tile.Rect.Height / 2));
        var point = chart.TranslatePoint(local, window)!.Value;

        window.MouseMove(point);
        Dispatcher.UIThread.RunJobs();
        vm.Treemap.HoveredNode.Should().BeSameAs(tile.Item);

        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        vm.Treemap.Directory!.Name.Should().Be("projects");
        vm.Tree.SelectedRow!.Name.Should().Be("projects");
        chart.Cells.Should().OnlyContain(c => c.Item.FullPath.StartsWith(TestTrees.P("projects"), StringComparison.Ordinal));
        window.Close();
    }

    [AvaloniaFact]
    public async Task Hit_test_finds_the_deepest_tile()
    {
        var (window, _, chart) = await ShowTreemapAsync();
        var file = chart.Cells.First(c => c.Item is FileNode && c.Rect.Width > 6 && c.Rect.Height > 6);

        var hit = chart.HitTestCell(new Point(file.Rect.X + 3, file.Rect.Y + 3));

        hit.Should().BeSameAs(file);
        TreemapLayout.HitTest(chart.Cells, -5, -5).Should().BeNull();
        window.Close();
    }
}
