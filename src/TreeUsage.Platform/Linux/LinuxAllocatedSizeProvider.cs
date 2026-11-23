using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using TreeUsage.Core.Scanning;

namespace TreeUsage.Platform.Linux;

/// <summary>
/// Linux implementation based on <c>statx(2)</c> (glibc 2.28+, kernel 4.11+).
/// Allocated size is <c>st_blocks * 512</c>; hard links are identified by device + inode.
/// <c>statx</c> is used instead of <c>stat</c> because its struct layout is identical on all architectures.
/// </summary>
[SupportedOSPlatform("linux")]
public sealed partial class LinuxAllocatedSizeProvider : IAllocatedSizeProvider
{
    private const uint StatxBasicStats = 0x07ff;
    private const uint StatxBlocks = 0x0400;
    private const uint StatxIno = 0x0100;
    private const uint StatxNlink = 0x0004;

    private volatile bool _unavailable;

    public FileAllocationInfo GetAllocationInfo(string path, long logicalSize)
    {
        if (_unavailable || !TryStatx(path, out var stx))
        {
            return new FileAllocationInfo(logicalSize, null);
        }

        var allocated = (stx.Mask & StatxBlocks) != 0 ? checked((long)stx.Blocks * 512) : logicalSize;

        FileIdentity? identity = null;
        if ((stx.Mask & (StatxNlink | StatxIno)) == (StatxNlink | StatxIno) && stx.Nlink > 1)
        {
            var device = stx.Device;
            identity = new FileIdentity(device, stx.Ino);
        }

        return new FileAllocationInfo(allocated, identity);
    }

    private bool TryStatx(string path, out LinuxNative.StatxBuffer buffer)
    {
        try
        {
            return LinuxNative.Statx(LinuxNative.AtFdCwd, path, LinuxNative.AtSymlinkNoFollow, StatxBasicStats, out buffer) == 0;
        }
        catch (EntryPointNotFoundException)
        {
            // Very old glibc without statx: degrade to logical sizes.
            _unavailable = true;
            buffer = default;
            return false;
        }
    }
}
