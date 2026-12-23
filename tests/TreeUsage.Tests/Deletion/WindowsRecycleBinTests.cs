using TreeUsage.Platform.Windows;

namespace TreeUsage.Tests.Deletion;

public class WindowsRecycleBinTests
{
    /// <summary>Runs on Windows only (CI); moves a temporary file to the recycle bin.</summary>
    [Fact]
    public void Temporary_file_is_moved_to_the_recycle_bin()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var file = Path.Combine(Path.GetTempPath(), "treeusage-recycle-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(file, "x");

        var result = new WindowsRecycleBin().MoveToTrash(file);

        result.Success.Should().BeTrue(result.Error);
        File.Exists(file).Should().BeFalse();
        result.TrashedAs.Should().Contain("$Recycle.Bin", "the file must be recycled, not deleted permanently");
        File.ReadAllText(result.TrashedAs!).Should().Be("x");
        File.Delete(result.TrashedAs!);
    }

    /// <summary>The shell would delete such a file permanently and report success.</summary>
    [Fact]
    public void File_above_the_limit_is_refused_and_kept()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var file = Path.Combine(Path.GetTempPath(), "treeusage-large-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(file, "0123456789");
        try
        {
            var result = new WindowsRecycleBin(_ => new RecycleBinLimit(10)).MoveToTrash(file);

            result.Success.Should().BeFalse();
            result.Error.Should().Contain("too large");
            File.Exists(file).Should().BeTrue();
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void Limit_of_the_temp_drive_can_be_read()
    {
        if (OperatingSystem.IsWindows())
        {
            RecycleBinCapacity.Read(Path.GetTempPath()).Should().NotBeNull();
        }
    }

    /// <summary>
    /// Files on network shares have no recycle bin. The local administrative share stands in for a network
    /// drive; without administrator rights it is not accessible and the test does nothing.
    /// </summary>
    [Fact]
    public void File_on_a_network_share_is_refused_and_kept()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var file = Path.Combine(Path.GetTempPath(), "treeusage-share-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(file, "x");
        try
        {
            var full = Path.GetFullPath(file);
            var shared = $@"\\localhost\{full[0]}$\{full[3..]}";
            if (!File.Exists(shared))
            {
                Environment.GetEnvironmentVariable("GITHUB_ACTIONS").Should().BeNull("the CI runner must be able to run this test");
                return;
            }

            var result = new WindowsRecycleBin().MoveToTrash(shared);

            result.Success.Should().BeFalse();
            result.Error.Should().Contain("Nothing was deleted");
            File.Exists(file).Should().BeTrue("a file that cannot be recycled must not be deleted");
        }
        finally
        {
            File.Delete(file);
        }
    }
}
