namespace TreeUsage.Core.Model;

/// <summary>Result of a completed scan.</summary>
public sealed record ScanResult(
    DirectoryNode Root,
    DateTime StartedUtc,
    TimeSpan Duration,
    int ErrorCount,
    long SkippedLinkCount,
    long HardlinkDuplicateCount);
