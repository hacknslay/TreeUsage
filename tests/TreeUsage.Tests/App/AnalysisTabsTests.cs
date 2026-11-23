using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using TreeUsage.App.ViewModels;
using TreeUsage.App.ViewModels.Tabs;
using TreeUsage.App.Views;
using TreeUsage.Core.Deletion;
using TreeUsage.Core.Scanning;

namespace TreeUsage.Tests.App;

public class AnalysisTabsTests
{
    private static async Task<MainWindowViewModel> ScanAsync(MemorySettingsStore? store = null, DeletionServices? deletion = null)
    {
        var vm = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateRichFileSystem(), LogicalSizeProvider.Instance),
            new TestTrees.FakeDriveProvider(),
            new ScanOptions(),
            store: store,
            deletion: deletion)
        {
            Path = TestTrees.Root,
        };
        await vm.ScanCommand.ExecuteAsync(null);
        return vm;
    }

    [Fact]
    public async Task Hidden_tabs_compute_nothing()
    {
        var vm = await ScanAsync();

        vm.SelectedTab.Should().Be(InfoTab.Chart);
        vm.Details.Rows.Should().BeEmpty();
        vm.Extensions.Rows.Should().BeEmpty();
        vm.TopFiles.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task Details_lists_direct_entries_and_key_figures()
    {
        var vm = await ScanAsync();

        vm.SelectedTab = InfoTab.Details;
        await vm.Details.Completion;

        vm.Details.Rows.Should().HaveCount(10);
        vm.Details.Rows[0].Name.Should().Be("videos");
        vm.Details.Rows[0].Files.Should().Be(24);
        vm.Details.Rows[0].Folders.Should().Be(4);
        vm.Details.Rows[0].Modified.Should().NotBeNull();
        vm.Details.Rows.Sum(r => r.Percent).Should().BeApproximately(100, 0.01);
        vm.Details.Summary.Select(s => s.Label).Should().Contain(["Size", "Files", "Folders", "Last change"]);
        vm.Details.Summary.Single(s => s.Label == "Files").Value.Should().Be(240.ToString("N0", System.Globalization.CultureInfo.CurrentCulture));
        vm.Details.Title.Should().Be(TestTrees.Root);
    }

    [Fact]
    public async Task Extensions_age_and_top_files_are_computed_when_shown()
    {
        var vm = await ScanAsync();

        vm.SelectedTab = InfoTab.Extensions;
        await vm.Extensions.Completion;
        vm.SelectedTab = InfoTab.Age;
        await vm.Age.Completion;
        vm.SelectedTab = InfoTab.TopFiles;
        await vm.TopFiles.Completion;

        vm.Extensions.Rows.Should().HaveCount(10);
        vm.Extensions.Rows.Sum(r => r.Files).Should().Be(240);
        vm.Extensions.Rows[0].Fraction.Should().Be(1);
        vm.Extensions.Rows[0].ColorKind.Should().Be(ChartColorKind.Series);
        vm.Extensions.Rows[^1].ColorKind.Should().Be(ChartColorKind.Others, "only 8 colors");

        vm.Age.Rows.Should().HaveCount(9);
        vm.Age.Rows.Sum(r => r.Files).Should().Be(240);

        vm.TopFiles.Rows.Should().HaveCount(100);
        vm.TopFiles.Rows.Select(r => r.Size).Should().BeInDescendingOrder();
        vm.TopFiles.Rows[0].Rank.Should().Be(1);
        vm.TopFiles.Rows[0].Folder.Should().StartWith(TestTrees.P("videos"));
    }

    [Fact]
    public async Task Visible_tab_follows_the_selected_folder()
    {
        var vm = await ScanAsync();
        vm.SelectedTab = InfoTab.Extensions;
        await vm.Extensions.Completion;

        vm.Tree.SelectNode(vm.LastResult!.Root.Directories.Single(d => d.Name == "music"));
        await vm.Extensions.Completion;

        vm.Extensions.Rows.Sum(r => r.Files).Should().Be(24);
        vm.Extensions.Directory!.Name.Should().Be("music");
    }

    [Fact]
    public async Task Hidden_tab_catches_up_when_shown()
    {
        var vm = await ScanAsync();
        vm.SelectedTab = InfoTab.TopFiles;
        await vm.TopFiles.Completion;
        vm.SelectedTab = InfoTab.Chart;

        vm.Tree.SelectNode(vm.LastResult!.Root.Directories.Single(d => d.Name == "cache"));
        vm.TopFiles.Rows.Should().HaveCount(100, "not recomputed while hidden");

        vm.SelectedTab = InfoTab.TopFiles;
        await vm.TopFiles.Completion;
        vm.TopFiles.Rows.Should().HaveCount(24);
    }

    [Fact]
    public async Task Switching_the_size_metric_recomputes()
    {
        var vm = await ScanAsync();
        vm.SelectedTab = InfoTab.Age;
        await vm.Age.Completion;
        vm.Age.Metric.Should().Be(SizeMetric.Allocated);

        vm.UseAllocatedSize = false;
        await vm.Age.Completion;

        vm.Age.Metric.Should().Be(SizeMetric.Size);
        vm.Age.Rows.Sum(r => r.Value).Should().Be(vm.LastResult!.Root.Size);
    }

    [Fact]
    public async Task Opening_a_top_file_selects_it_but_keeps_the_list()
    {
        var vm = await ScanAsync();
        vm.SelectedTab = InfoTab.TopFiles;
        await vm.TopFiles.Completion;
        var file = vm.TopFiles.Rows[5].File;

        vm.TopFiles.Open(file);
        await vm.TopFiles.Completion;

        vm.Tree.SelectedRow!.Node.Should().BeSameAs(file);
        vm.TopFiles.Directory!.FullPath.Should().Be(TestTrees.Root);
        vm.TopFiles.Rows.Should().HaveCount(100);
    }

    [Fact]
    public async Task Opening_a_folder_in_details_drills_down()
    {
        var vm = await ScanAsync();
        vm.SelectedTab = InfoTab.Details;
        await vm.Details.Completion;

        vm.Details.Open(vm.Details.Rows.Single(r => r.Name == "photos").Node);
        await vm.Details.Completion;

        vm.Tree.SelectedRow!.Name.Should().Be("photos");
        vm.Details.Rows.Select(r => r.Name).Should().BeEquivalentTo(["sub0", "sub1", "sub2", "sub3"]);
    }

    [Fact]
    public async Task Selected_tab_is_remembered()
    {
        var store = new MemorySettingsStore();
        var vm = await ScanAsync(store);

        vm.SelectedTabIndex = (int)InfoTab.TopFiles;

        store.Settings.SelectedTab.Should().Be(InfoTab.TopFiles);
        (await ScanAsync(store)).SelectedTab.Should().Be(InfoTab.TopFiles);
    }

    [Fact]
    public async Task Deleting_updates_the_visible_tab()
    {
        var trash = new RecordingTrash();
        var deletion = new DeletionServices(trash, ProtectedPaths.None, new AlwaysConfirm());
        var vm = await ScanAsync(deletion: deletion);
        vm.SelectedTab = InfoTab.Details;
        await vm.Details.Completion;
        vm.Tree.SelectedRow = vm.Tree.Rows.Single(r => r.Name == "videos");

        await vm.DeleteCommand.ExecuteAsync(null);
        await vm.Details.Completion;

        vm.Details.Rows.Select(r => r.Name).Should().NotContain("videos").And.HaveCount(9);
    }

    private sealed class RecordingTrash : ITrashService
    {
        public TrashResult MoveToTrash(string path) => TrashResult.Ok();
    }

    private sealed class AlwaysConfirm : IDeleteConfirmation
    {
        public Task<bool> ConfirmAsync(DeleteRequest request) => Task.FromResult(true);
    }

    [AvaloniaTheory]
    [InlineData(InfoTab.Details, "DetailsGrid")]
    [InlineData(InfoTab.Extensions, "ExtensionsGrid")]
    [InlineData(InfoTab.Age, "AgeList")]
    [InlineData(InfoTab.TopFiles, "TopFilesGrid")]
    public async Task Tabs_render_their_rows(InfoTab tab, string controlName)
    {
        var vm = await ScanAsync();
        var window = new MainWindow { DataContext = vm };
        window.Show();
        window.FindControl<TabControl>("InfoTabs")!.SelectedIndex = (int)tab;
        Dispatcher.UIThread.RunJobs();
        await Task.WhenAll(vm.Details.Completion, vm.Extensions.Completion, vm.Age.Completion, vm.TopFiles.Completion);
        Dispatcher.UIThread.RunJobs();

        vm.SelectedTab.Should().Be(tab);
        var control = window.FindControl<Control>(controlName)!;
        control.IsEffectivelyVisible.Should().BeTrue();
        (control is DataGrid grid ? grid.ItemsSource!.Cast<object>().Count() : ((ItemsControl)control).ItemCount)
            .Should().BeGreaterThan(0);

        using var frame = window.CaptureRenderedFrame();
        var dir = Path.Combine(AppContext.BaseDirectory, "TestResults");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, $"tab-{tab.ToString().ToLowerInvariant()}.png"));
        window.Close();
    }
}
