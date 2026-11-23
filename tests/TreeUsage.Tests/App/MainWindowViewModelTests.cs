using TreeUsage.App.ViewModels;
using TreeUsage.Core.Drives;
using TreeUsage.Core.Scanning;

namespace TreeUsage.Tests.App;

public class MainWindowViewModelTests
{
    private static MainWindowViewModel Create(params DriveModel[] drives) =>
        new(
            new DiskScanner(TestTrees.CreateFileSystem(), new TestTrees.BlockSizeProvider(4096)),
            new TestTrees.FakeDriveProvider(drives),
            new ScanOptions());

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
        vm.SelectedSummary.Should().Contain(TestTrees.Root);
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
}
