using TreeUsage.App.Settings;
using TreeUsage.App.ViewModels;
using TreeUsage.Charts.Bar;
using TreeUsage.Charts.Pie;
using TreeUsage.Core.Drives;
using TreeUsage.Core.Scanning;

namespace TreeUsage.Tests.App;

public class MainWindowViewModelTests
{
    private static MainWindowViewModel Create(params DriveModel[] drives) => Create(new ChartSettings(), drives);

    private static MainWindowViewModel Create(ChartSettings settings, params DriveModel[] drives) =>
        new(
            new DiskScanner(TestTrees.CreateFileSystem(), new TestTrees.BlockSizeProvider(4096)),
            new TestTrees.FakeDriveProvider(drives),
            new ScanOptions(),
            settings);

    private static async Task<MainWindowViewModel> ScannedAsync(params DriveModel[] drives)
    {
        var vm = Create(drives);
        vm.Path = TestTrees.Root;
        await vm.ScanCommand.ExecuteAsync(null);
        return vm;
    }

    [Fact]
    public async Task Scan_loads_tree_and_reports_summary()
    {
        var vm = Create();
        vm.Path = TestTrees.Root;

        await vm.ScanCommand.ExecuteAsync(null);

        vm.IsScanning.Should().BeFalse();
        vm.LastResult.Should().NotBeNull();
        vm.Tree.Rows.Select(r => r.Name).Should().StartWith(TestTrees.Root);
        vm.StatusText.Should().Contain("5 files");
        vm.Pie.Directory.Should().BeSameAs(vm.LastResult!.Root);
        vm.Pie.Slices.Select(x => x.Label).Should().Equal("big", "small", "top.bin");
    }

    [Fact]
    public async Task Scan_of_missing_path_shows_error()
    {
        var vm = Create();
        vm.Path = TestTrees.P("missing");

        await vm.ScanCommand.ExecuteAsync(null);

        vm.StatusText.Should().StartWith("Scan failed");
        vm.Tree.Rows.Should().BeEmpty();
    }

    [Fact]
    public void Empty_path_cannot_be_scanned()
    {
        var vm = Create();

        vm.Path = "  ";

        vm.ScanCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Scan_and_refresh_update_the_free_space_of_drive_list_and_pie()
    {
        DriveModel Drive(long free) => new("Data", TestTrees.Root, "ext4", DriveKind.Fixed, 1_000_000, free);
        var provider = new TestTrees.FakeDriveProvider(Drive(900_000));
        var vm = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateFileSystem(), new TestTrees.BlockSizeProvider(4096)), provider, new ScanOptions());
        vm.SelectedDrive = vm.Drives[0];

        provider.Current = [Drive(500_000)];
        await vm.ScanCommand.ExecuteAsync(null);

        vm.Drives[0].Model.FreeSpace.Should().Be(500_000);
        vm.Pie.Slices[^1].Slice.Value.Should().Be(500_000);
        vm.SelectedDrive.Should().BeSameAs(vm.Drives[0], "the selection stays");

        provider.Current = [Drive(400_000)];
        vm.RefreshDrivesCommand.Execute(null);

