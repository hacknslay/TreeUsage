namespace TreeUsage.Core.Model;

/// <summary>A regular file in the scan tree.</summary>
public sealed class FileNode : FileSystemNode
{
    public FileNode(
        string name,
        DirectoryNode parent,
        long size,
        long allocated,
        DateTime lastWriteTimeUtc,
        bool isHardlinkDuplicate = false)
        : base(name, parent)
    {
        Size = size;
        Allocated = allocated;
        LastWriteTimeUtc = lastWriteTimeUtc;
        IsHardlinkDuplicate = isHardlinkDuplicate;
    }

    public override long Size { get; }

    public override long Allocated { get; }

    public DateTime LastWriteTimeUtc { get; }

    /// <summary>
    /// True if this file is a further hard link to data already counted elsewhere in the scan.
    /// Such files are listed but do not contribute to the directory totals.
    /// </summary>
    public bool IsHardlinkDuplicate { get; }

    /// <summary>Size that contributes to directory totals (0 for hard link duplicates).</summary>
    public long EffectiveSize => IsHardlinkDuplicate ? 0 : Size;

    /// <summary>Allocated size that contributes to directory totals (0 for hard link duplicates).</summary>
    public long EffectiveAllocated => IsHardlinkDuplicate ? 0 : Allocated;

    public override string FullPath => Path.Combine(Parent!.FullPath, Name);

    public string Extension => Path.GetExtension(Name);
}
