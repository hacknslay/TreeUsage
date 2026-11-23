using System.Runtime.Versioning;
using TreeUsage.Platform.Trash;

namespace TreeUsage.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class LinuxTrashEnvironment : ITrashEnvironment
{
    public LinuxTrashEnvironment()
    {
        var dataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        if (string.IsNullOrWhiteSpace(dataHome) || !Path.IsPathRooted(dataHome))
        {
            dataHome = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
        }

        HomeTrashPath = Path.Combine(dataHome, "Trash");
    }

    public string HomeTrashPath { get; }

    public uint UserId => LinuxNative.GetEuid();

    public DateTime Now => DateTime.Now;

    public ulong? DeviceOf(string path) =>
        LinuxNative.Statx(LinuxNative.AtFdCwd, path, LinuxNative.AtSymlinkNoFollow, LinuxNative.StatxBasicStats, out var stx) == 0
            ? stx.Device
            : null;

    public bool IsStickyDirectory(string path)
    {
        if (LinuxNative.Statx(LinuxNative.AtFdCwd, path, LinuxNative.AtSymlinkNoFollow, LinuxNative.StatxBasicStats, out var stx) != 0)
        {
            return false;
        }

        var mode = (int)stx.Mode;
        return (mode & LinuxNative.SIfMt) == LinuxNative.SIfDir && (mode & LinuxNative.SIsVtx) != 0;
    }

    public void MakePrivate(string directory) =>
        File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
}
