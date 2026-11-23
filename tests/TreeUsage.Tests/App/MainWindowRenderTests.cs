using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using TreeUsage.App.ViewModels;
using TreeUsage.App.Views;
using TreeUsage.Core.Drives;
using TreeUsage.Core.Scanning;

namespace TreeUsage.Tests.App;

public class MainWindowRenderTests
{
    /// <summary>Renders the main window after a scan and stores a PNG (TestResults/main-window.png) for visual review.</summary>
    [AvaloniaFact]
    public async Task Main_window_renders_scanned_tree()
    {
        var drives = new[]
        {
            new DriveModel("/", "/", "ext4", DriveKind.Fixed, 750L << 30, 210L << 30),
            new DriveModel("/mnt/nas", "/mnt/nas", "cifs", DriveKind.Network, 3500L << 30, 3100L << 30),
        };
        var vm = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateFileSystem(), new TestTrees.BlockSizeProvider(4096)),
            new TestTrees.FakeDriveProvider(drives),
            new ScanOptions())
        {
            Path = TestTrees.Root,
        };
        var window = new MainWindow { DataContext = vm };
        window.Show();

        await vm.ScanCommand.ExecuteAsync(null);
        vm.Tree.Expand(vm.Tree.Rows.Single(r => r.Name == "big"));
        Dispatcher.UIThread.RunJobs();

        using var frame = window.CaptureRenderedFrame();
        frame.Should().NotBeNull();

        var dir = Path.Combine(AppContext.BaseDirectory, "TestResults");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "main-window.png"));

        window.Close();
    }
}
