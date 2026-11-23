using TreeUsage.Core.Scanning;
using TreeUsage.Platform.Linux;
using TreeUsage.Platform.Windows;

namespace TreeUsage.Platform;

public static class AllocatedSizeProviderFactory
{
    /// <summary>Creates the provider for the current operating system (logical sizes on unsupported systems).</summary>
    public static IAllocatedSizeProvider CreateForCurrentPlatform()
    {
        if (OperatingSystem.IsWindows())
        {
            return new WindowsAllocatedSizeProvider();
        }

        if (OperatingSystem.IsLinux())
        {
            return new LinuxAllocatedSizeProvider();
        }

        return LogicalSizeProvider.Instance;
    }
}
