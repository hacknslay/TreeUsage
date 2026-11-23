using System.Runtime.Versioning;
using TreeUsage.Core.Drives;

namespace TreeUsage.Platform.Drives;

/// <summary>Lists drives via <see cref="DriveInfo"/> and hides pseudo / system file systems.</summary>
public sealed class DriveProvider : IDriveProvider
{
    public IReadOnlyList<DriveModel> GetDrives()
    {
        var result = new List<DriveModel>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            var model = TryCreate(drive);
            if (model is not null && DriveFilter.ShouldInclude(model, OperatingSystem.IsLinux()))
            {
                result.Add(model);
            }
        }

        return DriveFilter.RemoveDuplicates(result, ignoreCase: OperatingSystem.IsWindows());
    }

    private static DriveModel? TryCreate(DriveInfo drive)
    {
        try
        {
            if (!drive.IsReady)
            {
                return null;
            }

            var root = drive.RootDirectory.FullName;
            return new DriveModel(
                GetDisplayName(drive, root),
                root,
                drive.DriveFormat,
                MapKind(drive.DriveType),
                drive.TotalSize,
                drive.AvailableFreeSpace);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string GetDisplayName(DriveInfo drive, string root)
    {
        if (!OperatingSystem.IsWindows())
        {
            return root;
        }

        return GetWindowsLabel(drive) is { Length: > 0 } label ? $"{label} ({root.TrimEnd('\\')})" : root;
    }

    [SupportedOSPlatform("windows")]
    private static string GetWindowsLabel(DriveInfo drive)
    {
        try
        {
            return drive.VolumeLabel;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    private static DriveKind MapKind(DriveType type) => type switch
    {
        DriveType.Fixed => DriveKind.Fixed,
        DriveType.Removable => DriveKind.Removable,
        DriveType.Network => DriveKind.Network,
        DriveType.CDRom => DriveKind.Optical,
        DriveType.Ram => DriveKind.Ram,
        _ => DriveKind.Unknown,
    };
}

/// <summary>Decides which mounts are shown in the drive list (pure logic, unit tested).</summary>
public static class DriveFilter
{
    private static readonly HashSet<string> PseudoFormats = new(StringComparer.OrdinalIgnoreCase)
    {
        "proc", "sysfs", "tmpfs", "devtmpfs", "devpts", "cgroup", "cgroup2", "securityfs", "pstore",
        "bpf", "tracefs", "debugfs", "configfs", "fusectl", "mqueue", "hugetlbfs", "autofs",
        "binfmt_misc", "nsfs", "efivarfs", "ramfs", "rpc_pipefs", "squashfs", "overlay",
        "fuse.portal", "fuse.gvfsd-fuse", "selinuxfs", "nfsd",
    };

    private static readonly string[] HiddenLinuxPrefixes = ["/proc", "/sys", "/dev", "/run", "/snap", "/boot/efi"];

    private static readonly string[] AllowedLinuxPrefixes = ["/run/media/"];

    /// <summary>
    /// Keeps one entry per mount path. A path can be listed twice, e.g. a systemd automount (autofs)
    /// plus the real mount on top of it; both report the real file system.
    /// </summary>
    public static IReadOnlyList<DriveModel> RemoveDuplicates(IEnumerable<DriveModel> drives, bool ignoreCase)
    {
        var seen = new HashSet<string>(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        return drives.Where(d => seen.Add(d.RootPath.Length > 1 ? d.RootPath.TrimEnd('/', '\\') : d.RootPath)).ToList();
    }

    public static bool ShouldInclude(DriveModel drive, bool isLinux)
    {
        if (drive.TotalSize <= 0)
        {
            return false;
        }

        if (!isLinux)
        {
            return true;
        }

        if (PseudoFormats.Contains(drive.Format))
        {
            return false;
        }

        var root = drive.RootPath;
        if (AllowedLinuxPrefixes.Any(p => root.StartsWith(p, StringComparison.Ordinal)))
        {
            return true;
        }

        return !HiddenLinuxPrefixes.Any(p =>
            root.Equals(p, StringComparison.Ordinal) || root.StartsWith(p + "/", StringComparison.Ordinal));
    }
}
