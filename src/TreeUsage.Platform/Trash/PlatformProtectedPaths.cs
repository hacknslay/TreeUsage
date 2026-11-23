using TreeUsage.Core.Deletion;

namespace TreeUsage.Platform.Trash;

/// <summary>System and user folders that must not be moved to the trash.</summary>
public static class PlatformProtectedPaths
{
    public static IReadOnlyList<string> LinuxTrees { get; } =
        ["/bin", "/boot", "/dev", "/etc", "/lib", "/lib32", "/lib64", "/libx32", "/proc", "/run", "/sbin", "/sys", "/usr", "/var", "/snap"];

    public static IReadOnlyList<string> LinuxExact { get; } =
        ["/home", "/root", "/opt", "/mnt", "/media", "/srv", "/tmp"];

    public static ProtectedPaths CreateForCurrentPlatform() =>
        OperatingSystem.IsWindows() ? Windows() : Linux(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    public static ProtectedPaths Linux(string userHome)
    {
        var exact = LinuxExact.ToList();
        if (!string.IsNullOrEmpty(userHome))
        {
            exact.Add(userHome);
        }

        return new ProtectedPaths(exact, LinuxTrees, IgnoreCase: false);
    }

    private static ProtectedPaths Windows()
    {
        var trees = new List<string>();
        void AddTree(string? path)
        {
            if (!string.IsNullOrEmpty(path))
            {
                trees.Add(path);
            }
        }

        AddTree(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        AddTree(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
        AddTree(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
        AddTree(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady))
        {
            AddTree(Path.Combine(drive.RootDirectory.FullName, "$Recycle.Bin"));
            AddTree(Path.Combine(drive.RootDirectory.FullName, "System Volume Information"));
            AddTree(Path.Combine(drive.RootDirectory.FullName, "Recovery"));
        }

        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var exact = new List<string> { profile };
        if (Path.GetDirectoryName(profile) is { } usersRoot)
        {
            exact.Add(usersRoot);
        }

        return new ProtectedPaths(exact, trees, IgnoreCase: true);
    }
}
