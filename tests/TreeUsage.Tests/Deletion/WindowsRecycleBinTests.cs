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
}
