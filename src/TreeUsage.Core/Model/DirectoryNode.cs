namespace TreeUsage.Core.Model;

/// <summary>
/// A directory in the scan tree. Totals (<see cref="Size"/>, <see cref="Allocated"/>,
/// <see cref="FileCount"/>, <see cref="FolderCount"/>) include all descendants.
/// </summary>
public sealed class DirectoryNode : FileSystemNode
{
    private readonly List<DirectoryNode> _directories = [];
    private readonly List<FileNode> _files = [];
    private long _size;
    private long _allocated;
    private long _fileCount;
    private long _folderCount;

    public DirectoryNode(string name, string fullPath, DirectoryNode? parent)
        : base(name, parent)
    {
        FullPath = fullPath;
    }

    public override string FullPath { get; }

    public override long Size => _size;

    public override long Allocated => _allocated;

    /// <summary>Number of files in this directory and all subdirectories.</summary>
    public long FileCount => _fileCount;

    /// <summary>Number of subdirectories (recursive), not counting this directory.</summary>
    public long FolderCount => _folderCount;

    public IReadOnlyList<DirectoryNode> Directories => _directories;

    public IReadOnlyList<FileNode> Files => _files;

    /// <summary>Error message if the directory could not be read (e.g. access denied).</summary>
    public string? Error { get; private set; }

    /// <summary>True if the contents of this directory could not be read completely.</summary>
    public bool HasError => Error is not null;

    /// <summary>True if this directory or any descendant could not be read completely.</summary>
    public bool HasErrorInSubtree { get; private set; }

    public bool IsAccessDenied { get; private set; }

    public IEnumerable<FileSystemNode> Children => _directories.Cast<FileSystemNode>().Concat(_files);

    internal void AddDirectory(DirectoryNode directory) => _directories.Add(directory);

    internal void AddFile(FileNode file) => _files.Add(file);

    /// <summary>
    /// Removes a direct child (after it was deleted on disk) and updates the totals of this directory
    /// and all its ancestors.
    /// </summary>
    /// <returns>False if <paramref name="child"/> is not a direct child.</returns>
    public bool RemoveChild(FileSystemNode child)
    {
        var removed = child switch
        {
            DirectoryNode d => _directories.Remove(d),
            FileNode f => _files.Remove(f),
            _ => false,
        };

        if (!removed)
        {
            return false;
        }

        for (var node = this; node is not null; node = node.Parent)
        {
            node.RecalculateTotals();
        }

        return true;
    }

    internal void MarkError(string message, bool accessDenied)
    {
        Error = message;
        IsAccessDenied |= accessDenied;
    }

    /// <summary>Recomputes the totals of this node from its direct children (children must be up to date).</summary>
    internal void RecalculateTotals()
    {
        long size = 0, allocated = 0, files = _files.Count, folders = _directories.Count;
        var subtreeError = HasError;
        foreach (var file in _files)
        {
            size += file.EffectiveSize;
            allocated += file.EffectiveAllocated;
        }

        foreach (var dir in _directories)
        {
            size += dir._size;
            allocated += dir._allocated;
            files += dir._fileCount;
            folders += dir._folderCount;
            subtreeError |= dir.HasErrorInSubtree;
        }

        _size = size;
        _allocated = allocated;
        _fileCount = files;
        _folderCount = folders;
        HasErrorInSubtree = subtreeError;
    }

    /// <summary>Recomputes the totals of the whole subtree (iterative post-order, safe for deep trees).</summary>
    public void RecalculateSubtree()
    {
        var stack = new Stack<(DirectoryNode Node, bool ChildrenDone)>();
        stack.Push((this, false));
        while (stack.Count > 0)
        {
            var (node, done) = stack.Pop();
            if (done)
            {
                node.RecalculateTotals();
                continue;
            }

            stack.Push((node, true));
            foreach (var child in node._directories)
            {
                stack.Push((child, false));
            }
        }
    }

    /// <summary>Enumerates this directory and all descendant directories (pre-order).</summary>
    public IEnumerable<DirectoryNode> DescendantsAndSelf()
    {
        var stack = new Stack<DirectoryNode>();
        stack.Push(this);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            yield return node;
            for (var i = node._directories.Count - 1; i >= 0; i--)
            {
                stack.Push(node._directories[i]);
            }
        }
    }
}
