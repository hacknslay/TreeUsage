using TreeUsage.Core.Drives;
using TreeUsage.Platform.Drives;

namespace TreeUsage.Tests.Platform;

public class DriveFilterTests
{
    private static DriveModel Drive(string root, string format, long total = 1000) =>
        new(root, root, format, DriveKind.Fixed, total, 100);

    [Theory]
    [InlineData("/", "ext4", true)]
    [InlineData("/home", "btrfs", true)]
    [InlineData("/mnt/nas", "cifs", true)]
    [InlineData("/run/media/user/USB", "vfat", true)]
    [InlineData("/proc", "proc", false)]
    [InlineData("/sys/firmware/efi/efivars", "efivarfs", false)]
    [InlineData("/run", "tmpfs", false)]
    [InlineData("/dev/shm", "tmpfs", false)]
    [InlineData("/run/user/1000", "ext4", false)]
    [InlineData("/boot/efi", "vfat", false)]
    [InlineData("/snap/core/123", "squashfs", false)]
    public void Linux_hides_pseudo_and_system_mounts(string root, string format, bool expected) =>
        DriveFilter.ShouldInclude(Drive(root, format), isLinux: true).Should().Be(expected);

    [Fact]
    public void Drives_without_size_are_hidden() =>
        DriveFilter.ShouldInclude(Drive(@"D:\", "NTFS", total: 0), isLinux: false).Should().BeFalse();

    [Fact]
    public void Windows_drives_are_shown() =>
        DriveFilter.ShouldInclude(Drive(@"C:\", "NTFS"), isLinux: false).Should().BeTrue();

    [Fact]
    public void Mounts_listed_twice_are_shown_once()
    {
        var drives = new[]
        {
            Drive("/", "ext4"),
            Drive("/mnt/nas_data", "cifs"),
            Drive("/mnt/nas_data/", "cifs"),
            Drive("/mnt/nas_home", "cifs"),
        };

        DriveFilter.RemoveDuplicates(drives, ignoreCase: false).Select(d => d.RootPath)
            .Should().Equal("/", "/mnt/nas_data", "/mnt/nas_home");
        DriveFilter.RemoveDuplicates([Drive(@"C:\", "NTFS"), Drive(@"c:\", "NTFS")], ignoreCase: true).Should().HaveCount(1);
    }
}
