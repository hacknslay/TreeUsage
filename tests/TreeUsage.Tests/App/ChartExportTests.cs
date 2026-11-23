using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using TreeUsage.App.Controls;
using TreeUsage.App.ViewModels;
using TreeUsage.App.Views;
using TreeUsage.Core.Scanning;
using System.Runtime.InteropServices;

namespace TreeUsage.Tests.App;

public class ChartExportTests
{
    [Theory]
    [InlineData("Downloads", ChartView.Treemap, "TreeUsage-Downloads-treemap-2026-11-23.png")]
    [InlineData("/", ChartView.Pie, "TreeUsage-root-pie-2026-11-23.png")]
    [InlineData("C:\\", ChartView.Bar, "TreeUsage-C-bar-2026-11-23.png")]
    [InlineData(null, ChartView.Bar, "TreeUsage-chart-bar-2026-11-23.png")]
    [InlineData("a:b*c?", ChartView.Pie, "TreeUsage-a_b_c-pie-2026-11-23.png")]
    public void File_name_is_safe_and_descriptive(string? folder, ChartView view, string expected)
    {
        var name = ChartExporter.SuggestFileName(folder, view, new DateTime(2026, 11, 23));

        if (!OperatingSystem.IsWindows() && folder == "a:b*c?")
        {
            // ':' is always replaced, '*' and '?' are valid on Linux.
            name.Should().Be("TreeUsage-a_b*c?-pie-2026-11-23.png");
            return;
        }

        name.Should().Be(expected);
    }

    [AvaloniaTheory]
    [InlineData(ChartView.Pie)]
    [InlineData(ChartView.Bar)]
    [InlineData(ChartView.Treemap)]
    public async Task Visible_chart_is_exported_at_double_resolution(ChartView view)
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
        vm.ChartView = view;
        Dispatcher.UIThread.RunJobs();

        window.FindControl<Button>("ExportButton")!.IsEnabled.Should().BeTrue();
        var chart = window.VisibleChartView!;
        chart.IsEffectivelyVisible.Should().BeTrue();

        using var stream = new MemoryStream();
        var background = window.TryFindResource("PanelAltBrush", window.ActualThemeVariant, out var res) ? res as IBrush : Brushes.Black;
        var size = ChartExporter.ExportPng(chart, background, stream);

        size.Width.Should().Be((int)Math.Ceiling(chart.Bounds.Width * 2));
        size.Height.Should().Be((int)Math.Ceiling(chart.Bounds.Height * 2));
        stream.Position = 0;
        using var png = new Bitmap(stream);
        png.PixelSize.Should().Be(size);

        var dir = Path.Combine(AppContext.BaseDirectory, "TestResults");
        Directory.CreateDirectory(dir);
        await File.WriteAllBytesAsync(Path.Combine(dir, $"export-{view.ToString().ToLowerInvariant()}.png"), stream.ToArray());
        window.Close();
    }

    /// <summary>
    /// Regression: clipping inside the scaled export bitmap hid folder labels away from the top-left corner.
    /// </summary>
    [AvaloniaFact]
    public async Task Exported_treemap_contains_nested_folder_labels()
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
        vm.ChartView = ChartView.Treemap;
        Dispatcher.UIThread.RunJobs();
        var view = window.VisibleChartView!;
        var chart = window.FindControl<TreemapChart>("Treemap")!;

        // A nested folder far from the origin.
        var label = chart.LabelCells.Where(c => c.Depth == 1).OrderByDescending(c => c.Rect.X + c.Rect.Y).First();
        var strip = chart.TranslatePoint(new Point(label.Rect.X + 4, label.Rect.Y + 2), view)!.Value;

        using var stream = new MemoryStream();
        ChartExporter.ExportPng(view, Brushes.Black, stream);
        stream.Position = 0;
        using var png = new Bitmap(stream);

        // Count distinct colors in the label strip (2x pixels): text adds anti-aliased shades to the flat frame.
        var colors = new HashSet<uint>();
        var buffer = Marshal.AllocHGlobal(4);
        try
        {
            for (var y = 0; y < 24; y++)
            {
                for (var x = 0; x < 50; x++)
                {
                    png.CopyPixels(new PixelRect((int)(strip.X * 2) + x, (int)(strip.Y * 2) + y, 1, 1), buffer, 4, 4);
                    colors.Add((uint)Marshal.ReadInt32(buffer));
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        colors.Count.Should().BeGreaterThan(5, $"the label '{label.Item.Name}' must be drawn");
        window.Close();
    }

    [AvaloniaFact]
    public void Export_button_is_disabled_before_the_first_scan()
    {
        var vm = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateFileSystem(), LogicalSizeProvider.Instance), new TestTrees.FakeDriveProvider(), new ScanOptions());
        var window = new MainWindow { DataContext = vm };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        window.FindControl<Button>("ExportButton")!.IsEnabled.Should().BeFalse();
        window.Close();
    }
}
