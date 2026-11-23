using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace TreeUsage.Platform.Linux;

/// <summary>libc calls used on Linux. <c>statx</c> has the same struct layout on all architectures.</summary>
[SupportedOSPlatform("linux")]
internal static partial class LinuxNative
{
    public const int AtFdCwd = -100;
    public const int AtSymlinkNoFollow = 0x100;
    public const uint StatxType = 0x0001;
    public const uint StatxMode = 0x0002;
    public const uint StatxBasicStats = 0x07ff;

    public const int SIfMt = 0xF000;
    public const int SIfDir = 0x4000;
    public const int SIfLnk = 0xA000;
    public const int SIsVtx = 0x0200; // sticky bit

    [LibraryImport("libc", EntryPoint = "statx", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int Statx(int dirFd, string path, int flags, uint mask, out StatxBuffer buffer);

    [LibraryImport("libc", EntryPoint = "geteuid")]
    public static partial uint GetEuid();

    /// <summary>Layout of <c>struct statx</c> (256 bytes, see linux/stat.h).</summary>
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    public struct StatxBuffer
    {
        [FieldOffset(0)] public uint Mask;
        [FieldOffset(4)] public uint BlkSize;
        [FieldOffset(8)] public ulong Attributes;
        [FieldOffset(16)] public uint Nlink;
        [FieldOffset(20)] public uint Uid;
        [FieldOffset(24)] public uint Gid;
        [FieldOffset(28)] public ushort Mode;
        [FieldOffset(32)] public ulong Ino;
        [FieldOffset(40)] public ulong Size;
        [FieldOffset(48)] public ulong Blocks;
        [FieldOffset(56)] public ulong AttributesMask;
        [FieldOffset(136)] public uint DevMajor;
        [FieldOffset(140)] public uint DevMinor;

        public readonly ulong Device => ((ulong)DevMajor << 32) | DevMinor;
    }
}
