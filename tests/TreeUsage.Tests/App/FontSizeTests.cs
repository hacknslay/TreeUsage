using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TreeUsage.App.Controls;
using TreeUsage.App.Settings;
using TreeUsage.App.Theming;
using TreeUsage.App.ViewModels;
using TreeUsage.App.ViewModels.Tabs;
using TreeUsage.App.Views;
using TreeUsage.Core.Scanning;

namespace TreeUsage.Tests.App;

public class FontSizeTests
{
    [Fact]
    public void Default_sizes_match_the_designed_look()
    {
        var f = FontSizes.Default;

        (f.List, f.Control, f.Header, f.Small, f.Title, f.Large, f.ChartLabel, f.ListRowHeight, f.Scale)
            .Should().Be((13d, 14d, 11d, 12d, 16d, 22d, 10.5, 26d, 1d));
    }

    [Fact]
    public void Sizes_keep_their_proportions()
    {
        var f = new FontSizes(18);

        (f.List, f.Control, f.Header, f.Small, f.Title, f.Large, f.ChartLabel, f.ListRowHeight)
            .Should().Be((18d, 19d, 16d, 17d, 21d, 30d, 15.5, 36d));
        new FontSizes(11).Header.Should().Be(9);
    }

    [Theory]
    [InlineData(9, 11)]
    [InlineData(30, 18)]
    [InlineData(13.6, 14)]
    [InlineData(double.NaN, 13)]
    public void Base_size_is_clamped_to_whole_pixels(double input, double expected) =>
        FontSizes.Clamp(input).Should().Be(expected);

    [AvaloniaFact]
    public void Resources_contain_every_key()
    {
        var resources = new FontSizes(15).ToResources();

        resources.Keys.Cast<string>().Should().BeEquivalentTo(FontSizes.Keys);
        resources["ControlContentThemeFontSize"].Should().Be(16d);
    }

    [Fact]
    public void Service_saves_the_size_and_reports_changes()
    {
        var store = new MemorySettingsStore { Settings = new AppSettings { FontSize = 15 } };
        var service = new FontService(store);
        var changes = 0;
        service.SizesChanged += (_, _) => changes++;
        service.Sizes.Base.Should().Be(15);

        service.SetBaseSize(17.4);
        service.SetBaseSize(17);

        service.Sizes.Base.Should().Be(17);
        store.Settings.FontSize.Should().Be(17);
        changes.Should().Be(1, "setting the same size again changes nothing");

        service.Reset();
        store.Settings.FontSize.Should().Be(13);
    }

    [Fact]
    public void Options_slider_and_reset_change_the_size()
    {
        var store = new MemorySettingsStore();
        var fonts = new FontService(store);
        var vm = new OptionsViewModel(new ThemeService(store), store: store, fontService: fonts);
        vm.BaseFontSizeText.Should().Be("13 px");
        vm.ResetFontSizeCommand.CanExecute(null).Should().BeFalse();

        vm.BaseFontSize = 15.7; // slider value

        vm.BaseFontSize.Should().Be(16);
        fonts.Sizes.Base.Should().Be(16);
        store.Settings.FontSize.Should().Be(16);
        vm.ResetFontSizeCommand.CanExecute(null).Should().BeTrue();

        vm.ResetFontSizeCommand.Execute(null);
        fonts.Sizes.Base.Should().Be(13);
    }

    private static async Task<(MainWindow Window, MainWindowViewModel Vm)> ShowAsync()
    {
        var vm = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateRichFileSystem(), LogicalSizeProvider.Instance),
            new TestTrees.FakeDriveProvider(),
            new ScanOptions())
        {
            Path = TestTrees.Root,
        };
        var window = new MainWindow { DataContext = vm, Width = 1600, Height = 1000 };
        window.Show();
        await vm.ScanCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();
        return (window, vm);
    }

    /// <summary>Applies a size to the running app and restores the default afterwards (the app is shared by all tests).</summary>
    private static async Task WithBaseSizeAsync(double size, Func<Task> test)
    {
        var fonts = new FontService(new MemorySettingsStore());
        fonts.Attach(Application.Current!);
        try
        {
            fonts.SetBaseSize(size);
            await test();
        }
        finally
        {
            fonts.Reset();
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaTheory]
    [InlineData(11)]
    [InlineData(18)]
    public Task Whole_ui_follows_the_base_size(double size) => WithBaseSizeAsync(size, async () =>
    {
        var (window, vm) = await ShowAsync();
        var expected = new FontSizes(size);
        vm.SelectedTab = InfoTab.Details;
        Dispatcher.UIThread.RunJobs();
        await vm.Details.Completion;
        Dispatcher.UIThread.RunJobs();

        var tree = window.FindControl<ListBox>("TreeList")!;
        tree.GetVisualDescendants().OfType<TextBlock>().First(t => t.Name == "RowName").FontSize.Should().Be(expected.List);
        window.FindControl<Grid>("TreeHeader")!.GetVisualDescendants().OfType<TextBlock>().First().FontSize.Should().Be(expected.Header);
        window.FindControl<TextBox>("PathBox")!.FontSize.Should().Be(expected.List);
        window.FindControl<Button>("ScanButton")!.FontSize.Should().Be(expected.Control);
        tree.ContainerFromIndex(0)!.Bounds.Height.Should().BeGreaterThanOrEqualTo(expected.ListRowHeight);

        var grid = window.FindControl<DataGrid>("DetailsGrid")!;
        grid.GetVisualDescendants().OfType<TextBlock>().Where(t => t.FindAncestorOfType<DataGridCell>() is not null)
            .Should().NotBeEmpty().And.OnlyContain(t => t.FontSize == expected.List);
        grid.RowHeight.Should().Be(expected.ListRowHeight);
        grid.Columns.Single(c => (string?)c.Header == "SIZE").Width.Value.Should().Be(Math.Round(90 * Math.Max(1, expected.Scale)), "table columns never shrink");
        window.FindControl<Grid>("TreeHeader")!.ColumnDefinitions[1].ActualWidth.Should().BeApproximately(Math.Round(90 * expected.Scale), 1);

        window.FindControl<TreemapChart>("Treemap")!.LabelFontSize.Should().Be(expected.ChartLabel);

        using (var frame = window.CaptureRenderedFrame())
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "TestResults");
            Directory.CreateDirectory(dir);
            frame!.Save(Path.Combine(dir, $"font-{size}.png"));
        }

        window.Close();
    });

    [AvaloniaFact]
    public Task Changing_the_size_while_open_rescales_columns() => WithBaseSizeAsync(13, async () =>
    {
        var (window, vm) = await ShowAsync();
        var fonts = new FontService(new MemorySettingsStore());
        fonts.Attach(Application.Current!);

        fonts.SetBaseSize(16);
        Dispatcher.UIThread.RunJobs();

        vm.Tree.Columns.Scale.Should().BeApproximately(16 / 13d, 0.001);
        window.FindControl<DataGrid>("TopFilesGrid")!.Columns.Single(c => (string?)c.Header == "SIZE").Width.Value
            .Should().Be(Math.Round(90 * 16 / 13d));

        fonts.Reset();
        Dispatcher.UIThread.RunJobs();
        vm.Tree.Columns.Scale.Should().Be(1);
        window.Close();
    });
}
