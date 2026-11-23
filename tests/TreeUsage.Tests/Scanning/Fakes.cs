using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using TreeUsage.Core.Scanning;

namespace TreeUsage.Tests.Scanning;

/// <summary>Allocation provider for tests: rounds up to a block size and reports configured hard link identities.</summary>
internal sealed class FakeAllocatedSizeProvider : IAllocatedSizeProvider
{
    private readonly Dictionary<string, FileIdentity> _hardlinks = new(StringComparer.Ordinal);

    public long BlockSize { get; init; } = 4096;

    public Action<string>? OnFile { get; init; }

    public void AddHardlink(string path, FileIdentity identity) => _hardlinks[path] = identity;

    public FileAllocationInfo GetAllocationInfo(string path, long logicalSize)
    {
        OnFile?.Invoke(path);
        var allocated = (logicalSize + BlockSize - 1) / BlockSize * BlockSize;
        return new FileAllocationInfo(allocated, _hardlinks.TryGetValue(path, out var id) ? id : null);
    }
}

/// <summary>Mock file system in which enumerating selected directories throws <see cref="UnauthorizedAccessException"/>.</summary>
internal sealed class LockedDirectoryFileSystem : IFileSystem
{
    private readonly MockFileSystem _inner;

    public LockedDirectoryFileSystem(MockFileSystem inner, params string[] lockedPaths)
    {
        _inner = inner;
        DirectoryInfo = new LockingDirectoryInfoFactory(this, inner, new HashSet<string>(lockedPaths));
    }

    public IDirectory Directory => _inner.Directory;

    public IDirectoryInfoFactory DirectoryInfo { get; }

    public IDriveInfoFactory DriveInfo => _inner.DriveInfo;

    public IFile File => _inner.File;

    public IFileInfoFactory FileInfo => _inner.FileInfo;

    public IFileStreamFactory FileStream => _inner.FileStream;

    public IFileSystemWatcherFactory FileSystemWatcher => _inner.FileSystemWatcher;

    public IFileVersionInfoFactory FileVersionInfo => _inner.FileVersionInfo;

    public IPath Path => _inner.Path;

    public IRandomAccess RandomAccess => _inner.RandomAccess;

    private sealed class LockingDirectoryInfoFactory(IFileSystem owner, MockFileSystem inner, HashSet<string> locked)
        : IDirectoryInfoFactory
    {
        public IFileSystem FileSystem => owner;

        public IDirectoryInfo New(string path) =>
            locked.Contains(path) ? new LockedDirectoryInfo(inner, path) : inner.DirectoryInfo.New(path);

        public IDirectoryInfo? Wrap(System.IO.DirectoryInfo? directoryInfo) => inner.DirectoryInfo.Wrap(directoryInfo);
    }

    private sealed class LockedDirectoryInfo(IMockFileDataAccessor fs, string path) : MockDirectoryInfo(fs, path)
    {
        public override IEnumerable<IFileSystemInfo> EnumerateFileSystemInfos(string searchPattern, SearchOption searchOption) =>
            throw new UnauthorizedAccessException($"Access to the path '{FullName}' is denied.");
    }
}
