namespace TreeUsage.Platform.Trash;

/// <summary>OS facts the freedesktop trash needs (separated for tests).</summary>
public interface ITrashEnvironment
{
    /// <summary>Home trash directory, usually ~/.local/share/Trash.</summary>
    string HomeTrashPath { get; }

    /// <summary>Effective user id.</summary>
    uint UserId { get; }

    /// <summary>Device id of the file system holding <paramref name="path"/> (not following symlinks), or null.</summary>
    ulong? DeviceOf(string path);

    /// <summary>True if <paramref name="path"/> is a real directory (not a symlink) with the sticky bit set.</summary>
    bool IsStickyDirectory(string path);

    /// <summary>Restricts a newly created trash directory to the owner (mode 700).</summary>
    void MakePrivate(string directory);

    DateTime Now { get; }
}
