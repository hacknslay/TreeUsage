using TreeUsage.Core.Paths;
using TreeUsage.Platform.Windows;

namespace TreeUsage.Tests.Paths;

public class PathNormalizerTests
{
    [Theory]
    [InlineData("/", "/")]
    [InlineData("/home/alice/", "/home/alice")]
    [InlineData("//usr//bin/", "/usr/bin")]
    [InlineData("/home/alice/../../usr/./lib", "/usr/lib")]
    [InlineData("/..", "/")]
    [InlineData("/data/name. ", "/data/name. ")]
    public void Unix_paths(string input, string expected) =>
        PathNormalizer.NormalizeForComparison(input).Should().Be(expected);

    [Theory]
    [InlineData(@"C:\", @"C:\")]
    [InlineData(@"c:", @"C:\")]
    [InlineData(@"C:/Windows/System32", @"C:\Windows\System32")]
    [InlineData(@"C:\Windows\", @"C:\Windows")]
    [InlineData(@"C:\Windows.\System32", @"C:\Windows\System32")]
    [InlineData(@"C:\Windows . ", @"C:\Windows")]
    [InlineData(@"C:\Users\alice\..\..\Windows", @"C:\Windows")]
    [InlineData(@"C:\..\..\Windows", @"C:\Windows")]
    [InlineData(@"\\?\C:\Windows\System32", @"C:\Windows\System32")]
    [InlineData(@"\\.\C:\Windows", @"C:\Windows")]
    [InlineData(@"\\?\UNC\server\share\dir", @"\\server\share\dir")]
    [InlineData(@"\\server\share\", @"\\server\share")]
    [InlineData(@"//server/share/dir/../x", @"/server/share/x")]
    [InlineData(@"\\server\share\..\..\other", @"\\server\share\other")]
    public void Windows_paths(string input, string expected) =>
        PathNormalizer.NormalizeForComparison(input).Should().Be(expected);

    [Theory]
    [InlineData("  /home/alice  ", false, "/home/alice")]
    [InlineData("\"/home/alice/My Files\"", false, "/home/alice/My Files")]
    [InlineData("C:", true, @"C:\")]
    [InlineData("d:", true, @"d:\")]
    [InlineData("\"C:\\Program Files\\App\" ", true, @"C:\Program Files\App")]
    [InlineData("C:/Users/alice", true, @"C:\Users\alice")]
    [InlineData("C:", false, "C:")]
    [InlineData(@"\\server\share", true, @"\\server\share")]
    public void User_input(string input, bool windows, string expected) =>
        PathNormalizer.NormalizeUserInput(input, windows).Should().Be(expected);

    [Fact]
    public void Shell_path_drops_the_extended_prefix()
    {
        ShellPathLimits.ToShellPath(@"\\?\C:\data\x").Should().Be(@"C:\data\x");
        ShellPathLimits.ToShellPath(@"\\?\UNC\server\share\x").Should().Be(@"\\server\share\x");
        ShellPathLimits.ToShellPath(@"C:\data\x").Should().Be(@"C:\data\x");
    }

    [Fact]
    public void Shell_rejects_paths_of_max_path_or_longer()
    {
        var ok = @"C:\" + new string('a', ShellPathLimits.MaxPathLength - 3);
        ok.Length.Should().Be(259);
        ShellPathLimits.Check(ok).Should().BeNull();
        ShellPathLimits.Check(ok + "b").Should().Contain("too long").And.Contain("260 characters");
    }
}
