using TreeUsage.Core.Model;

namespace TreeUsage.Core.Scanning;

public interface IDiskScanner
{
    /// <summary>Scans <paramref name="rootPath"/> recursively.</summary>
    /// <exception cref="OperationCanceledException">The scan was cancelled.</exception>
    /// <exception cref="DirectoryNotFoundException">The root directory does not exist.</exception>
    Task<ScanResult> ScanAsync(
        string rootPath,
        ScanOptions? options = null,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
