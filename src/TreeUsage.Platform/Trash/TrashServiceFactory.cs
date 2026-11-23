using System.IO.Abstractions;
using TreeUsage.Core.Deletion;
using TreeUsage.Platform.Linux;
using TreeUsage.Platform.Windows;

namespace TreeUsage.Platform.Trash;

public static class TrashServiceFactory
{
    public static ITrashService CreateForCurrentPlatform()
    {
        if (OperatingSystem.IsWindows())
        {
            return new WindowsRecycleBin();
        }

        if (OperatingSystem.IsLinux())
        {
            return new FreedesktopTrash(new FileSystem(), new LinuxTrashEnvironment());
        }

        return new UnsupportedTrash();
    }

    private sealed class UnsupportedTrash : ITrashService
    {
        public TrashResult MoveToTrash(string path) => TrashResult.Fail("Moving to the trash is not supported on this system.");
    }
}
