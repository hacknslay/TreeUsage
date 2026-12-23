using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using TreeUsage.Platform.Linux;
using TreeUsage.Platform.Trash;

namespace TreeUsage.Tests.Deletion;

public class FreedesktopTrashTests
{
    /// <summary>Paths below a mount prefix belong to that device; the longest prefix wins.</summary>
    private sealed class FakeEnvironment : ITrashEnvironment
    {
        public Dictionary<string, ulong> Mounts { get; } = new() { ["/"] = 1, ["/mnt/nas"] = 2 };

        public HashSet<string> StickyDirectories { get; } = [];

        public List<string> PrivateDirectories { get; } = [];

        public string HomeTrashPath { get; init; } = "/home/alice/.local/share/Trash";

        public uint UserId => 1000;

        public DateTime Now => new(2026, 11, 23, 16, 34, 46);

        public ulong? DeviceOf(string path) =>
            Mounts.Where(m => path == m.Key || path.StartsWith(m.Key.TrimEnd('/') + "/", StringComparison.Ordinal))
                .OrderByDescending(m => m.Key.Length).Select(m => (ulong?)m.Value).FirstOrDefault();

        public bool IsStickyDirectory(string path) => StickyDirectories.Contains(path);

        public void MakePrivate(string directory) => PrivateDirectories.Add(directory);
    }

    private static (MockFileSystem Fs, FakeEnvironment Env, FreedesktopTrash Trash) Create()
    {
        var fs = new MockFileSystem();
        fs.AddDirectory("/home/alice/.local/share");
        fs.AddDirectory("/mnt/nas");
        var env = new FakeEnvironment();
        return (fs, env, new FreedesktopTrash(fs, env));
    }

    [LinuxFact]
    public void File_on_home_file_system_goes_to_home_trash_with_info()
    {
        var (fs, _, trash) = Create();
        fs.AddFile("/home/alice/Downloads/my file ä.iso", new MockFileData("data"));

        var result = trash.MoveToTrash("/home/alice/Downloads/my file ä.iso");

        result.Success.Should().BeTrue(result.Error);
        fs.File.Exists("/home/alice/Downloads/my file ä.iso").Should().BeFalse();
        fs.File.ReadAllText("/home/alice/.local/share/Trash/files/my file ä.iso").Should().Be("data");
        fs.File.ReadAllText("/home/alice/.local/share/Trash/info/my file ä.iso.trashinfo").Should().Be(
            "[Trash Info]\nPath=/home/alice/Downloads/my%20file%20%C3%A4.iso\nDeletionDate=2026-11-23T16:34:46\n");
        result.TrashedAs.Should().Be("/home/alice/.local/share/Trash/files/my file ä.iso");
    }

    [LinuxFact]
    public void Name_collisions_get_a_numeric_suffix()
    {
        var (fs, _, trash) = Create();
        fs.AddFile("/home/alice/a/report.pdf", new MockFileData("1"));
        fs.AddFile("/home/alice/b/report.pdf", new MockFileData("2"));
        fs.AddFile("/home/alice/c/report.pdf", new MockFileData("3"));

        trash.MoveToTrash("/home/alice/a/report.pdf").Success.Should().BeTrue();
        trash.MoveToTrash("/home/alice/b/report.pdf").Success.Should().BeTrue();
        trash.MoveToTrash("/home/alice/c/report.pdf").Success.Should().BeTrue();

        fs.File.ReadAllText("/home/alice/.local/share/Trash/files/report.pdf").Should().Be("1");
        fs.File.ReadAllText("/home/alice/.local/share/Trash/files/report.pdf.2").Should().Be("2");
        fs.File.ReadAllText("/home/alice/.local/share/Trash/files/report.pdf.3").Should().Be("3");
        fs.File.ReadAllText("/home/alice/.local/share/Trash/info/report.pdf.3.trashinfo").Should().Contain("Path=/home/alice/c/report.pdf");
    }

    [LinuxFact]
    public void Directories_are_moved_with_their_contents()
    {
        var (fs, _, trash) = Create();
        fs.AddFile("/home/alice/old/project/src/main.cs", new MockFileData("x"));

        trash.MoveToTrash("/home/alice/old/project/").Success.Should().BeTrue();

        fs.Directory.Exists("/home/alice/old/project").Should().BeFalse();
        fs.File.Exists("/home/alice/.local/share/Trash/files/project/src/main.cs").Should().BeTrue();
        fs.File.Exists("/home/alice/.local/share/Trash/info/project.trashinfo").Should().BeTrue();
    }

