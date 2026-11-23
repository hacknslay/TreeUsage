namespace TreeUsage.Core.Scanning;

/// <summary>Identifies file data on a volume (device + inode / volume serial + file index).</summary>
public readonly record struct FileIdentity(ulong Device, ulong Index);

/// <summary>Allocation information for a single file.</summary>
/// <param name="Allocated">Bytes allocated on disk.</param>
/// <param name="HardlinkIdentity">Set only if the file has more than one hard link.</param>
public readonly record struct FileAllocationInfo(long Allocated, FileIdentity? HardlinkIdentity);

/// <summary>Determines the allocated size and hard link identity of files. Implemented per OS in TreeUsage.Platform.</summary>
public interface IAllocatedSizeProvider
{
    /// <summary>Returns allocation information. Must not throw for ordinary I/O errors; fall back to the logical size.</summary>
    FileAllocationInfo GetAllocationInfo(string path, long logicalSize);
}

/// <summary>Fallback provider: allocated size equals logical size, no hard link detection.</summary>
public sealed class LogicalSizeProvider : IAllocatedSizeProvider
{
    public static LogicalSizeProvider Instance { get; } = new();

    public FileAllocationInfo GetAllocationInfo(string path, long logicalSize) => new(logicalSize, null);
}
