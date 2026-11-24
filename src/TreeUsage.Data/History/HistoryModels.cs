namespace TreeUsage.Data.History;

/// <summary>One saved scan.</summary>
public sealed record ScanSummary(
    long Id,
    string RootPath,
    DateTime StartedUtc,
    TimeSpan Duration,
    long Size,
    long Allocated,
    long FileCount,
    long FolderCount,
    int ErrorCount);

/// <summary>Totals of one saved folder.</summary>
/// <param name="RelativePath">Path relative to the scan root with '/' separators; empty for the root.</param>
public sealed record FolderRecord(string RelativePath, long Size, long Allocated, long FileCount, long FolderCount);

/// <summary>A folder in two scans. <see cref="Before"/> or <see cref="After"/> is null if the folder was
/// missing or below the stored minimum size in that scan.</summary>
public sealed record FolderChange(string RelativePath, FolderRecord? Before, FolderRecord? After)
{
    public long SizeDelta => (After?.Size ?? 0) - (Before?.Size ?? 0);

    public long AllocatedDelta => (After?.Allocated ?? 0) - (Before?.Allocated ?? 0);
}

/// <summary>Stores scans and compares them.</summary>
public interface IHistoryRepository
{
    /// <summary>Saves the totals of the scan and of all folders with at least <paramref name="minFolderBytes"/>.</summary>
    /// <returns>Id of the saved scan.</returns>
    long Save(TreeUsage.Core.Model.ScanResult result, long minFolderBytes = HistoryDefaults.MinFolderBytes);

    /// <summary>Deletes all but the newest <paramref name="keep"/> scans of <paramref name="rootPath"/>.</summary>
    /// <returns>Number of deleted scans.</returns>
    int Prune(string rootPath, int keep);

    /// <summary>All scanned root paths, most recently scanned first.</summary>
    IReadOnlyList<string> Roots();

    /// <summary>Scans of one root, newest first.</summary>
    IReadOnlyList<ScanSummary> Scans(string rootPath);

    IReadOnlyList<FolderRecord> Folders(long scanId);

    /// <summary>Folders of both scans, largest absolute change of the allocated size first.</summary>
    IReadOnlyList<FolderChange> Compare(long olderScanId, long newerScanId);

    bool Delete(long scanId);
}

public static class HistoryDefaults
{
    /// <summary>Folders smaller than 1 MiB are not stored.</summary>
    public const long MinFolderBytes = 1L << 20;

    public const int KeepPerRoot = 30;
}
