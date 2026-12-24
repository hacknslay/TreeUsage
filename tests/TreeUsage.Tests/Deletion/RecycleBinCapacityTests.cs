using TreeUsage.Platform.Windows;
using TreeUsage.Tests.Integration;

namespace TreeUsage.Tests.Deletion;

public class RecycleBinCapacityTests
{
    private const long MiB = 1024 * 1024;
    private const long GiB = 1024 * MiB;

    [Theory]
    [InlineData(5 * MiB, true)]
    [InlineData((100 * MiB) - 1, true)]
    [InlineData(100 * MiB, false)]
    [InlineData(500 * MiB, false)]
    public void Only_items_below_the_limit_fit(long size, bool fits)
    {
        var reason = RecycleBinCapacity.Check(size, new RecycleBinLimit(100 * MiB));

        (reason is null).Should().Be(fits);
        if (!fits)
        {
            reason.Should().Contain("too large").And.Contain("Nothing was deleted");
        }
    }

    [Fact]
    public void Turned_off_recycle_bin_refuses_even_empty_files() =>
        RecycleBinCapacity.Check(0, new RecycleBinLimit(0)).Should().Contain("turned off");

    [Fact]
    public void Unknown_limit_refuses() =>
        RecycleBinCapacity.Check(1, null).Should().Contain("Nothing was deleted");

    [Fact]
    public void Default_limit_matches_the_value_windows_chooses()
    {
        // Measured on Windows 11 with a 78.9 GiB volume: MaxCapacity = 6088 MiB.
        var limit = RecycleBinCapacity.DefaultMaxBytes((long)(78.9 * GiB));

        (limit / (double)MiB).Should().BeApproximately(6088, 5);
    }

    [Fact]
    public void Settings_are_combined_to_a_limit()
    {
        RecycleBinCapacity.FromSettings(100 * GiB, 100, turnedOff: false, policyPercent: null).MaxBytes.Should().Be(100 * MiB);
        RecycleBinCapacity.FromSettings(100 * GiB, 100, turnedOff: true, policyPercent: null).MaxBytes.Should().Be(0);
        RecycleBinCapacity.FromSettings(100 * GiB, null, turnedOff: false, policyPercent: null).MaxBytes.Should().Be(7 * GiB);
        RecycleBinCapacity.FromSettings(100 * GiB, null, turnedOff: false, policyPercent: 1).MaxBytes.Should().Be(GiB);
    }

    [Fact]
    public void Folder_size_includes_subfolders()
    {
        using var temp = new TempDirectory();
        var root = Path.Combine(temp.Path, "measured");
        Directory.CreateDirectory(Path.Combine(root, "sub"));
        File.WriteAllBytes(Path.Combine(root, "a.bin"), new byte[1000]);
        File.WriteAllBytes(Path.Combine(root, "sub", "b.bin"), new byte[234]);

        RecycleBinCapacity.Measure(root).Should().Be(1234);
        RecycleBinCapacity.Measure(Path.Combine(root, "a.bin")).Should().Be(1000);
    }
}
