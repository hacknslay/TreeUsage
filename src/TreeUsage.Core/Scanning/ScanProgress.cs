namespace TreeUsage.Core.Scanning;

/// <summary>Snapshot of scan progress, reported in batches (see <see cref="ScanOptions.ProgressInterval"/>).</summary>
public readonly record struct ScanProgress(
    long FilesScanned,
    long FoldersScanned,
    long BytesScanned,
    int ErrorCount,
    string? CurrentPath,
    TimeSpan Elapsed);
