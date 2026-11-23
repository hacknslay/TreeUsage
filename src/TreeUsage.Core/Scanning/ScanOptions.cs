namespace TreeUsage.Core.Scanning;

/// <summary>Options controlling a scan.</summary>
public sealed record ScanOptions
{
    /// <summary>Maximum number of directories read concurrently.</summary>
    public int MaxDegreeOfParallelism { get; init; } = Math.Clamp(Environment.ProcessorCount, 1, 8);

    /// <summary>
    /// Absolute paths that are not scanned (including everything below them), unless the path is the scan root itself.
    /// </summary>
    public IReadOnlyCollection<string> ExcludedPaths { get; init; } = [];

    /// <summary>Interval in which <see cref="ScanProgress"/> is reported.</summary>
    public TimeSpan ProgressInterval { get; init; } = TimeSpan.FromMilliseconds(100);
}
