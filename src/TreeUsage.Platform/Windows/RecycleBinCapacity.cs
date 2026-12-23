using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;
using TreeUsage.Core.Formatting;

namespace TreeUsage.Platform.Windows;

/// <summary>Largest item the recycle bin of a volume takes. 0 means the recycle bin is turned off.</summary>
public readonly record struct RecycleBinLimit(long MaxBytes);

/// <summary>
/// Decides whether an item fits into the recycle bin. The shell cannot be trusted with this: for a single
/// file above the limit it announces recycling, then deletes the file permanently and reports success.
/// The rules are kept apart from the system calls so they can be tested on every OS.
/// </summary>
public static class RecycleBinCapacity
{
    private const long MiB = 1024 * 1024;
    private const long GiB = 1024 * MiB;

    /// <summary>Null if an item of <paramref name="size"/> bytes fits, otherwise the reason. An unknown limit refuses.</summary>
    public static string? Check(long size, RecycleBinLimit? limit) => limit switch
    {
        null => "Windows cannot move this item to the recycle bin (for example because it is on a network drive). Nothing was deleted.",
        { MaxBytes: <= 0 } => "The recycle bin is turned off for this drive. Nothing was deleted.",
        { MaxBytes: var max } when size >= max =>
            $"The item is too large for the recycle bin of this drive ({ByteSizeFormatter.Format(size)}, " +
            $"limit {ByteSizeFormatter.Format(max)}). Nothing was deleted.",
        _ => null,
    };

    /// <summary>Limit from the settings Windows stores per volume; missing values use the Windows defaults.</summary>
    public static RecycleBinLimit FromSettings(long volumeSize, int? maxCapacityMiB, bool turnedOff, int? policyPercent)
    {
        if (turnedOff)
        {
            return new RecycleBinLimit(0);
        }

        var max = maxCapacityMiB is { } mib ? (uint)mib * MiB : DefaultMaxBytes(volumeSize);
        return new RecycleBinLimit(policyPercent is { } percent ? Math.Min(max, volumeSize / 100 * percent) : max);
    }

    /// <summary>Windows default: 10 % of the first 40 GiB of the volume and 5 % of the rest.</summary>
    public static long DefaultMaxBytes(long volumeSize) =>
        (Math.Min(volumeSize, 40 * GiB) / 10) + (Math.Max(0, volumeSize - (40 * GiB)) / 20);

    /// <summary>Logical size of a file or of all files below a folder; links are not followed.</summary>
    public static long Measure(string path)
    {
        if (!Directory.Exists(path))
        {
            return new FileInfo(path).Length;
        }

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
        };
        return new DirectoryInfo(path).EnumerateFiles("*", options).Sum(f => f.Length);
    }

    /// <summary>Reads the limit of the volume that holds <paramref name="path"/>; null if it has no local volume.</summary>
    [SupportedOSPlatform("windows")]
    public static RecycleBinLimit? Read(string path)
    {
        const int bufferLength = 1024;
        var mountPoint = new char[bufferLength];
        var volumeName = new char[bufferLength];
        if (!GetVolumePathNameW(path, mountPoint, bufferLength) ||
            !GetVolumeNameForVolumeMountPointW(Text(mountPoint), volumeName, bufferLength) ||
            !GetDiskFreeSpaceExW(Text(mountPoint), out _, out var volumeSize, out _))
        {
            return null;
        }

        // "\\?\Volume{guid}\" -> "{guid}"
        var name = Text(volumeName);
        var start = name.IndexOf('{');
        var end = name.IndexOf('}');
        if (start < 0 || end < start)
        {
            return null;
        }

        using var settings = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume\" + name[start..(end + 1)]);
        return FromSettings(
            volumeSize,
            settings?.GetValue("MaxCapacity") as int?,
            settings?.GetValue("NukeOnDelete") is int and not 0 || Policy("NoRecycleFiles") is not (null or 0),
            Policy("RecycleBinSize"));
    }

    [SupportedOSPlatform("windows")]
    private static int? Policy(string name)
    {
        const string key = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        using var machine = Registry.LocalMachine.OpenSubKey(key);
        using var user = Registry.CurrentUser.OpenSubKey(key);
        return machine?.GetValue(name) as int? ?? user?.GetValue(name) as int?;
    }

    private static string Text(char[] buffer) => new(buffer, 0, Array.IndexOf(buffer, '\0'));

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumePathNameW(string path, [Out] char[] mountPoint, int length);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumeNameForVolumeMountPointW(string mountPoint, [Out] char[] volumeName, int length);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDiskFreeSpaceExW(string directory, out long available, out long total, out long free);
}
