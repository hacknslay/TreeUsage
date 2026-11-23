using TreeUsage.App.ViewModels;
using TreeUsage.Core.Model;
using TreeUsage.Core.Scanning;

namespace TreeUsage.Tests.App;

public class TreemapViewModelTests
{
    private static async Task<MainWindowViewModel> ScanRichAsync()
    {
        var vm = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateRichFileSystem(), LogicalSizeProvider.Instance),
            new TestTrees.FakeDriveProvider(),
            new ScanOptions())
        {
            Path = TestTrees.Root,
        };
        await vm.ScanCommand.ExecuteAsync(null);
        return vm;
    }

    [Fact]
    public async Task Folder_coloring_assigns_colors_by_top_level_rank()
    {
        var vm = await ScanRichAsync();
        var treemap = vm.Treemap;

        treemap.ColorMode.Should().Be(TreemapColorMode.Folder);
        treemap.Legend.Select(l => l.Label).Should().StartWith(["videos", "photos", "projects"]);
        treemap.Legend.Should().HaveCount(9); // 8 colors + Others (2)
        treemap.Legend[^1].Label.Should().Be("Others (2)");
        treemap.Legend[^1].ColorKind.Should().Be(ChartColorKind.Others);

        var file = treemap.Directory!.Directories.Single(d => d.Name == "photos").Directories[0].Files[0];
        treemap.ColorOf(file, topLevelIndex: 1).Should().Match<IChartColored>(c => c.ColorKind == ChartColorKind.Series && c.ColorIndex == 1);
        treemap.ColorOf(file, topLevelIndex: 9).ColorKind.Should().Be(ChartColorKind.Others);
    }

    [Fact]
    public async Task File_type_coloring_uses_largest_extensions()
    {
        var vm = await ScanRichAsync();
        var treemap = vm.Treemap;
        var version = treemap.Version;

        treemap.IsFileTypeColoring = true;

        treemap.ColorMode.Should().Be(TreemapColorMode.FileType);
        treemap.Version.Should().BeGreaterThan(version);
        treemap.Legend.Take(8).Should().OnlyContain(l => l.ColorKind == ChartColorKind.Series && l.Label.StartsWith('.'));
        treemap.Legend.Take(8).Select(l => l.Value).Should().BeInDescendingOrder();
        treemap.Legend.Sum(l => l.Value).Should().Be(treemap.Directory!.Size);

        var files = treemap.Directory.DescendantsAndSelf().SelectMany(d => d.Files).ToList();
        var mp4 = files.First(f => f.Extension == ".mp4");
        var mp4Legend = treemap.Legend.Single(l => l.Label == ".mp4");
        treemap.ColorOf(mp4, topLevelIndex: 5).ColorIndex.Should().Be(mp4Legend.ColorIndex);
        treemap.ColorOf(mp4.Parent!, topLevelIndex: 0).ColorKind.Should().Be(ChartColorKind.Others);
    }

    [Fact]
    public async Task Files_without_extension_get_a_readable_label()
    {
        var fs = new System.IO.Abstractions.TestingHelpers.MockFileSystem();
        fs.AddFile(TestTrees.P("Makefile"), new System.IO.Abstractions.TestingHelpers.MockFileData(new byte[10]));
        var vm = new MainWindowViewModel(new DiskScanner(fs, LogicalSizeProvider.Instance), new TestTrees.FakeDriveProvider(), new ScanOptions())
        {
            Path = TestTrees.Root,
        };
        await vm.ScanCommand.ExecuteAsync(null);

        vm.Treemap.ColorMode = TreemapColorMode.FileType;

        vm.Treemap.Legend.Single().Label.Should().Be(TreemapViewModel.NoExtensionLabel);
    }

    [Fact]
    public async Task Hover_text_shows_path_size_and_share()
    {
        var vm = await ScanRichAsync();
        vm.Treemap.HoverText.Should().StartWith("Point at a tile");

        vm.Treemap.HoveredNode = vm.Treemap.Directory!.Directories[0];

        vm.Treemap.HoverText.Should().Contain(TestTrees.P(vm.Treemap.Directory.Directories[0].Name)).And.Contain("%");
    }

    [Fact]
    public async Task Opening_a_folder_drills_down_all_charts()
    {
        var vm = await ScanRichAsync();
        var photos = vm.Treemap.Directory!.Directories.Single(d => d.Name == "photos");

        vm.Treemap.OpenNodeCommand.Execute(photos);

        vm.Tree.SelectedRow!.Node.Should().BeSameAs(photos);
        vm.Treemap.Directory.Should().BeSameAs(photos);
        vm.Pie.Directory.Should().BeSameAs(photos);
        vm.Treemap.Title.Should().Be("photos");
    }

    [Fact]
    public void Treemap_view_switch()
    {
        var vm = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateFileSystem(), LogicalSizeProvider.Instance), new TestTrees.FakeDriveProvider(), new ScanOptions());

        vm.IsTreemapView = true;

        vm.ChartView.Should().Be(ChartView.Treemap);
        vm.IsPieView.Should().BeFalse();
        vm.IsBarView.Should().BeFalse();
    }
}
