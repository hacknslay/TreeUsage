namespace TreeUsage.Core.Model;

/// <summary>Common base of files and directories in a scan tree.</summary>
public abstract class FileSystemNode
{
    protected FileSystemNode(string name, DirectoryNode? parent)
    {
        Name = name;
        Parent = parent;
    }

    /// <summary>Entry name. For the scan root this is the full root path.</summary>
    public string Name { get; }

    public DirectoryNode? Parent { get; }

    /// <summary>Logical size in bytes.</summary>
    public abstract long Size { get; }

    /// <summary>Bytes actually allocated on the storage device.</summary>
    public abstract long Allocated { get; }

    public abstract string FullPath { get; }
}
