using TreeUsage.Core.Scanning;

namespace TreeUsage.Platform;

/// <summary>OS-specific default scan settings.</summary>
public static class PlatformScanDefaults
{
    /// <summary>Linux pseudo file systems that are excluded by default.</summary>
    public static IReadOnlyList<string> LinuxPseudoFileSystems { get; } = ["/proc", "/sys", "/dev", "/run"];

    public static IReadOnlyList<string> DefaultExcludedPaths =>
        OperatingSystem.IsLinux() ? LinuxPseudoFileSystems : [];

    /// <summary>Scan options with the default exclusions of the current OS.</summary>
    public static ScanOptions CreateOptions() => new() { ExcludedPaths = DefaultExcludedPaths };
}
