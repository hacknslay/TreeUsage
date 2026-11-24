using System.Collections.Specialized;
using System.Diagnostics;
using System.IO.Abstractions.TestingHelpers;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Microsoft.Data.Sqlite;
using TreeUsage.App.ViewModels;
using TreeUsage.Charts.Treemap;
using TreeUsage.Core.Analysis;
using TreeUsage.Core.Model;
using TreeUsage.Core.Scanning;
using TreeUsage.Data.History;
using XFS = System.IO.Abstractions.TestingHelpers.MockUnixSupport;

namespace TreeUsage.Tests.Scanning;

/// <summary>
/// Hardening for large scans: very wide folders and very deep trees must neither overflow the stack
/// nor make the tree list quadratic. Limits are generous so the tests stay stable on slow CI machines.
/// </summary>
public sealed class LargeTreeTests : IDisposable
{
    private const int WideFileCount = 200_000;

    // Linux allows 4096 characters per path, i.e. about 2000 levels with one letter names.
    private const int DeepLevels = 2_000;

    private static readonly DateTime Now = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "treeusage-large-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static DirectoryNode BuildWide(int files)
    {
        var root = new DirectoryNode("/wide", "/wide", parent: null);
        for (var i = 0; i < files; i++)
        {
            root.AddFile(new FileNode($"file{i}.dat", root, (i % 5000) + 1, 4096, Now.AddDays(-(i % 400))));
        }

        root.RecalculateSubtree();
        return root;
    }

    private static (DirectoryNode Root, DirectoryNode Deepest) BuildDeep(int levels)
    {
        var root = new DirectoryNode("/deep", "/deep", parent: null);
        var current = root;
        for (var i = 0; i < levels; i++)
        {
            var child = new DirectoryNode("d", current.FullPath + "/d", current);
            current.AddDirectory(child);
            current.AddFile(new FileNode($"f{i}.bin", current, 2 * 1024 * 1024, 2 * 1024 * 1024, Now));
            current = child;
        }

        current.AddFile(new FileNode("bottom.bin", current, 10, 4096, Now));
        root.RecalculateSubtree();
        return (root, current);
    }

    [Fact]
    public async Task Scanner_handles_a_deep_chain_and_a_wide_folder()
    {
        var root = XFS.Path(@"C:\data");
        var fs = new MockFileSystem();
        var deep = Path.Combine(root, "deep");
        for (var i = 0; i < 300; i++)
        {
            deep = Path.Combine(deep, "d");
        }

        fs.AddFile(Path.Combine(deep, "bottom.bin"), new MockFileData(new byte[10]));
        for (var i = 0; i < 5_000; i++)
        {
            fs.AddFile(Path.Combine(root, "wide", $"f{i}.bin"), new MockFileData(new byte[1]));
        }

        var result = await new DiskScanner(fs, new FakeAllocatedSizeProvider()).ScanAsync(root);

        result.Root.FileCount.Should().Be(5_001);
        result.Root.FolderCount.Should().Be(1 + 300 + 1);
        result.ErrorCount.Should().Be(0);
    }

    [Fact]
    public void Deep_tree_totals_statistics_and_layout_do_not_recurse()
    {
        var (root, deepest) = BuildDeep(DeepLevels);

        root.FolderCount.Should().Be(DeepLevels);
        root.FileCount.Should().Be(DeepLevels + 1);
        root.DescendantsAndSelf().Count().Should().Be(DeepLevels + 1);
        FileStatistics.TopFiles(root, 10, f => f.Size).Should().HaveCount(10);
        FileStatistics.ByExtension(root).Should().ContainSingle().Which.FileCount.Should().Be(DeepLevels + 1);

        var cells = TreemapLayout.LayoutNested<FileSystemNode>(
            root,
            n => n.Size,
            n => n is DirectoryNode d ? d.Children : [],
            new LayoutRect(0, 0, 1600, 1000));
        cells.Should().NotBeEmpty();
        cells.Max(c => c.Depth).Should().BeLessThan(new TreemapOptions().MaxDepth);

        deepest.Parent.Should().NotBeNull();
    }

    [Fact]
    public void Tree_selects_the_deepest_folder_of_a_deep_tree()
    {
        var (root, deepest) = BuildDeep(DeepLevels);
        var tree = new DirectoryTreeViewModel();
        tree.Load(root);

        tree.SelectNode(deepest).Should().BeTrue();

        tree.SelectedRow!.Node.Should().BeSameAs(deepest);
        tree.SelectedRow.Depth.Should().Be(DeepLevels);
    }

    [Fact]
    public void Expanding_a_huge_folder_raises_one_notification_and_is_fast()
    {
        var root = BuildWide(WideFileCount);
        var tree = new DirectoryTreeViewModel();
        tree.Load(root);
        tree.Rows.Should().HaveCount(WideFileCount + 1);

        var rootRow = tree.Rows[0];
        var events = new List<NotifyCollectionChangedEventArgs>();
        tree.Rows.CollectionChanged += (_, e) => events.Add(e);

        var watch = Stopwatch.StartNew();
        tree.Collapse(rootRow);
        tree.Expand(rootRow);
        watch.Stop();

        tree.Rows.Should().HaveCount(WideFileCount + 1);
        events.Select(e => e.Action).Should().Equal(NotifyCollectionChangedAction.Remove, NotifyCollectionChangedAction.Add);
        events[0].OldItems!.Count.Should().Be(WideFileCount);
        events[1].NewItems!.Count.Should().Be(WideFileCount);
        events[1].NewStartingIndex.Should().Be(1);
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void Statistics_of_a_huge_folder()
    {
        var root = BuildWide(WideFileCount);

        FileStatistics.ByAge(root, Now).Sum(b => b.FileCount).Should().Be(WideFileCount);
        FileStatistics.TopFiles(root, 100, f => f.Size).Should().HaveCount(100);
    }

    [Fact]
    public void History_saves_a_deep_tree()
    {
        var (root, _) = BuildDeep(DeepLevels);
        var repo = new SqliteHistoryRepository(Path.Combine(_dir, "history.db"));

        var id = repo.Save(new ScanResult(root, Now, TimeSpan.FromSeconds(1), 0, 0, 0));

        // Every level holds at least 2 MiB, so all folders pass the 1 MiB minimum.
        repo.Folders(id).Should().HaveCount(DeepLevels);
    }

    [AvaloniaFact]
    public void List_control_accepts_range_notifications()
    {
        var items = new RangeObservableCollection<string>(Enumerable.Range(0, 10).Select(i => $"row {i}"));
        var list = new ListBox { ItemsSource = items, Height = 300 };
        var window = new Window { Content = list, Width = 300, Height = 300 };
        window.Show();

        items.InsertRange(5, Enumerable.Range(0, 50_000).Select(i => $"new {i}").ToList());
        list.ScrollIntoView(items.Count - 1);
        window.UpdateLayout();
        items.RemoveRange(5, 50_000);
        window.UpdateLayout();

        items.Should().HaveCount(10);
        list.GetRealizedContainers().Count().Should().BeLessThan(50);
        window.Close();
    }
}
