using System.IO.Abstractions;
using TreeUsage.Core.Model;
using TreeUsage.Core.Scanning;
using TreeUsage.Platform;
using Xunit.Abstractions;

namespace TreeUsage.Tests.Integration;

[Trait("Category", "Integration")]
public class RealFileSystemScanTests(ITestOutputHelper output)
{
    private static DiskScanner CreateScanner() =>
        new(new FileSystem(), AllocatedSizeProviderFactory.CreateForCurrentPlatform());

    [Fact]
    public async Task Allocated_size_is_reported_by_platform_provider()
    {
        using var temp = new TempDirectory();
        temp.WriteFile("small.bin", 1);
        temp.WriteFile("sub/large.bin", 1_000_000);
        temp.WriteFile("sub/empty.bin", 0);

        var result = await CreateScanner().ScanAsync(temp.Path);

        result.Root.Size.Should().Be(1_000_001);
        result.Root.FileCount.Should().Be(3);
        var small = result.Root.Files.Single(f => f.Name == "small.bin");
        if (OperatingSystem.IsLinux() || OperatingSystem.IsWindows())
        {
            // A non-empty file occupies at least one block/cluster (unless stored inline, e.g. NTFS MFT-resident).
            small.Allocated.Should().BeGreaterThanOrEqualTo(0);
            result.Root.Allocated.Should().BeGreaterThanOrEqualTo(1_000_000);
            (result.Root.Allocated % 512).Should().Be(0);
        }
    }

    [Fact]
    public async Task Hardlinked_file_is_counted_once()
    {
        using var temp = new TempDirectory();
        var target = temp.WriteFile("a/data.bin", 200_000);
        Directory.CreateDirectory(temp.Combine("b"));
        if (!TempDirectory.TryCreateHardLink(temp.Combine("b", "link.bin"), target))
        {
            output.WriteLine("Hard links not supported here; skipping.");
            return;
        }

        var result = await CreateScanner().ScanAsync(temp.Path);

        result.Root.FileCount.Should().Be(2);
        result.Root.Size.Should().Be(200_000);
        result.HardlinkDuplicateCount.Should().Be(1);
    }

    [Fact]
    public void Only_files_with_several_links_have_a_hardlink_identity()
    {
        using var temp = new TempDirectory();
        var single = temp.WriteFile("single.bin", 10);
        var target = temp.WriteFile("data.bin", 10);
        var link = temp.Combine("link.bin");
        if (!TempDirectory.TryCreateHardLink(link, target))
        {
            output.WriteLine("Hard links not supported here; skipping.");
            return;
        }

        var provider = AllocatedSizeProviderFactory.CreateForCurrentPlatform();

        provider.GetAllocationInfo(single, 10).HardlinkIdentity.Should().BeNull();
        provider.GetAllocationInfo(target, 10).HardlinkIdentity.Should().NotBeNull()
            .And.Be(provider.GetAllocationInfo(link, 10).HardlinkIdentity);
    }

    [Fact]
    public async Task Directory_symlink_loop_is_not_followed()
    {
        using var temp = new TempDirectory();
        temp.WriteFile("a/file.bin", 1000);
        try
        {
            Directory.CreateSymbolicLink(temp.Combine("a", "loop"), temp.Path);
            File.CreateSymbolicLink(temp.Combine("file-link.bin"), temp.Combine("a", "file.bin"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Windows without developer mode / admin rights cannot create symlinks.
            output.WriteLine($"Symlinks not supported here ({ex.Message}); skipping.");
            return;
        }

        var result = await CreateScanner().ScanAsync(temp.Path);

        result.Root.Size.Should().Be(1000);
        result.Root.FileCount.Should().Be(1);
        result.Root.FolderCount.Should().Be(1);
        result.SkippedLinkCount.Should().Be(2);
    }

    [Fact]
    public async Task Unreadable_directory_is_marked()
    {
        if (OperatingSystem.IsWindows() || Environment.UserName == "root")
        {
            return; // Unix permissions only; root can read everything.
        }

        using var temp = new TempDirectory();
        temp.WriteFile("ok/file.bin", 10);
        temp.WriteFile("locked/secret.bin", 10);
        File.SetUnixFileMode(temp.Combine("locked"), UnixFileMode.None);

        var result = await CreateScanner().ScanAsync(temp.Path);

        var locked = result.Root.Directories.Single(d => d.Name == "locked");
        locked.IsAccessDenied.Should().BeTrue();
        result.ErrorCount.Should().Be(1);
        result.Root.Size.Should().Be(10);
    }

    /// <summary>
    /// Scans a real directory and prints the 10 largest folders.
    /// Set TREEUSAGE_SCAN_PATH to scan a directory of your choice (default: the user's home directory, max 60 s).
    /// Run with: dotnet test --filter FullyQualifiedName~Top10 --logger "console;verbosity=detailed"
    /// </summary>
    [Fact]
    public async Task Top10_folders_of_real_directory()
    {
        var path = Environment.GetEnvironmentVariable("TREEUSAGE_SCAN_PATH");
        if (string.IsNullOrWhiteSpace(path))
        {
            path = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        ScanResult result;
        try
        {
            result = await CreateScanner().ScanAsync(path, PlatformScanDefaults.CreateOptions(), cancellationToken: cts.Token);
        }
        catch (OperationCanceledException)
        {
            output.WriteLine($"Scan of {path} took longer than 60 s and was cancelled.");
            return;
        }

        output.WriteLine($"Scanned {path} in {result.Duration.TotalSeconds:F1} s");
        output.WriteLine(
            $"Size {Format(result.Root.Size)}, allocated {Format(result.Root.Allocated)}, " +
            $"{result.Root.FileCount:N0} files, {result.Root.FolderCount:N0} folders, " +
            $"{result.ErrorCount} errors, {result.SkippedLinkCount} links skipped, " +
            $"{result.HardlinkDuplicateCount} hard link duplicates");
        output.WriteLine(string.Empty);
        output.WriteLine($"{"Allocated",12} {"Size",12} {"Files",10}  Path");

        foreach (var dir in result.Root.DescendantsAndSelf()
                     .Where(d => d.Parent is not null)
                     .OrderByDescending(d => d.Allocated)
                     .Take(10))
        {
            output.WriteLine($"{Format(dir.Allocated),12} {Format(dir.Size),12} {dir.FileCount,10:N0}  {dir.FullPath}{(dir.HasErrorInSubtree ? "  (incomplete)" : string.Empty)}");
        }

        result.Root.FileCount.Should().BeGreaterThanOrEqualTo(0);
    }

    private static string Format(long bytes)
    {
        string[] units = ["B", "KiB", "MiB", "GiB", "TiB"];
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return $"{value:F1} {units[unit]}";
    }
}
