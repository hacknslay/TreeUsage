using System.IO.Abstractions.TestingHelpers;
using XFS = System.IO.Abstractions.TestingHelpers.MockUnixSupport;
using TreeUsage.Core.Model;
using TreeUsage.Core.Scanning;

namespace TreeUsage.Tests.Scanning;

public class DiskScannerTests
{
    private static readonly string Root = XFS.Path(@"C:\data");

    private static string P(params string[] parts) => Path.Combine([Root, .. parts]);

    private static MockFileSystem CreateTree()
    {
        var fs = new MockFileSystem();
        fs.AddFile(P("root.bin"), new MockFileData(new byte[100]));
        fs.AddFile(P("a", "a1.bin"), new MockFileData(new byte[1000]));
        fs.AddFile(P("a", "a2.bin"), new MockFileData(new byte[5000]));
        fs.AddFile(P("a", "deep", "d.bin"), new MockFileData(new byte[10]));
        fs.AddFile(P("b", "b1.bin"), new MockFileData(Array.Empty<byte>()));
        fs.AddDirectory(P("empty"));
        return fs;
    }

    private static DirectoryNode Dir(DirectoryNode parent, string name) =>
        parent.Directories.Single(d => d.Name == name);

    [Fact]
    public async Task Sums_sizes_and_counts_recursively()
    {
        var scanner = new DiskScanner(CreateTree(), new FakeAllocatedSizeProvider { BlockSize = 4096 });

        var result = await scanner.ScanAsync(Root);

        var root = result.Root;
        root.Size.Should().Be(100 + 1000 + 5000 + 10 + 0);
        root.Allocated.Should().Be(4096 + 4096 + 8192 + 4096 + 0);
        root.FileCount.Should().Be(5);
        root.FolderCount.Should().Be(4); // a, a/deep, b, empty

        var a = Dir(root, "a");
        a.Size.Should().Be(6010);
        a.FileCount.Should().Be(3);
        a.FolderCount.Should().Be(1);
        a.FullPath.Should().Be(P("a"));
        Dir(a, "deep").Files.Single().FullPath.Should().Be(P("a", "deep", "d.bin"));

        Dir(root, "empty").Size.Should().Be(0);
        result.ErrorCount.Should().Be(0);
        root.HasErrorInSubtree.Should().BeFalse();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    public async Task Result_is_independent_of_parallelism(int parallelism)
    {
        var fs = new MockFileSystem();
        for (var i = 0; i < 20; i++)
        {
            for (var j = 0; j < 10; j++)
            {
                fs.AddFile(P($"d{i}", $"s{j}", "f.bin"), new MockFileData(new byte[i + j + 1]));
            }
        }

        var scanner = new DiskScanner(fs, LogicalSizeProvider.Instance);

        var result = await scanner.ScanAsync(Root, new ScanOptions { MaxDegreeOfParallelism = parallelism });

        result.Root.FileCount.Should().Be(200);
        result.Root.FolderCount.Should().Be(220);
        result.Root.Size.Should().Be(Enumerable.Range(0, 20).Sum(i => Enumerable.Range(0, 10).Sum(j => i + j + 1)));
        result.Root.Allocated.Should().Be(result.Root.Size);
    }

    [Fact]
    public async Task Reports_progress()
    {
        var reports = new List<ScanProgress>();
        var progress = new SynchronousProgress<ScanProgress>(reports.Add);
        var scanner = new DiskScanner(CreateTree(), LogicalSizeProvider.Instance);

        await scanner.ScanAsync(Root, progress: progress);

        reports.Should().NotBeEmpty();
        var last = reports[^1];
        last.FilesScanned.Should().Be(5);
        last.FoldersScanned.Should().Be(5); // including the root
        last.BytesScanned.Should().Be(6110);
    }

    [Fact]
    public async Task Cancellation_before_start_throws()
    {
        var scanner = new DiskScanner(CreateTree(), LogicalSizeProvider.Instance);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var act = () => scanner.ScanAsync(Root, cancellationToken: cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Cancellation_during_scan_throws_and_stops_scanning()
    {
        var fs = new MockFileSystem();
        for (var i = 0; i < 200; i++)
        {
            fs.AddFile(P($"d{i}", "f.bin"), new MockFileData(new byte[1]));
        }

        using var cts = new CancellationTokenSource();
        var seen = 0;
        var provider = new FakeAllocatedSizeProvider
        {
            OnFile = _ =>
            {
                if (Interlocked.Increment(ref seen) == 10)
                {
                    cts.Cancel();
                }
            },
        };
        var scanner = new DiskScanner(fs, provider);

        var act = () => scanner.ScanAsync(Root, new ScanOptions { MaxDegreeOfParallelism = 2 }, cancellationToken: cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        Volatile.Read(ref seen).Should().BeLessThan(200);
    }

    [Fact]
    public async Task Locked_directory_is_marked_and_scan_continues()
    {
        var locked = P("a");
        var fs = new LockedDirectoryFileSystem(CreateTree(), locked);
        var scanner = new DiskScanner(fs, LogicalSizeProvider.Instance);

        var result = await scanner.ScanAsync(Root);

        var a = Dir(result.Root, "a");
        a.HasError.Should().BeTrue();
        a.IsAccessDenied.Should().BeTrue();
        a.Error.Should().Contain("denied");
        a.Size.Should().Be(0);
        result.ErrorCount.Should().Be(1);
        result.Root.HasErrorInSubtree.Should().BeTrue();
        result.Root.HasError.Should().BeFalse();
        result.Root.Size.Should().Be(100); // root.bin + empty b1.bin
        Dir(result.Root, "b").HasError.Should().BeFalse();
    }

    [Fact]
    public async Task Symlink_loop_is_not_followed()
    {
        var fs = CreateTree();
        fs.File.CreateSymbolicLink(P("a", "loop"), Root);
        fs.File.CreateSymbolicLink(P("link.bin"), P("a", "a2.bin"));
        var scanner = new DiskScanner(fs, LogicalSizeProvider.Instance);

        var result = await scanner.ScanAsync(Root);

        result.Root.Size.Should().Be(6110);
        result.Root.FileCount.Should().Be(5);
        result.SkippedLinkCount.Should().Be(2);
    }

    [Fact]
    public async Task Hardlinks_are_counted_once()
    {
        var fs = CreateTree();
        fs.AddFile(P("b", "hard.bin"), new MockFileData(new byte[5000]));
        var provider = new FakeAllocatedSizeProvider { BlockSize = 1 };
        var identity = new FileIdentity(1, 42);
        provider.AddHardlink(P("a", "a2.bin"), identity);
        provider.AddHardlink(P("b", "hard.bin"), identity);
        var scanner = new DiskScanner(fs, provider);

        var result = await scanner.ScanAsync(Root);

        result.Root.Size.Should().Be(6110);
        result.Root.Allocated.Should().Be(6110);
        result.Root.FileCount.Should().Be(6);
        result.HardlinkDuplicateCount.Should().Be(1);
        result.Root.DescendantsAndSelf().SelectMany(d => d.Files).Count(f => f.IsHardlinkDuplicate).Should().Be(1);
    }

    [Fact]
    public async Task Excluded_paths_are_skipped_but_root_is_always_scanned()
    {
        var scanner = new DiskScanner(CreateTree(), LogicalSizeProvider.Instance);
        var options = new ScanOptions { ExcludedPaths = [P("a") + Path.DirectorySeparatorChar, Root] };

        var result = await scanner.ScanAsync(Root, options);

        result.Root.Directories.Select(d => d.Name).Should().BeEquivalentTo(["b", "empty"]);
        result.Root.Size.Should().Be(100);
    }

    [Fact]
    public async Task Missing_root_throws()
    {
        var scanner = new DiskScanner(new MockFileSystem(), LogicalSizeProvider.Instance);

        var act = () => scanner.ScanAsync(P("missing"));

        await act.Should().ThrowAsync<DirectoryNotFoundException>();
    }

    private sealed class SynchronousProgress<T>(Action<T> handler) : IProgress<T>
    {
        private readonly object _lock = new();

        public void Report(T value)
        {
            lock (_lock)
            {
                handler(value);
            }
        }
    }

    [Fact]
    public async Task RemoveChild_updates_totals_of_all_ancestors()
    {
        var scanner = new DiskScanner(CreateTree(), LogicalSizeProvider.Instance);
        var root = (await scanner.ScanAsync(Root)).Root;
        var a = Dir(root, "a");
        var deep = Dir(a, "deep");

        a.RemoveChild(deep).Should().BeTrue();

        a.Size.Should().Be(6000);
        a.FileCount.Should().Be(2);
        a.FolderCount.Should().Be(0);
        root.Size.Should().Be(6100);
        root.FileCount.Should().Be(4);
        root.FolderCount.Should().Be(3);

        a.RemoveChild(a.Files.Single(f => f.Name == "a2.bin")).Should().BeTrue();
        root.Size.Should().Be(1100);
        a.RemoveChild(deep).Should().BeFalse("already removed");
    }
}