        vm.Drives[0].Model.FreeSpace.Should().Be(400_000);
        vm.Pie.Slices[^1].Slice.Value.Should().Be(400_000);
    }

    [Fact]
    public void Drives_are_listed_and_selecting_one_sets_path()
    {
        var drive = new DriveModel("Data", TestTrees.Root, "ext4", DriveKind.Fixed, 1000, 250);
        var vm = Create(drive);

        vm.Drives.Should().ContainSingle();
        vm.Drives[0].UsedPercent.Should().Be(75);

        vm.SelectedDrive = vm.Drives[0];

        vm.Path.Should().Be(TestTrees.Root);
    }

    [Fact]
    public async Task Toggling_allocated_size_switches_tree_metric()
    {
        var vm = Create();
        vm.Path = TestTrees.Root;
        await vm.ScanCommand.ExecuteAsync(null);

        vm.UseAllocatedSize = false;

        vm.Tree.Metric.Should().Be(SizeMetric.Size);
        vm.Tree.Rows[0].Value.Should().Be(10500);
    }

    [Fact]
    public async Task Selecting_a_tree_row_updates_the_path_bar()
    {
        var vm = Create();
        vm.Path = TestTrees.Root;
        await vm.ScanCommand.ExecuteAsync(null);

        vm.Tree.SelectedRow = vm.Tree.Rows.Single(r => r.Name == "big");
        vm.Path.Should().Be(TestTrees.P("big"));

        vm.Tree.SelectedRow = vm.Tree.Rows.Single(r => r.Name == "top.bin");
        vm.Path.Should().Be(TestTrees.Root);
    }

    [Fact]
    public async Task Clicking_a_folder_slice_drills_down_in_tree_pie_and_path()
    {
        var vm = await ScannedAsync();
        var big = vm.Pie.Slices.Single(x => x.Label == "big");

        vm.Pie.OpenSliceCommand.Execute(big);

        vm.Tree.SelectedRow!.Name.Should().Be("big");
        vm.Path.Should().Be(TestTrees.P("big"));
        vm.Pie.Directory!.Name.Should().Be("big");
        vm.Pie.Slices.Select(x => x.Label).Should().Equal("a.bin", "b.bin", "sub"); // equal sizes: alphabetical
        vm.Pie.CanGoUp.Should().BeTrue();
    }

    [Fact]
    public async Task Clicking_a_file_slice_does_nothing()
    {
        var vm = await ScannedAsync();

        vm.Pie.OpenSliceCommand.Execute(vm.Pie.Slices.Single(x => x.Label == "top.bin"));

        vm.Pie.Directory!.FullPath.Should().Be(TestTrees.Root);
    }

    [Fact]
    public async Task Going_up_selects_the_parent_folder()
    {
        var vm = await ScannedAsync();
        vm.Pie.OpenSliceCommand.Execute(vm.Pie.Slices.Single(x => x.Label == "big"));

        vm.Pie.GoUpCommand.Execute(null);

        vm.Pie.Directory!.FullPath.Should().Be(TestTrees.Root);
        vm.Tree.SelectedRow!.Depth.Should().Be(0);
        vm.Pie.CanGoUp.Should().BeFalse();
    }

    [Fact]
    public async Task Selecting_a_file_shows_its_folder_in_the_pie()
    {
        var vm = await ScannedAsync();
        vm.Tree.Expand(vm.Tree.Rows.Single(r => r.Name == "big"));

        vm.Tree.SelectedRow = vm.Tree.Rows.Single(r => r.Name == "a.bin");

        vm.Pie.Directory!.Name.Should().Be("big");
    }

    [Fact]
    public async Task Free_space_is_shown_for_a_drive_root_only()
    {
        var drive = new DriveModel("Data", TestTrees.Root + Path.DirectorySeparatorChar, "ext4", DriveKind.Fixed, 100_000, 20_480);
        var vm = await ScannedAsync(drive);

        vm.Pie.Slices[^1].Kind.Should().Be(PieSliceKind.FreeSpace);
        vm.Pie.Slices[^1].Slice.Value.Should().Be(20_480);
        vm.Pie.CenterDetail.Should().Contain("free");

        vm.Pie.OpenSliceCommand.Execute(vm.Pie.Slices.Single(x => x.Label == "big"));
        vm.Pie.Slices.Should().NotContain(x => x.Kind == PieSliceKind.FreeSpace);
    }

    [Fact]
    public async Task Switching_the_metric_updates_the_pie()
    {
        var vm = await ScannedAsync();

        vm.UseAllocatedSize = false;

        vm.Pie.Slices.Select(x => x.Slice.Value).Should().Equal(9000, 1000, 500);
    }

    [Fact]
    public async Task Changing_the_threshold_regroups_slices()
    {
        var settings = new ChartSettings();
        var vm = Create(settings);
        vm.Path = TestTrees.Root;
        await vm.ScanCommand.ExecuteAsync(null);
        vm.UseAllocatedSize = false; // big 9000, small 1000, top 500 of 10500

        settings.OthersThresholdPercent = 15;

        vm.Pie.Slices.Select(x => x.Kind).Should().Equal(PieSliceKind.Item, PieSliceKind.Others);
        vm.Pie.Slices[1].Label.Should().Be("Others (2)");
    }

    [Fact]
    public async Task Hovering_a_slice_changes_the_center_text()
    {
        var vm = await ScannedAsync();
        vm.Pie.CenterTitle.Should().Be(TestTrees.Root);

        vm.Pie.HoveredSlice = vm.Pie.Slices[0];

        vm.Pie.CenterTitle.Should().Be("big");
        vm.Pie.CenterDetail.Should().Contain("60");
    }

    [Fact]
    public async Task Bar_chart_shows_largest_entries_of_the_selected_folder()
    {
        var vm = await ScannedAsync();

        vm.Bar.Bars.Select(b => b.Label).Should().Equal("big", "small", "top.bin");
        vm.Bar.Bars[0].LengthFraction.Should().Be(1);
        vm.Bar.Bars[0].IsDirectory.Should().BeTrue();
        vm.Bar.Bars[2].IsFile.Should().BeTrue();
        vm.Bar.Title.Should().Be(TestTrees.Root);
        vm.Bar.Subtitle.Should().Contain("largest 3 of 3 entries");
    }

    [Fact]
    public async Task Clicking_a_folder_bar_drills_down_and_updates_both_charts()
    {
        var vm = await ScannedAsync();

        vm.Bar.OpenBarCommand.Execute(vm.Bar.Bars.Single(b => b.Label == "big"));

        vm.Tree.SelectedRow!.Name.Should().Be("big");
        vm.Bar.Directory!.Name.Should().Be("big");
        vm.Pie.Directory!.Name.Should().Be("big");
        vm.Bar.Bars.Should().HaveCount(3);
    }

    [Fact]
    public async Task Clicking_a_file_bar_does_nothing()
    {
        var vm = await ScannedAsync();

        vm.Bar.OpenBarCommand.Execute(vm.Bar.Bars.Single(b => b.Label == "top.bin"));

        vm.Bar.Directory!.FullPath.Should().Be(TestTrees.Root);
    }

    [Fact]
    public async Task Up_command_goes_to_the_parent_folder()
    {
        var vm = await ScannedAsync();
        vm.GoUpCommand.CanExecute(null).Should().BeFalse();
        vm.Bar.OpenBarCommand.Execute(vm.Bar.Bars.Single(b => b.Label == "big"));
        vm.GoUpCommand.CanExecute(null).Should().BeTrue();

        vm.GoUpCommand.Execute(null);

        vm.Bar.Directory!.FullPath.Should().Be(TestTrees.Root);
        vm.GoUpCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public void View_switch_changes_the_visible_chart()
    {
        var vm = Create();
        vm.IsPieView.Should().BeTrue();

        vm.IsBarView = true;

        vm.ChartView.Should().Be(ChartView.Bar);
        vm.IsPieView.Should().BeFalse();

        vm.IsBarView = false; // unchecking the active button alone does not switch
        vm.ChartView.Should().Be(ChartView.Bar);
    }

    [Fact]
    public async Task Changing_bar_count_regroups_bars()
    {
        var settings = new ChartSettings { BarTopCount = 5 };
        var fs = new System.IO.Abstractions.TestingHelpers.MockFileSystem();
        for (var i = 0; i < 12; i++)
        {
            fs.AddFile(TestTrees.P($"f{i:D2}.bin"), new System.IO.Abstractions.TestingHelpers.MockFileData(new byte[100 + i]));
        }

        var vm = new MainWindowViewModel(
            new DiskScanner(fs, LogicalSizeProvider.Instance), new TestTrees.FakeDriveProvider(), new ScanOptions(), settings)
        {
            Path = TestTrees.Root,
        };
        await vm.ScanCommand.ExecuteAsync(null);
        vm.Bar.Bars.Should().HaveCount(6);
        vm.Bar.Bars[^1].Label.Should().Be("Others (7)");

        settings.BarTopCount = 10;

        vm.Bar.Bars.Should().HaveCount(11);
        vm.Bar.Bars[^1].Entry.Kind.Should().Be(BarKind.Others);
        vm.Bar.Bars[^1].Label.Should().Be("Others (2)");
    }

    [Fact]
    public async Task Back_and_forward_follow_the_visited_folders()
    {
        var vm = await ScannedAsync();
        vm.BackCommand.CanExecute(null).Should().BeFalse();

        vm.Pie.OpenSliceCommand.Execute(vm.Pie.Slices.Single(x => x.Label == "big"));
        vm.Pie.OpenSliceCommand.Execute(vm.Pie.Slices.Single(x => x.Label == "sub"));
        vm.Pie.Directory!.Name.Should().Be("sub");

        vm.BackCommand.Execute(null);
        vm.Pie.Directory!.Name.Should().Be("big");
        vm.BackCommand.Execute(null);
        vm.Pie.Directory!.FullPath.Should().Be(TestTrees.Root);
        vm.BackCommand.CanExecute(null).Should().BeFalse();
        vm.ForwardCommand.CanExecute(null).Should().BeTrue();

        vm.ForwardCommand.Execute(null);
        vm.Tree.SelectedRow!.Name.Should().Be("big");
        vm.Path.Should().Be(TestTrees.P("big"));
    }

    [Fact]
    public async Task New_navigation_after_back_clears_forward()
    {
        var vm = await ScannedAsync();
        vm.Pie.OpenSliceCommand.Execute(vm.Pie.Slices.Single(x => x.Label == "big"));
        vm.BackCommand.Execute(null);

        vm.Pie.OpenSliceCommand.Execute(vm.Pie.Slices.Single(x => x.Label == "small"));

        vm.ForwardCommand.CanExecute(null).Should().BeFalse();
        vm.BackCommand.Execute(null);
        vm.Pie.Directory!.FullPath.Should().Be(TestTrees.Root);
    }

    [Fact]
    public async Task Selecting_files_in_the_same_folder_adds_no_history()
    {
        var vm = await ScannedAsync();
        vm.Tree.SelectedRow = vm.Tree.Rows.Single(r => r.Name == "top.bin");

        vm.BackCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task A_new_scan_resets_the_history()
    {
        var vm = await ScannedAsync();
        vm.Pie.OpenSliceCommand.Execute(vm.Pie.Slices.Single(x => x.Label == "big"));

        await vm.ScanCommand.ExecuteAsync(null);

        vm.BackCommand.CanExecute(null).Should().BeFalse();
    }
}
