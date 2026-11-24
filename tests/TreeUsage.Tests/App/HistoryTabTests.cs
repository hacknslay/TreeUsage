using System.IO.Abstractions.TestingHelpers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Data.Sqlite;
using TreeUsage.App.Settings;
using TreeUsage.App.Theming;
using TreeUsage.App.ViewModels;
using TreeUsage.App.ViewModels.Tabs;
using TreeUsage.App.Views;
using TreeUsage.Core.Scanning;
using TreeUsage.Data.History;

namespace TreeUsage.Tests.App;

public sealed class HistoryTabTests : IDisposable
{
    private const int MiB = 1 << 20;
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "treeusage-historytab-" + Guid.NewGuid().ToString("N"));
    private readonly MockFileSystem _fs = new();

    public HistoryTabTests()
    {
        _fs.AddFile(TestTrees.P("photos", "a.jpg"), new MockFileData(new byte[2 * MiB]));
        _fs.AddFile(TestTrees.P("photos", "2026", "b.jpg"), new MockFileData(new byte[MiB + 1]));
        _fs.AddFile(TestTrees.P("docs", "c.pdf"), new MockFileData(new byte[MiB + MiB / 2]));
        _fs.AddFile(TestTrees.P("tiny", "d.txt"), new MockFileData(new byte[1000]));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private SqliteHistoryRepository Repo() => new(Path.Combine(_dir, "history.db"));

    private MainWindowViewModel CreateVm(IHistoryRepository repo, HistorySettings? settings = null) =>
        new(new DiskScanner(_fs, LogicalSizeProvider.Instance), new TestTrees.FakeDriveProvider(), new ScanOptions(),
            history: repo, historySettings: settings)
        {
            Path = TestTrees.Root,
        };

    private static async Task ScanAsync(MainWindowViewModel vm)
    {
        vm.Path = TestTrees.Root;
        await vm.ScanCommand.ExecuteAsync(null);
        await vm.HistorySave;
    }

    [Fact]
    public async Task Every_scan_is_saved_and_two_scans_are_compared()
    {
        var repo = Repo();
        var vm = CreateVm(repo);
        await ScanAsync(vm);
        _fs.AddFile(TestTrees.P("photos", "2026", "new.jpg"), new MockFileData(new byte[3 * MiB]));
        _fs.Directory.Delete(TestTrees.P("docs"), recursive: true);
        await ScanAsync(vm);

        vm.SelectedTab = InfoTab.History;
        await vm.History.Completion;

        vm.History.Roots.Should().Equal(TestTrees.Root);
        vm.History.SelectedRoot.Should().Be(TestTrees.Root);
        vm.History.Scans.Should().HaveCount(2);
        vm.History.NewerScan.Should().BeSameAs(vm.History.Scans[0]);
        vm.History.OlderScan.Should().BeSameAs(vm.History.Scans[1]);
        vm.History.Scans[0].Fraction.Should().Be(1);

        var changes = vm.History.Changes;
        changes.Select(c => c.RelativePath).Should().Equal("photos", "photos/2026", "", "docs");
        changes.Single(c => c.RelativePath == "photos/2026").Delta.Should().Be(3 * MiB);
        changes.Single(c => c.RelativePath == "docs").Should().Match<HistoryChangeRow>(c => c.After == null && c.PercentText == "removed");
        changes.Should().NotContain(c => c.RelativePath == "tiny", "folders below 1 MiB are not stored");
        vm.History.ComparisonSummary.Should().Contain("4 folders changed");
    }

    [Fact]
    public async Task Saving_can_be_switched_off()
    {
        var repo = Repo();
        var vm = CreateVm(repo, new HistorySettings { SaveEveryScan = false });

        await ScanAsync(vm);

        repo.Roots().Should().BeEmpty();
    }

    [Fact]
    public async Task Old_scans_are_pruned()
    {
        var repo = Repo();
        var vm = CreateVm(repo, new HistorySettings { KeepPerRoot = 2 });

        for (var i = 0; i < 4; i++)
        {
            await ScanAsync(vm);
        }

        repo.Scans(TestTrees.Root).Should().HaveCount(2);
    }

    [Fact]
    public async Task Opening_a_changed_folder_selects_it_in_the_tree()
    {
        var vm = CreateVm(Repo());
        await ScanAsync(vm);
        _fs.AddFile(TestTrees.P("photos", "2026", "new.jpg"), new MockFileData(new byte[3 * MiB]));
        await ScanAsync(vm);
        vm.SelectedTab = InfoTab.History;
        await vm.History.Completion;

        vm.History.Open(vm.History.Changes.Single(c => c.RelativePath == "photos/2026"));

        vm.Tree.SelectedRow!.Node.FullPath.Should().Be(TestTrees.P("photos", "2026"));
    }

    [Fact]
    public async Task Removed_folders_cannot_be_opened()
    {
        var vm = CreateVm(Repo());
        await ScanAsync(vm);
        _fs.Directory.Delete(TestTrees.P("docs"), recursive: true);
        await ScanAsync(vm);
        vm.SelectedTab = InfoTab.History;
        await vm.History.Completion;
        var selected = vm.Tree.SelectedRow;

        vm.History.Open(vm.History.Changes.Single(c => c.RelativePath == "docs"));

        vm.Tree.SelectedRow.Should().BeSameAs(selected, "the folder no longer exists");
    }

    [Fact]
    public async Task Switching_the_size_mode_reloads_the_values()
    {
        var vm = CreateVm(Repo());
        await ScanAsync(vm);
        vm.SelectedTab = InfoTab.History;
        await vm.History.Completion;

        vm.UseAllocatedSize = false;
        await vm.History.Completion;

        vm.History.Metric.Should().Be(SizeMetric.Size);
        vm.History.Scans[0].Value.Should().Be(vm.LastResult!.Root.Size);
    }

    [Fact]
    public async Task Without_saved_scans_an_explanation_is_shown()
    {
        var vm = CreateVm(Repo(), new HistorySettings { SaveEveryScan = false });
        await ScanAsync(vm);

        vm.SelectedTab = InfoTab.History;
        await vm.History.Completion;

        vm.History.HasScans.Should().BeFalse();
        vm.History.EmptyText.Should().Contain("saved automatically");
    }

    [Fact]
    public void Options_save_the_history_settings()
    {
        var store = new MemorySettingsStore();
        var settings = HistorySettings.FromAppSettings(store.Settings);
        var vm = new OptionsViewModel(new ThemeService(store), store: store, historySettings: settings, historyDatabasePath: "/x/history.db");
        vm.SaveEveryScan.Should().BeTrue();
        vm.HistoryKeepPerRoot.Should().Be(30);

        vm.SaveEveryScan = false;
        vm.HistoryKeepPerRoot = 1000;

        settings.SaveEveryScan.Should().BeFalse();
        settings.KeepPerRoot.Should().Be(500);
        store.Settings.HistoryEnabled.Should().BeFalse();
        store.Settings.HistoryKeepPerRoot.Should().Be(500);
        vm.HistoryDatabasePath.Should().Be("/x/history.db");
    }

    [AvaloniaFact]
    public async Task History_tab_renders_scans_and_changes()
    {
        var vm = CreateVm(Repo());
        await ScanAsync(vm);
        _fs.AddFile(TestTrees.P("photos", "2026", "new.jpg"), new MockFileData(new byte[3 * MiB]));
        _fs.Directory.Delete(TestTrees.P("docs"), recursive: true);
        await ScanAsync(vm);
        var window = new MainWindow { DataContext = vm, Width = 1600, Height = 1000 };
        window.Show();
        window.FindControl<TabControl>("InfoTabs")!.SelectedIndex = (int)InfoTab.History;
        Dispatcher.UIThread.RunJobs();
        await vm.History.Completion;
        Dispatcher.UIThread.RunJobs();

        window.FindControl<DataGrid>("HistoryScansGrid")!.IsEffectivelyVisible.Should().BeTrue();
        window.FindControl<DataGrid>("HistoryChangesGrid")!.ItemsSource!.Cast<object>().Should().HaveCount(4);
        window.FindControl<ComboBox>("HistoryNewerBox")!.SelectedItem.Should().BeSameAs(vm.History.Scans[0]);
        window.FindControl<ComboBox>("HistoryNewerBox")!.GetVisualDescendants().OfType<TextBlock>()
            .Where(t => !string.IsNullOrEmpty(t.Text)).Select(t => t.Text)
            .Should().ContainSingle().Which.Should().Be(vm.History.Scans[0].DateText, "the selector shows only the date");

        using var frame = window.CaptureRenderedFrame();
        var dir = Path.Combine(AppContext.BaseDirectory, "TestResults");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "tab-history.png"));
        window.Close();
    }
}
