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

    /// <summary>A larger deterministic tree with several folders, nesting levels and file types.</summary>
    public static MockFileSystem CreateRichFileSystem()
    {
        string[] folders = ["videos", "photos", "projects", "music", "documents", "games", "backup", "misc", "tmp", "cache"];
        string[] extensions = [".mp4", ".jpg", ".cs", ".mp3", ".pdf", ".pak", ".zip", ".txt", ".log", ".bin"];
        var fs = new MockFileSystem();
        var random = new Random(42);
        for (var f = 0; f < folders.Length; f++)
        {
            var weight = folders.Length - f;
            for (var sub = 0; sub < 4; sub++)
            {
                for (var i = 0; i < 6; i++)
                {
                    var ext = extensions[(f + (i % 3)) % extensions.Length];
                    var size = (weight * weight * 400) + random.Next(1, 4000);
                    fs.AddFile(P(folders[f], $"sub{sub}", $"file{i}{ext}"), new MockFileData(new byte[size]));
                }
            }
        }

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
        public DriveModel[] Current { get; set; } = drives;

        public IReadOnlyList<DriveModel> GetDrives() => Current;
    }
}
