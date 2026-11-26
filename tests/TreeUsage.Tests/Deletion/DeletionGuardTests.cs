using TreeUsage.Core.Deletion;
using TreeUsage.Platform.Trash;

namespace TreeUsage.Tests.Deletion;

public class DeletionGuardTests
{
    private static readonly ProtectedPaths Linux = PlatformProtectedPaths.Linux("/home/alice");

    private static readonly ProtectedPaths Windows = new(
        [@"C:\Users", @"C:\Users\alice"],
        [@"C:\Windows", @"C:\Program Files", @"C:\ProgramData"],
        IgnoreCase: true);

    [Theory]
    [InlineData("/home/alice/Downloads/big.iso")]
    [InlineData("/home/alice/Downloads")]
    [InlineData("/mnt/nas/backup/old")]
    [InlineData("/opt/someapp")]
    [InlineData("/usrlocal-is-not-usr/file")]
    public void Ordinary_user_data_may_be_deleted(string path) =>
        DeletionGuard.Check(path, scanRoot: "/", Linux).Should().BeNull();

    [Theory]
    [InlineData("/", "roots")]
    [InlineData("/home", "protected")]
    [InlineData("/home/alice", "protected")]
    [InlineData("/home/alice/", "protected")]
    [InlineData("/usr", "/usr")]
    [InlineData("/usr/share/doc", "/usr")]
    [InlineData("/etc/passwd", "/etc")]
    [InlineData("/var/lib/apt", "/var")]
    [InlineData("/mnt", "protected")]
    [InlineData("relative/path", "absolute")]
    [InlineData("", "absolute")]
    public void System_paths_are_blocked(string path, string reasonPart) =>
        DeletionGuard.Check(path, scanRoot: null, Linux).Should().Contain(reasonPart);

    [Fact]
    public void The_scan_root_cannot_be_deleted()
    {
        DeletionGuard.Check("/home/alice/Downloads", "/home/alice/Downloads/", Linux).Should().Contain("scanned folder");
        DeletionGuard.Check("/home/alice/Downloads/a", "/home/alice/Downloads", Linux).Should().BeNull();
    }

    [Theory]
    [InlineData(@"C:\", "roots")]
    [InlineData(@"D:\", "roots")]
    [InlineData(@"c:\windows\system32", "Windows")]
    [InlineData(@"C:\Program Files\App", "Program Files")]
    [InlineData(@"C:\USERS", "protected")]
    [InlineData(@"C:\Users\Alice", "protected")]
    [InlineData(@"\\server\share", "roots")]
    public void Windows_paths_are_blocked_case_insensitively(string path, string reasonPart) =>
        DeletionGuard.Check(path, null, Windows).Should().Contain(reasonPart);

    [Theory]
    [InlineData(@"C:\Users\alice\Downloads\setup.exe")]
    [InlineData(@"D:\Games\old")]
    [InlineData(@"C:\Program Files Old\x")]
    [InlineData(@"\\server\share\folder")]
    public void Windows_user_data_may_be_deleted(string path) =>
        DeletionGuard.Check(path, null, Windows).Should().BeNull();

    [Theory]
    [InlineData(@"C:/Windows/System32", "Windows")]
    [InlineData(@"C:\Windows.\System32", "Windows")]
    [InlineData(@"C:\Windows . ", "Windows")]
    [InlineData(@"C:\Users\alice\Downloads\..\..\..\Windows\notepad.exe", "Windows")]
    [InlineData(@"\\?\C:\Windows\System32", "Windows")]
    [InlineData(@"\\?\C:\Users\alice", "protected")]
    [InlineData(@"\\?\C:\", "roots")]
    [InlineData(@"c:", "absolute")]
    [InlineData(@"\\?\UNC\server\share", "roots")]
    public void Windows_path_tricks_do_not_bypass_the_protection(string path, string reasonPart) =>
        DeletionGuard.Check(path, null, Windows).Should().Contain(reasonPart);

    [Theory]
    [InlineData("//usr/bin", "/usr")]
    [InlineData("/home/alice/../../etc/passwd", "/etc")]
    [InlineData("/home/alice/Downloads/..", "protected")]
    [InlineData("/./usr", "/usr")]
    public void Unix_path_tricks_do_not_bypass_the_protection(string path, string reasonPart) =>
        DeletionGuard.Check(path, null, Linux).Should().Contain(reasonPart);

    [Fact]
    public void The_scan_root_is_compared_after_normalization() =>
        DeletionGuard.Check(@"C:/Data/", @"c:\data", Windows).Should().Contain("scanned folder");
}
