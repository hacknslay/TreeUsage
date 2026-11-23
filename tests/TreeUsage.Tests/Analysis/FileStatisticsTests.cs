using System.IO.Abstractions.TestingHelpers;
using TreeUsage.Core.Analysis;
using TreeUsage.Core.Model;
using TreeUsage.Core.Scanning;
using XFS = System.IO.Abstractions.TestingHelpers.MockUnixSupport;

namespace TreeUsage.Tests.Analysis;

public class FileStatisticsTests
{
    private static readonly string Root = XFS.Path(@"C:\data");
    private static readonly DateTime Now = new(2026, 11, 23, 12, 0, 0, DateTimeKind.Utc);

    private static string P(params string[] parts) => Path.Combine([Root, .. parts]);

    private static MockFileData File(int size, int ageDays) =>
        new(new byte[size]) { LastWriteTime = Now.AddDays(-ageDays) };

    private sealed class HardlinkProvider(string duplicateOf, string duplicate) : IAllocatedSizeProvider
    {
        public FileAllocationInfo GetAllocationInfo(string path, long logicalSize)
        {
            var id = path == duplicateOf || path == duplicate ? new FileIdentity(1, 1) : (FileIdentity?)null;
            return new FileAllocationInfo(logicalSize, id);
        }
    }

    private static async Task<DirectoryNode> ScanAsync(MockFileSystem fs, IAllocatedSizeProvider? provider = null) =>
        (await new DiskScanner(fs, provider ?? LogicalSizeProvider.Instance).ScanAsync(Root, new ScanOptions { MaxDegreeOfParallelism = 1 })).Root;

    private static MockFileSystem Sample()
    {
        var fs = new MockFileSystem();
        fs.AddFile(P("a.JPG"), File(300, 1));
        fs.AddFile(P("photos", "b.jpg"), File(200, 20));
        fs.AddFile(P("photos", "deep", "c.jpg"), File(100, 400));
        fs.AddFile(P("docs", "d.pdf"), File(1000, 2000));
        fs.AddFile(P("docs", "Makefile"), File(50, 60));
        fs.AddFile(P("docs", "empty.txt"), File(0, 3));
        return fs;
    }

    [Fact]
    public async Task Extensions_are_grouped_case_insensitively_and_sorted_by_size()
    {
        var root = await ScanAsync(Sample());

        var stats = FileStatistics.ByExtension(root);

        stats.Select(s => s.Extension).Should().Equal(".pdf", ".jpg", string.Empty, ".txt");
        stats[1].Should().Be(new ExtensionStat(".jpg", 3, 600, 600));
        stats[2].FileCount.Should().Be(1);
        stats[3].Size.Should().Be(0);
        stats.Sum(s => s.FileCount).Should().Be(6);
        stats.Sum(s => s.Size).Should().Be(root.Size);
    }

    [Fact]
    public async Task Hardlink_duplicates_add_no_bytes()
    {
        var fs = new MockFileSystem();
        fs.AddFile(P("x", "one.bin"), File(500, 1));
        fs.AddFile(P("y", "two.bin"), File(500, 1));
        var root = await ScanAsync(fs, new HardlinkProvider(P("x", "one.bin"), P("y", "two.bin")));

        FileStatistics.ByExtension(root).Single().Should().Be(new ExtensionStat(".bin", 2, 500, 500));
        FileStatistics.TopFiles(root, 10, f => f.EffectiveSize).Should().ContainSingle();
    }

    [Fact]
    public async Task Files_are_assigned_to_age_buckets()
    {
        var fs = Sample();
        fs.AddFile(P("future.txt"), new MockFileData(new byte[7]) { LastWriteTime = Now.AddDays(3) });
        var root = await ScanAsync(fs);

        var stats = FileStatistics.ByAge(root, Now);

        stats.Should().HaveCount(FileStatistics.DefaultAgeBuckets.Count);
        stats.Select(s => s.FileCount).Should().Equal(3, 1, 1, 0, 0, 1, 0, 0, 1);
        stats[0].Size.Should().Be(300 + 0 + 7, "1 day, 3 days and the future file are the youngest");
        stats[8].Size.Should().Be(1000);
        stats.Sum(s => s.FileCount).Should().Be(7);
    }

    [Fact]
    public async Task Bucket_bounds_are_inclusive_below_and_exclusive_above()
    {
        var fs = new MockFileSystem();
        fs.AddFile(P("exactly-7-days.txt"), File(1, 7));
        var root = await ScanAsync(fs);

        FileStatistics.ByAge(root, Now)[1].FileCount.Should().Be(1);
    }

    [Fact]
    public async Task Top_files_are_the_largest_first()
    {
        var root = await ScanAsync(Sample());

        var top = FileStatistics.TopFiles(root, 3, f => f.EffectiveSize);

        top.Select(f => f.Name).Should().Equal("d.pdf", "a.JPG", "b.jpg");
        FileStatistics.TopFiles(root, 100, f => f.EffectiveSize).Should().HaveCount(5, "empty files are left out");
        FileStatistics.TopFiles(root, 0, f => f.EffectiveSize).Should().BeEmpty();
    }

    [Fact]
    public async Task Top_files_handle_many_files()
    {
        var fs = new MockFileSystem();
        for (var i = 1; i <= 500; i++)
        {
            fs.AddFile(P($"d{i % 7}", $"f{i:D3}.bin"), File(i, 1));
        }

        var root = await ScanAsync(fs);

        FileStatistics.TopFiles(root, 5, f => f.EffectiveSize).Select(f => f.Size).Should().Equal(500, 499, 498, 497, 496);
    }

    [Fact]
    public async Task Newest_modification_is_found_in_subfolders()
    {
        var root = await ScanAsync(Sample());

        FileStatistics.NewestModification(root).Should().Be(Now.AddDays(-1));
        FileStatistics.NewestModification(root.Directories.Single(d => d.Name == "docs")).Should().Be(Now.AddDays(-3));
    }

    [Fact]
    public async Task Cancellation_is_honored()
    {
        var fs = new MockFileSystem();
        for (var i = 0; i < 10_000; i++)
        {
            fs.AddFile(P($"f{i}.bin"), File(1, 1));
        }

        var root = await ScanAsync(fs);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var act = () => FileStatistics.ByExtension(root, cts.Token);

        act.Should().Throw<OperationCanceledException>();
    }
}
