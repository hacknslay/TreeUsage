using System.Diagnostics;

namespace TreeUsage.Tests.Integration;

/// <summary>Temporary directory on the real file system, deleted on dispose.</summary>
internal sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "treeusage-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Combine(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);

    public string WriteFile(string relativePath, int size)
    {
        var full = Combine(relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, new byte[size]);
        return full;
    }

    /// <summary>Creates a hard link using OS tools (keeps P/Invoke out of the tests).</summary>
    public static bool TryCreateHardLink(string link, string target)
    {
        var psi = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/H", link, target])
            : new ProcessStartInfo("ln", [target, link]);
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        using var process = Process.Start(psi)!;
        process.WaitForExit();
        return process.ExitCode == 0 && File.Exists(link);
    }

    public void Dispose()
    {
        if (!OperatingSystem.IsWindows())
        {
            MakeAccessible();
        }

        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Restores permissions removed by a test; links are skipped because they may form a loop.</summary>
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    private void MakeAccessible()
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint,
        };
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(Path, "*", options))
            {
                File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
