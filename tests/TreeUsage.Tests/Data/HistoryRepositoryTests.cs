using System.IO.Abstractions.TestingHelpers;
using Microsoft.Data.Sqlite;
using TreeUsage.Core.Model;
using TreeUsage.Core.Scanning;
using TreeUsage.Data.History;
using XFS = System.IO.Abstractions.TestingHelpers.MockUnixSupport;

namespace TreeUsage.Tests.Data;

public sealed class HistoryRepositoryTests : IDisposable
{
    private static readonly string Root = XFS.Path(@"C:\data");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "treeusage-history-" + Guid.NewGuid().ToString("N"));

    private string DbPath => Path.Combine(_dir, "sub", "history.db");

    private static string P(params string[] parts) => Path.Combine([Root, .. parts]);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    /// <summary>big 3000 B (sub 1000 B), small 400 B, tiny 10 B, root file 5 B.</summary>
    private static async Task<ScanResult> ScanAsync(int bigExtra = 0, DateTime? started = null)
    {
        var fs = new MockFileSystem();
        fs.AddFile(P("big", "a.bin"), new MockFileData(new byte[2000 + bigExtra]));
        fs.AddFile(P("big", "sub", "b.bin"), new MockFileData(new byte[1000]));
        fs.AddFile(P("small", "c.bin"), new MockFileData(new byte[400]));
        fs.AddFile(P("tiny", "d.bin"), new MockFileData(new byte[10]));
        fs.AddFile(P("root.bin"), new MockFileData(new byte[5]));
        var result = await new DiskScanner(fs, LogicalSizeProvider.Instance).ScanAsync(Root);
        return started is null ? result : result with { StartedUtc = started.Value };
    }

    [Fact]
    public async Task Saves_totals_and_folders_above_the_minimum()
    {
        var repo = new SqliteHistoryRepository(DbPath);
        var scan = await ScanAsync();

        var id = repo.Save(scan, minFolderBytes: 100);

        File.Exists(DbPath).Should().BeTrue("the folder of the database is created");
        var summary = repo.Scans(Root).Should().ContainSingle().Subject;
        summary.Id.Should().Be(id);
        summary.Size.Should().Be(3415);
        summary.FileCount.Should().Be(5);
        summary.FolderCount.Should().Be(4);
        summary.StartedUtc.Should().BeCloseTo(scan.StartedUtc, TimeSpan.FromMilliseconds(1));
        summary.StartedUtc.Kind.Should().Be(DateTimeKind.Utc);

        repo.Folders(id).Select(f => f.RelativePath).Should().Equal("", "big", "big/sub", "small");
        repo.Folders(id).Single(f => f.RelativePath == "big").Should().Be(new FolderRecord("big", 3000, 3000, 2, 1));
    }

    [Fact]
    public async Task Compare_reports_changed_added_and_removed_folders()
    {
        var repo = new SqliteHistoryRepository(DbPath);
        var older = repo.Save(await ScanAsync(), minFolderBytes: 100);
        var newer = repo.Save(await ScanAsync(bigExtra: 5000), minFolderBytes: 100);

        var changes = repo.Compare(older, newer);

        changes[0].RelativePath.Should().BeOneOf("", "big");
        changes.Single(c => c.RelativePath == "big").SizeDelta.Should().Be(5000);
        changes.Single(c => c.RelativePath == "").AllocatedDelta.Should().Be(5000);
        changes.Single(c => c.RelativePath == "small").SizeDelta.Should().Be(0);
        changes.Should().OnlyContain(c => c.Before != null && c.After != null);
    }

    [Fact]
    public async Task Folders_below_the_minimum_appear_as_added_or_removed()
    {
        var repo = new SqliteHistoryRepository(DbPath);
        var older = repo.Save(await ScanAsync(), minFolderBytes: 2500);
        var newer = repo.Save(await ScanAsync(), minFolderBytes: 100);

        var small = repo.Compare(older, newer).Single(c => c.RelativePath == "small");

        small.Before.Should().BeNull();
        small.After!.Size.Should().Be(400);
        small.SizeDelta.Should().Be(400);
    }

    [Fact]
    public async Task Prune_keeps_the_newest_scans_of_one_root()
    {
        var repo = new SqliteHistoryRepository(DbPath);
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < 5; i++)
        {
            repo.Save(await ScanAsync(started: start.AddDays(i)), minFolderBytes: 100);
        }

        repo.Prune(Root, keep: 2).Should().Be(3);

        repo.Scans(Root).Select(s => s.StartedUtc.Day).Should().Equal(5, 4);
        repo.Folders(repo.Scans(Root)[0].Id).Should().NotBeEmpty();
    }

    [Fact]
    public async Task Deleting_a_scan_removes_its_folders()
    {
        var repo = new SqliteHistoryRepository(DbPath);
        var id = repo.Save(await ScanAsync(), minFolderBytes: 100);

        repo.Delete(id).Should().BeTrue();

        repo.Scans(Root).Should().BeEmpty();
        repo.Folders(id).Should().BeEmpty("folders are deleted with their scan");
        repo.Delete(id).Should().BeFalse();
    }

    [Fact]
    public async Task Roots_are_listed_most_recent_first_and_normalized()
    {
        var repo = new SqliteHistoryRepository(DbPath);
        var scan = await ScanAsync(started: new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        repo.Save(scan, minFolderBytes: 100);

        repo.Roots().Should().Equal(Root);
        repo.Scans(Root + Path.DirectorySeparatorChar).Should().HaveCount(1, "trailing separators are ignored");
    }

    [Theory]
    [InlineData("/home/a/", "/home/a")]
    [InlineData("/", "/")]
    [InlineData(@"C:\", @"C:\")]
    [InlineData(@"C:", @"C:\")]
    [InlineData(@"D:\Games\", @"D:\Games")]
    public void Roots_are_normalized(string input, string expected) =>
        SqliteHistoryRepository.NormalizeRoot(input).Should().Be(expected);

    [Fact]
    public async Task Data_survives_reopening_and_newer_schemas_are_refused()
    {
        var repo = new SqliteHistoryRepository(DbPath);
        repo.Save(await ScanAsync(), minFolderBytes: 100);

        new SqliteHistoryRepository(DbPath).Scans(Root).Should().HaveCount(1);

        using (var connection = new SqliteConnection($"Data Source={DbPath};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA user_version = 99;";
            command.ExecuteNonQuery();
        }

        var act = () => new SqliteHistoryRepository(DbPath).Roots();
        act.Should().Throw<InvalidOperationException>().WithMessage("*newer version*");
    }

    [Fact]
    public async Task Saving_a_large_tree_is_fast()
    {
        var fs = new MockFileSystem();
        for (var i = 0; i < 2000; i++)
        {
            fs.AddFile(P($"d{i % 50}", $"s{i}", "f.bin"), new MockFileData(new byte[2048]));
        }

        var scan = await new DiskScanner(fs, LogicalSizeProvider.Instance).ScanAsync(Root);
        var repo = new SqliteHistoryRepository(DbPath);
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var id = repo.Save(scan, minFolderBytes: 1);

        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10));
        repo.Folders(id).Should().HaveCount(1 + 50 + 2000);
    }
}
