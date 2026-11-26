using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Abstractions;
using System.Threading.Channels;
using TreeUsage.Core.Model;
using TreeUsage.Core.Paths;

namespace TreeUsage.Core.Scanning;

/// <summary>
/// Parallel directory scanner. Directories are processed by a bounded number of workers;
/// each directory node is populated by exactly one worker, totals are aggregated after the walk.
/// Symbolic links, junctions and other directory reparse points are never followed.
/// </summary>
public sealed class DiskScanner : IDiskScanner
{
    private readonly IFileSystem _fileSystem;
    private readonly IAllocatedSizeProvider _allocatedSizeProvider;

    public DiskScanner(IFileSystem fileSystem, IAllocatedSizeProvider allocatedSizeProvider)
    {
        _fileSystem = fileSystem;
        _allocatedSizeProvider = allocatedSizeProvider;
    }

    public async Task<ScanResult> ScanAsync(
        string rootPath,
        ScanOptions? options = null,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        options ??= new ScanOptions();
        cancellationToken.ThrowIfCancellationRequested();

        // On Windows "C:" alone would mean the current directory of drive C.
        var fullRoot = _fileSystem.Path.GetFullPath(PathNormalizer.NormalizeUserInput(rootPath, OperatingSystem.IsWindows()));
        if (!_fileSystem.Directory.Exists(fullRoot))
        {
            throw new DirectoryNotFoundException($"Directory not found: {fullRoot}");
        }

        var startedUtc = DateTime.UtcNow;
        var root = new DirectoryNode(fullRoot, fullRoot, parent: null);
        var state = new ScanState(options, PathComparer);

        var channel = Channel.CreateUnbounded<DirectoryNode>(new UnboundedChannelOptions { SingleReader = false });
        state.Pending = 1;
        channel.Writer.TryWrite(root);

        using var progressCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var progressTask = progress is null
            ? Task.CompletedTask
            : ReportProgressLoopAsync(state, progress, options.ProgressInterval, progressCts.Token);

        var workerCount = Math.Max(1, options.MaxDegreeOfParallelism);
        var workers = new Task[workerCount];
        for (var i = 0; i < workerCount; i++)
        {
            workers[i] = Task.Run(() => WorkerAsync(channel, state, cancellationToken), cancellationToken);
        }

        try
        {
            await Task.WhenAll(workers).ConfigureAwait(false);
        }
        finally
        {
            channel.Writer.TryComplete();
            await progressCts.CancelAsync().ConfigureAwait(false);
            await progressTask.ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();

        root.RecalculateSubtree();
        progress?.Report(state.Snapshot());

        return new ScanResult(
            root,
            startedUtc,
            state.Stopwatch.Elapsed,
            state.ErrorCount,
            state.SkippedLinkCount,
            state.HardlinkDuplicateCount);
    }

    private static StringComparer PathComparer =>
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private async Task WorkerAsync(Channel<DirectoryNode> channel, ScanState state, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var directory in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                ProcessDirectory(directory, channel.Writer, state, cancellationToken);
                if (Interlocked.Decrement(ref state.Pending) == 0)
                {
                    channel.Writer.TryComplete();
                }
            }
        }
        catch (Exception ex)
        {
            // Stop all other workers as well (cancellation or unexpected failure).
            channel.Writer.TryComplete(ex);
            throw;
        }
    }

    private void ProcessDirectory(
        DirectoryNode directory,
        ChannelWriter<DirectoryNode> writer,
        ScanState state,
        CancellationToken cancellationToken)
    {
        state.CurrentPath = directory.FullPath;
        Interlocked.Increment(ref state.FoldersScanned);

        IEnumerator<IFileSystemInfo>? enumerator = null;
        try
        {
            enumerator = _fileSystem.DirectoryInfo.New(directory.FullPath)
                // The SearchOption overload uses "compatible" enumeration options: hidden and system
                // entries are included and access errors are thrown (not silently ignored).
                .EnumerateFileSystemInfos("*", SearchOption.TopDirectoryOnly)
                .GetEnumerator();

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!enumerator.MoveNext())
                {
                    break;
                }

                var entry = enumerator.Current;
                if (entry is IDirectoryInfo subdirectory)
                {
                    AddDirectory(directory, subdirectory, writer, state);
                }
                else if (entry is IFileInfo file)
                {
                    AddFile(directory, file, state);
                }
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            MarkError(directory, state, ex.Message, accessDenied: true);
        }
        catch (System.Security.SecurityException ex)
        {
            MarkError(directory, state, ex.Message, accessDenied: true);
        }
        catch (IOException ex)
        {
            // Includes DirectoryNotFoundException (directory removed during scan).
            MarkError(directory, state, ex.Message, accessDenied: false);
        }
        finally
        {
            enumerator?.Dispose();
        }
    }

    private static void AddDirectory(
        DirectoryNode parent,
        IDirectoryInfo subdirectory,
        ChannelWriter<DirectoryNode> writer,
        ScanState state)
    {
        // Never follow symlinks, junctions, mount point reparse points etc.
        if (IsReparsePoint(subdirectory))
        {
            Interlocked.Increment(ref state.SkippedLinkCount);
            return;
        }

        var fullPath = subdirectory.FullName;
        if (state.ExcludedPaths.Contains(TrimSeparators(fullPath)))
        {
            return;
        }

        var child = new DirectoryNode(subdirectory.Name, fullPath, parent);
        parent.AddDirectory(child);
        Interlocked.Increment(ref state.Pending);
        writer.TryWrite(child);
    }

    private void AddFile(DirectoryNode parent, IFileInfo file, ScanState state)
    {
        long size;
        DateTime lastWrite;
        try
        {
            // Some reparse point files (dedup, cloud placeholders) are real files; only skip actual links.
            if (IsReparsePoint(file) && file.LinkTarget is not null)
            {
                Interlocked.Increment(ref state.SkippedLinkCount);
                return;
            }

            size = file.Length;
            lastWrite = file.LastWriteTimeUtc;
        }
        catch (IOException)
        {
            // File vanished or cannot be queried; ignore it.
            return;
        }
        catch (UnauthorizedAccessException)
        {
            return;
        }

        var allocation = _allocatedSizeProvider.GetAllocationInfo(file.FullName, size);
        var isDuplicate = allocation.HardlinkIdentity is { } identity && !state.SeenHardlinks.TryAdd(identity, 0);
        if (isDuplicate)
        {
            Interlocked.Increment(ref state.HardlinkDuplicateCount);
        }
        else
        {
            Interlocked.Add(ref state.BytesScanned, size);
        }

        parent.AddFile(new FileNode(file.Name, parent, size, allocation.Allocated, lastWrite, isDuplicate));
        Interlocked.Increment(ref state.FilesScanned);
    }

    private static bool IsReparsePoint(IFileSystemInfo info) =>
        (info.Attributes & FileAttributes.ReparsePoint) != 0;

    private static void MarkError(DirectoryNode directory, ScanState state, string message, bool accessDenied)
    {
        directory.MarkError(message, accessDenied);
        Interlocked.Increment(ref state.ErrorCount);
    }

    private static string TrimSeparators(string path)
    {
        var trimmed = path.TrimEnd('/', '\\');
        return trimmed.Length == 0 ? path : trimmed;
    }

    private static async Task ReportProgressLoopAsync(
        ScanState state,
        IProgress<ScanProgress> progress,
        TimeSpan interval,
        CancellationToken cancellationToken)
    {
        if (interval <= TimeSpan.Zero)
        {
            interval = TimeSpan.FromMilliseconds(100);
        }

        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                progress.Report(state.Snapshot());
            }
        }
        catch (OperationCanceledException)
        {
            // Scan finished or was cancelled.
        }
    }

    private sealed class ScanState
    {
        public ScanState(ScanOptions options, StringComparer comparer)
        {
            // Excluded paths come from the settings and may use "/" on Windows; FullName always uses a backslash.
            ExcludedPaths = new HashSet<string>(
                options.ExcludedPaths.Select(p => TrimSeparators(PathNormalizer.NormalizeUserInput(p, OperatingSystem.IsWindows()))),
                comparer);
        }

        public Stopwatch Stopwatch { get; } = Stopwatch.StartNew();

        public HashSet<string> ExcludedPaths { get; }

        public ConcurrentDictionary<FileIdentity, byte> SeenHardlinks { get; } = new();

#pragma warning disable SA1401, CA1051 // Fields are updated with Interlocked.
        public int Pending;
        public long FilesScanned;
        public long FoldersScanned;
        public long BytesScanned;
        public int ErrorCount;
        public long SkippedLinkCount;
        public long HardlinkDuplicateCount;
#pragma warning restore SA1401, CA1051

        public volatile string? CurrentPath;

        public ScanProgress Snapshot() => new(
            Interlocked.Read(ref FilesScanned),
            Interlocked.Read(ref FoldersScanned),
            Interlocked.Read(ref BytesScanned),
            Volatile.Read(ref ErrorCount),
            CurrentPath,
            Stopwatch.Elapsed);
    }
}