    [LinuxFact]
    public void Other_file_system_uses_private_topdir_trash_with_relative_path()
    {
        var (fs, env, trash) = Create();
        fs.AddFile("/mnt/nas/videos/movie.mkv", new MockFileData("m"));

        var result = trash.MoveToTrash("/mnt/nas/videos/movie.mkv");

        result.Success.Should().BeTrue(result.Error);
        fs.File.Exists("/mnt/nas/.Trash-1000/files/movie.mkv").Should().BeTrue();
        fs.File.ReadAllText("/mnt/nas/.Trash-1000/info/movie.mkv.trashinfo").Should().Contain("Path=videos/movie.mkv\n");
        env.PrivateDirectories.Should().Equal("/mnt/nas/.Trash-1000");
        fs.Directory.Exists("/home/alice/.local/share/Trash").Should().BeFalse("nothing is copied to the home trash");
    }

    [LinuxFact]
    public void Sticky_shared_trash_is_used_when_present()
    {
        var (fs, env, trash) = Create();
        fs.AddDirectory("/mnt/nas/.Trash");
        env.StickyDirectories.Add("/mnt/nas/.Trash");
        fs.AddFile("/mnt/nas/a.txt", new MockFileData("a"));

        trash.MoveToTrash("/mnt/nas/a.txt").Success.Should().BeTrue();

        fs.File.Exists("/mnt/nas/.Trash/1000/files/a.txt").Should().BeTrue();
    }

    [LinuxFact]
    public void Shared_trash_without_sticky_bit_is_ignored()
    {
        var (fs, _, trash) = Create();
        fs.AddDirectory("/mnt/nas/.Trash");
        fs.AddFile("/mnt/nas/a.txt", new MockFileData("a"));

        trash.MoveToTrash("/mnt/nas/a.txt").Success.Should().BeTrue();

        fs.File.Exists("/mnt/nas/.Trash-1000/files/a.txt").Should().BeTrue();
        fs.Directory.Exists("/mnt/nas/.Trash/1000").Should().BeFalse();
    }

    [Fact]
    public void Missing_items_are_reported()
    {
        var (_, _, trash) = Create();

        var result = trash.MoveToTrash("/home/alice/nothing");

        result.Success.Should().BeFalse();
        result.Error.Should().Contain("does not exist");
    }

    [Theory]
    [InlineData("/a b/c", "/a%20b/c")]
    [InlineData("/x/ü€", "/x/%C3%BC%E2%82%AC")]
    [InlineData("/safe-_.~/ok", "/safe-_.~/ok")]
    [InlineData("/%#?", "/%25%23%3F")]
    public void Paths_are_percent_encoded(string path, string expected) =>
        FreedesktopTrash.EncodePath(path).Should().Be(expected);

    [LinuxFact]
    public void Real_file_system_move_on_linux()
    {
        if (!OperatingSystem.IsLinux())
        {
            return; // never reached; tells the platform analyzer that the code below runs on Linux only
        }

        var root = Path.Combine(Path.GetTempPath(), "treeusage-trash-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "data", "folder"));
            File.WriteAllText(Path.Combine(root, "data", "folder", "f.txt"), "x");
            var real = new LinuxTrashEnvironment();
            var env = new DelegatingEnvironment(real, Path.Combine(root, "Trash"));
            var trash = new FreedesktopTrash(new FileSystem(), env);

            var result = trash.MoveToTrash(Path.Combine(root, "data", "folder"));

            result.Success.Should().BeTrue(result.Error);
            Directory.Exists(Path.Combine(root, "data", "folder")).Should().BeFalse();
            File.Exists(Path.Combine(root, "Trash", "files", "folder", "f.txt")).Should().BeTrue();
            File.ReadAllText(Path.Combine(root, "Trash", "info", "folder.trashinfo")).Should().StartWith("[Trash Info]\nPath=/");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>Real device detection, but a private trash directory instead of the user's home trash.</summary>
    private sealed class DelegatingEnvironment(ITrashEnvironment inner, string homeTrash) : ITrashEnvironment
    {
        public string HomeTrashPath => homeTrash;

        public uint UserId => inner.UserId;

        public DateTime Now => inner.Now;

        public ulong? DeviceOf(string path) => inner.DeviceOf(path);

        public bool IsStickyDirectory(string path) => inner.IsStickyDirectory(path);

        public void MakePrivate(string directory) => inner.MakePrivate(directory);
    }
}
