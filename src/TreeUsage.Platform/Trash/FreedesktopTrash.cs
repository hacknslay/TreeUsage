using System.Globalization;
using System.IO.Abstractions;
using System.Text;
using TreeUsage.Core.Deletion;

namespace TreeUsage.Platform.Trash;

/// <summary>
/// Trash according to the freedesktop.org Trash specification 1.0:
/// items on the home file system go to the home trash, items on other file systems to
/// "$topdir/.Trash/$uid" (if it is a sticky, non-symlink directory) or "$topdir/.Trash-$uid".
/// The ".trashinfo" file is created exclusively first, then the item is renamed into "files".
/// Items are never copied across file systems.
/// </summary>
public sealed class FreedesktopTrash : ITrashService
{
    private const int MaxNameAttempts = 10_000;

    private readonly IFileSystem _fs;
    private readonly ITrashEnvironment _env;

    public FreedesktopTrash(IFileSystem fileSystem, ITrashEnvironment environment)
    {
        _fs = fileSystem;
        _env = environment;
    }

    public TrashResult MoveToTrash(string path)
    {
        string full;
        try
        {
            full = TrimEnd(_fs.Path.GetFullPath(path));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return TrashResult.Fail(ex.Message);
        }

        var isDirectory = _fs.Directory.Exists(full);
        if (!isDirectory && !_fs.File.Exists(full))
        {
            return TrashResult.Fail($"'{full}' does not exist.");
        }

        var target = ChooseTrash(full);
        if (target.Error is not null)
        {
            return TrashResult.Fail(target.Error);
        }

        var filesDir = _fs.Path.Combine(target.TrashDir!, "files");
        var infoDir = _fs.Path.Combine(target.TrashDir!, "info");
        try
        {
            EnsureTrashDirectory(target.TrashDir!, target.CreatePrivate);
            _fs.Directory.CreateDirectory(filesDir);
            _fs.Directory.CreateDirectory(infoDir);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return TrashResult.Fail($"Cannot use trash '{target.TrashDir}': {ex.Message}");
        }

        var (name, infoPath) = ReserveInfoFile(infoDir, filesDir, _fs.Path.GetFileName(full), target.InfoPath!);
        if (name is null)
        {
            return TrashResult.Fail("Could not create a unique trash entry.");
        }

        var destination = _fs.Path.Combine(filesDir, name);
        try
        {
            if (isDirectory)
            {
                _fs.Directory.Move(full, destination);
            }
            else
            {
                _fs.File.Move(full, destination);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(infoPath!);
            return TrashResult.Fail(ex.Message);
        }

        return TrashResult.Ok(destination);
    }

    /// <summary>Percent-encodes a path for the "Path=" key (RFC 2396, '/' kept).</summary>
    public static string EncodePath(string path)
    {
        var builder = new StringBuilder();
        foreach (var b in Encoding.UTF8.GetBytes(path))
        {
            var c = (char)b;
            if (b < 0x80 && (char.IsAsciiLetterOrDigit(c) || c is '/' or '-' or '_' or '.' or '~'))
            {
                builder.Append(c);
            }
            else
            {
                builder.Append('%').Append(b.ToString("X2", CultureInfo.InvariantCulture));
            }
        }

        return builder.ToString();
    }

    private (string? TrashDir, string? InfoPath, bool CreatePrivate, string? Error) ChooseTrash(string full)
    {
        var home = _env.HomeTrashPath;
        var fileDevice = _env.DeviceOf(full);
        var homeDevice = _env.DeviceOf(ExistingAncestor(home));
        if (fileDevice is null)
        {
            return (null, null, false, $"Cannot determine the file system of '{full}'.");
        }

        if (fileDevice == homeDevice)
        {
            return (home, full, false, null);
        }

        var topDir = MountPointOf(full, fileDevice.Value);
        var relative = TrimEnd(_fs.Path.GetRelativePath(topDir, full));
        var uid = _env.UserId.ToString(CultureInfo.InvariantCulture);

        var shared = _fs.Path.Combine(topDir, ".Trash");
        if (_fs.Directory.Exists(shared) && _env.IsStickyDirectory(shared))
        {
            return (_fs.Path.Combine(shared, uid), relative, true, null);
        }

        return (_fs.Path.Combine(topDir, ".Trash-" + uid), relative, true, null);
    }

    private string MountPointOf(string path, ulong device)
    {
        var current = path;
        while (_fs.Path.GetDirectoryName(current) is { Length: > 0 } parent && parent != current)
        {
            if (_env.DeviceOf(parent) != device)
            {
                return current;
            }

            current = parent;
        }

        return current;
    }

    private string ExistingAncestor(string path)
    {
        var current = path;
        while (!_fs.Directory.Exists(current) && _fs.Path.GetDirectoryName(current) is { Length: > 0 } parent)
        {
            current = parent;
        }

        return current;
    }

    private void EnsureTrashDirectory(string trashDir, bool createPrivate)
    {
        if (_fs.Directory.Exists(trashDir))
        {
            return;
        }

        _fs.Directory.CreateDirectory(trashDir);
        if (createPrivate)
        {
            _env.MakePrivate(trashDir);
        }
    }

    private (string? Name, string? InfoPath) ReserveInfoFile(string infoDir, string filesDir, string originalName, string pathForInfo)
    {
        var content = $"[Trash Info]\nPath={EncodePath(pathForInfo)}\nDeletionDate={_env.Now.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)}\n";
        for (var attempt = 1; attempt <= MaxNameAttempts; attempt++)
        {
            var name = attempt == 1 ? originalName : $"{originalName}.{attempt.ToString(CultureInfo.InvariantCulture)}";
            var infoPath = _fs.Path.Combine(infoDir, name + ".trashinfo");
            var filesPath = _fs.Path.Combine(filesDir, name);
            if (_fs.File.Exists(filesPath) || _fs.Directory.Exists(filesPath))
            {
                continue;
            }

            try
            {
                // CreateNew is atomic: concurrent trash operations cannot pick the same name.
                using var stream = _fs.FileStream.New(infoPath, FileMode.CreateNew, FileAccess.Write);
                var bytes = Encoding.UTF8.GetBytes(content);
                stream.Write(bytes, 0, bytes.Length);
                return (name, infoPath);
            }
            catch (IOException) when (_fs.File.Exists(infoPath))
            {
                // Name taken in the meantime; try the next one.
            }
        }

        return (null, null);
    }

    private void TryDelete(string file)
    {
        try
        {
            _fs.File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Leaving a stale .trashinfo is harmless.
        }
    }

    private static string TrimEnd(string path) => path.Length > 1 ? path.TrimEnd('/') : path;
}
