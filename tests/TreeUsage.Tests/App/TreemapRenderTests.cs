using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using System.Runtime.InteropServices;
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
        // Tiles smaller than the minimum size (3 px) are skipped by design; almost all files must be visible.
        cells.Count(c => c.Item is FileNode).Should().BeInRange(230, 240);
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

    [AvaloniaFact]
    public async Task Large_folders_get_labels_inside_their_tile()
    {
        var (window, _, chart) = await ShowTreemapAsync();

        var labels = chart.LabelCells.ToList();

        labels.Select(c => c.Item.Name).Should().Contain(["videos", "photos", "projects"]);
        labels.Should().Contain(c => c.Depth > 0, "nested folders are labeled too");
        labels.Should().OnlyContain(c => c.HasVisibleChildren);
        labels.Should().OnlyContain(c => c.Rect.Right <= chart.Bounds.Width + 0.5 && c.Rect.Bottom <= chart.Bounds.Height + 0.5);
        window.Close();
    }

    [Theory]
    [InlineData(50, 50, 66, 66)]       // room below right of the pointer
    [InlineData(380, 50, 164, 66)]     // near the right edge: flipped to the left
    [InlineData(50, 290, 66, 214)]     // near the bottom: flipped upwards
    [InlineData(395, 295, 179, 219)]   // bottom-right corner
    public void Tip_stays_inside_the_chart(double px, double py, double expectedX, double expectedY)
    {
        var tip = TreemapChart.PlaceTip(new Point(px, py), new Size(200, 60), new Size(400, 300));

        tip.Should().Be(new Rect(expectedX, expectedY, 200, 60));
    }

    [Fact]
    public void Tip_larger_than_the_chart_is_clamped_to_the_origin()
    {
        TreemapChart.PlaceTip(new Point(10, 10), new Size(500, 400), new Size(300, 200)).Position.Should().Be(new Point(0, 0));
    }

    /// <summary>
    /// Regression: the popup tooltip changed size with every tile and flickered at the screen edge.
    /// The tooltip is now drawn inside the chart and must stay within its bounds.
    /// </summary>
    [AvaloniaFact]
    public async Task Hover_near_the_edge_draws_an_in_chart_tooltip()
    {
        var (window, vm, chart) = await ShowTreemapAsync();
        var tile = chart.Cells.Where(c => c.Item is FileNode && c.Rect.Width > 4 && c.Rect.Height > 4)
            .OrderByDescending(c => c.Rect.Right + c.Rect.Bottom).First();
        var local = new Point(tile.Rect.X + (tile.Rect.Width / 2), tile.Rect.Y + (tile.Rect.Height / 2));

        window.MouseMove(chart.TranslatePoint(local, window)!.Value);
        Dispatcher.UIThread.RunJobs();
        using (var frame = window.CaptureRenderedFrame())
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "TestResults");
            Directory.CreateDirectory(dir);
            frame!.Save(Path.Combine(dir, "main-window-treemap-hover.png"));
        }

        ToolTip.GetTip(chart).Should().BeNull("no popup tooltip anymore");
        vm.Treemap.HoverTitle.Should().Be(tile.Item.Name);
        vm.Treemap.HoverDetail.Should().Contain("%");
        var tip = chart.LastTipBounds!.Value;
        tip.X.Should().BeGreaterThanOrEqualTo(0);
        tip.Y.Should().BeGreaterThanOrEqualTo(0);
        tip.Right.Should().BeLessThanOrEqualTo(chart.Bounds.Width);
        tip.Bottom.Should().BeLessThanOrEqualTo(chart.Bounds.Height);

        window.MouseMove(new Point(2, 2));
        Dispatcher.UIThread.RunJobs();
        using (window.CaptureRenderedFrame())
        {
        }

        chart.LastTipBounds.Should().BeNull();
        window.Close();
    }

    private static Color PixelAt(Bitmap bitmap, int x, int y)
    {
        var buffer = Marshal.AllocHGlobal(4);
        try
        {
            bitmap.CopyPixels(new PixelRect(x, y, 1, 1), buffer, 4, 4);
            var bytes = new byte[4];
            Marshal.Copy(buffer, bytes, 0, 4);
            return Color.FromArgb(bytes[3], bytes[2], bytes[1], bytes[0]); // BGRA
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>
    /// Regression: with display scaling the cached tile bitmap was drawn magnified (only its top-left part was
    /// visible), which cut off tiles and shifted folder labels.
    /// </summary>
    [AvaloniaTheory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(2.0)]
    public void Scaled_bitmap_is_drawn_completely(double scale)
    {
        var size = new Size(300, 100);
        using var source = new RenderTargetBitmap(
            new PixelSize((int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale)),
            new Vector(96 * scale, 96 * scale));
        using (var ctx = source.CreateDrawingContext())
        {
            ctx.FillRectangle(Brushes.White, new Rect(size));
            ctx.FillRectangle(Brushes.Red, new Rect(250, 80, 50, 20)); // bottom-right corner
        }

        using var target = new RenderTargetBitmap(new PixelSize(300, 100));
        using (var ctx = target.CreateDrawingContext())
        {
            TreemapChart.DrawBitmap(ctx, source, size);
        }

        PixelAt(target, 290, 95).Should().Be(Colors.Red, "the bottom-right corner must be visible");
        PixelAt(target, 240, 70).Should().Be(Colors.White, "content must not be magnified");
    }
}
