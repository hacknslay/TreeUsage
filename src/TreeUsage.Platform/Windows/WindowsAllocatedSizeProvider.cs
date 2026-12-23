using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;
using TreeUsage.Core.Scanning;

namespace TreeUsage.Platform.Windows;

/// <summary>
/// Windows implementation: allocated size is <c>GetCompressedFileSizeW</c> rounded up to the cluster size
/// (correct for compressed and sparse files). Hard links are detected via <c>GetFileInformationByHandle</c>
/// (volume serial number + file index).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed partial class WindowsAllocatedSizeProvider : IAllocatedSizeProvider
{
    private const uint InvalidFileSize = 0xFFFFFFFF;
    private const uint FileShareAll = 0x1 | 0x2 | 0x4;
    private const uint OpenExisting = 3;
    private const uint FileFlagBackupSemantics = 0x02000000;
    private const uint FileFlagOpenReparsePoint = 0x00200000;
    private const string LongPathPrefix = @"\\?\";

    private readonly ConcurrentDictionary<string, long> _clusterSizes = new(StringComparer.OrdinalIgnoreCase);

    public FileAllocationInfo GetAllocationInfo(string path, long logicalSize)
    {
        var nativePath = ToNativePath(path);
        var allocated = GetAllocatedSize(nativePath, path, logicalSize);
        var identity = GetHardlinkIdentity(nativePath);
        return new FileAllocationInfo(allocated, identity);
    }

    private long GetAllocatedSize(string nativePath, string path, long logicalSize)
    {
        var low = GetCompressedFileSizeW(nativePath, out var high);
        if (low == InvalidFileSize && Marshal.GetLastPInvokeError() != 0)
        {
            return logicalSize;
        }

        var compressed = ((long)high << 32) | low;
        var cluster = GetClusterSize(path);
        return cluster > 0 ? (compressed + cluster - 1) / cluster * cluster : compressed;
    }

    private long GetClusterSize(string path)
    {
        // Note: volumes mounted into folders are not detected; the drive/share root is used.
        var root = Path.GetPathRoot(path);
        if (string.IsNullOrEmpty(root))
        {
            return 0;
        }

        return _clusterSizes.GetOrAdd(root, static r =>
            GetDiskFreeSpaceW(ToNativePath(r), out var sectorsPerCluster, out var bytesPerSector, out _, out _)
                ? (long)sectorsPerCluster * bytesPerSector
                : 0);
    }

    private static FileIdentity? GetHardlinkIdentity(string nativePath)
    {
        using var handle = CreateFileW(
            nativePath,
            0, // FILE_READ_ATTRIBUTES level access only
            FileShareAll,
            IntPtr.Zero,
            OpenExisting,
            FileFlagBackupSemantics | FileFlagOpenReparsePoint,
            IntPtr.Zero);

        if (handle.IsInvalid || !GetFileInformationByHandle(handle, out var info) || info.NumberOfLinks <= 1)
        {
            return null;
        }

        var index = ((ulong)info.FileIndexHigh << 32) | info.FileIndexLow;
        return new FileIdentity(info.VolumeSerialNumber, index);
    }

    internal static string ToNativePath(string path)
    {
        if (path.Length < 260 || path.StartsWith(LongPathPrefix, StringComparison.Ordinal))
        {
            return path;
        }

        return path.StartsWith(@"\\", StringComparison.Ordinal)
            ? LongPathPrefix + @"UNC\" + path[2..]
            : LongPathPrefix + path;
    }

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint GetCompressedFileSizeW(string fileName, out uint fileSizeHigh);

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetDiskFreeSpaceW(
        string rootPathName,
        out uint sectorsPerCluster,
        out uint bytesPerSector,
        out uint numberOfFreeClusters,
        out uint totalNumberOfClusters);

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFileW(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFileInformationByHandle(SafeFileHandle file, out ByHandleFileInformation info);

    /// <summary>BY_HANDLE_FILE_INFORMATION; Pack = 4 because FILETIME consists of two 32-bit values.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct ByHandleFileInformation
    {
        public uint FileAttributes;
        public long CreationTime;
        public long LastAccessTime;
        public long LastWriteTime;
        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }
}
