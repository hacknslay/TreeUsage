using System.IO.Abstractions.TestingHelpers;
using TreeUsage.Core.Drives;
using TreeUsage.Core.Model;
using TreeUsage.Core.Scanning;
using XFS = System.IO.Abstractions.TestingHelpers.MockUnixSupport;

namespace TreeUsage.Tests.App;

internal static class TestTrees
{
    public static readonly string Root = XFS.Path(@"C:\data");

    public static string P(params string[] parts) => Path.Combine([Root, .. parts]);

    /// <summary>
    /// big/ 9000 B, small/ 1000 B, top.bin 500 B. Allocated uses 4096 blocks: big has 3 files (3 blocks), small 1 file.
    /// With logical size "big" is largest; by allocated "big" (12288) &gt; small (4096) &gt; top.bin (4096).
    /// </summary>
    public static MockFileSystem CreateFileSystem()
    {
        var fs = new MockFileSystem();
        fs.AddFile(P("big", "a.bin"), new MockFileData(new byte[3000]));
        fs.AddFile(P("big", "b.bin"), new MockFileData(new byte[3000]));
        fs.AddFile(P("big", "sub", "c.bin"), new MockFileData(new byte[3000]));
        fs.AddFile(P("small", "d.bin"), new MockFileData(new byte[1000]));
        fs.AddFile(P("top.bin"), new MockFileData(new byte[500]));
        return fs;
    }

    public static async Task<DirectoryNode> ScanAsync()
    {
        var scanner = new DiskScanner(CreateFileSystem(), new BlockSizeProvider(4096));
        return (await scanner.ScanAsync(Root)).Root;
    }

    internal sealed class BlockSizeProvider(long block) : IAllocatedSizeProvider
    {
        public FileAllocationInfo GetAllocationInfo(string path, long logicalSize) =>
            new((logicalSize + block - 1) / block * block, null);
    }

    internal sealed class FakeDriveProvider(params DriveModel[] drives) : IDriveProvider
    {
        public IReadOnlyList<DriveModel> GetDrives() => drives;
    }
}
