using System.IO.Abstractions.TestingHelpers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TreeUsage.App.Settings;
using TreeUsage.App.ViewModels;
using TreeUsage.App.Views;
using TreeUsage.Core.Scanning;

namespace TreeUsage.Tests.App;

public class TreeColumnsTests
{
    [Fact]
    public void Resize_is_clamped_and_reset_restores_defaults()
    {
        var columns = new TreeColumns();

        columns.Resize(0, 40);
        columns.SizeWidth.Should().Be(130);
        columns.Resize(1, -1000);
        columns.BarWidth.Should().Be(30);
        columns.Resize(3, 1000);
        columns.FilesWidth.Should().Be(180);
        columns.SizeColumn.Should().Be(new GridLength(130));

        columns.Reset();
        columns.Widths.Should().Equal(TreeColumns.Defaults);
    }

    [Fact]
    public void Invalid_stored_widths_fall_back_to_defaults()
    {
        var columns = new TreeColumns();

        columns.Apply([1, 2]);
        columns.Widths.Should().Equal(TreeColumns.Defaults);

        columns.Apply([100, double.NaN, 70, 5]);
        columns.Widths.Should().Equal(100, TreeColumns.Defaults[1], 70, 50);
    }

    [Fact]
    public void Column_widths_are_saved_and_restored()
    {
        var store = new MemorySettingsStore();
        var vm = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateFileSystem(), LogicalSizeProvider.Instance), new TestTrees.FakeDriveProvider(),
            new ScanOptions(), store: store);

        vm.Tree.Columns.Resize(0, 30);
        vm.Tree.Columns.Resize(2, -10);
        vm.SaveColumnWidths();

        store.Settings.TreeColumnWidths.Should().Equal(120, 110, 70, 90);
        var restored = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateFileSystem(), LogicalSizeProvider.Instance), new TestTrees.FakeDriveProvider(),
            new ScanOptions(), store: store);
        restored.Tree.Columns.Widths.Should().Equal(120, 110, 70, 90);
    }

    private static async Task<(MainWindow Window, MainWindowViewModel Vm)> ShowLongNamesAsync()
    {
        var fs = TestTrees.CreateFileSystem();
        var longName = "PrusaSlicer-2.8.1+linux-x64-newer-distros-GTK3-202409181416.AppImage-" + new string('x', 80);
        fs.AddFile(TestTrees.P(longName), new MockFileData(new byte[100_000]));
        var vm = new MainWindowViewModel(new DiskScanner(fs, LogicalSizeProvider.Instance), new TestTrees.FakeDriveProvider(), new ScanOptions())
        {
            Path = TestTrees.Root,
        };
        var window = new MainWindow { DataContext = vm };
        window.Show();
        await vm.ScanCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();
        return (window, vm);
    }

    /// <summary>Regression: long file names overflowed into the Size and % columns.</summary>
    [AvaloniaFact]
    public async Task Long_names_are_trimmed_inside_the_name_column()
    {
        var (window, _) = await ShowLongNamesAsync();
        var tree = window.FindControl<ListBox>("TreeList")!;

        var name = tree.GetVisualDescendants().OfType<TextBlock>()
            .Single(t => t.Name == "RowName" && t.Text!.StartsWith("PrusaSlicer", StringComparison.Ordinal));
        var rowGrid = name.FindAncestorOfType<ListBoxItem>()!.GetVisualDescendants().OfType<Grid>().First();
        var nameRight = name.TranslatePoint(new Point(name.Bounds.Width, 0), rowGrid)!.Value.X;

        nameRight.Should().BeLessThanOrEqualTo(rowGrid.ColumnDefinitions[0].ActualWidth, "the name must stay inside its column");
        name.TextLayout.TextLines.Should().ContainSingle().Which.HasCollapsed.Should().BeTrue("the name is trimmed with an ellipsis");

        using var frame = window.CaptureRenderedFrame();
        var dir = Path.Combine(AppContext.BaseDirectory, "TestResults");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "tree-long-names.png"));
        window.Close();
    }

    [AvaloniaFact]
    public async Task Dragging_a_header_grip_resizes_the_column_in_header_and_rows()
    {
        var (window, vm) = await ShowLongNamesAsync();
        var grip = window.FindControl<Grid>("TreeHeader")!.Children.OfType<Thumb>().Single(t => (string?)t.Tag == "0");
        var start = grip.TranslatePoint(new Point(grip.Bounds.Width / 2, grip.Bounds.Height / 2), window)!.Value;

        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(start - new Point(20, 0));
        window.MouseMove(start - new Point(40, 0));
        window.MouseUp(start - new Point(40, 0), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        vm.Tree.Columns.SizeWidth.Should().BeApproximately(130, 1);
        var tree = window.FindControl<ListBox>("TreeList")!;
        var rowGrid = tree.ContainerFromIndex(0)!.GetVisualDescendants().OfType<Grid>().First();
        rowGrid.ColumnDefinitions[1].ActualWidth.Should().BeApproximately(130, 1);
        window.Close();
    }
}
