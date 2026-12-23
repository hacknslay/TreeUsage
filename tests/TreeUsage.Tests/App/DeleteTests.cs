using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using TreeUsage.App.ViewModels;
using TreeUsage.App.Views;
using TreeUsage.Core.Deletion;
using TreeUsage.Core.Model;
using TreeUsage.Core.Scanning;

namespace TreeUsage.Tests.App;

public class DeleteTests
{
    private sealed class FakeTrash : ITrashService
    {
        public List<string> Trashed { get; } = [];

        public string? FailWith { get; set; }

        public TrashResult MoveToTrash(string path)
        {
            if (FailWith is not null)
            {
                return TrashResult.Fail(FailWith);
            }

            Trashed.Add(path);
            return TrashResult.Ok();
        }
    }

    private sealed class FakeConfirmation(bool answer) : IDeleteConfirmation
    {
        public List<DeleteRequest> Requests { get; } = [];

        public Task<bool> ConfirmAsync(DeleteRequest request)
        {
            Requests.Add(request);
            return Task.FromResult(answer);
        }
    }

    private static async Task<(MainWindowViewModel Vm, FakeTrash Trash, FakeConfirmation Confirm)> ScanAsync(
        bool confirm = true, ProtectedPaths? protectedPaths = null)
    {
        var trash = new FakeTrash();
        var confirmation = new FakeConfirmation(confirm);
        var vm = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateFileSystem(), LogicalSizeProvider.Instance),
            new TestTrees.FakeDriveProvider(),
            new ScanOptions(),
            deletion: new DeletionServices(trash, protectedPaths ?? ProtectedPaths.None, confirmation))
        {
            Path = TestTrees.Root,
        };
        await vm.ScanCommand.ExecuteAsync(null);
        return (vm, trash, confirmation);
    }

    private static void Select(MainWindowViewModel vm, string name) =>
        vm.Tree.SelectedRow = vm.Tree.Rows.Single(r => r.Name == name);

    [Fact]
    public async Task Confirmed_folder_is_trashed_and_removed_from_tree_and_charts()
    {
        var (vm, trash, confirm) = await ScanAsync();
        vm.Tree.Expand(vm.Tree.Rows.Single(r => r.Name == "big"));
        Select(vm, "big");

        await vm.DeleteCommand.ExecuteAsync(null);

        confirm.Requests.Should().ContainSingle().Which.Should().Match<DeleteRequest>(r =>
            r.IsDirectory && r.Name == "big" && r.Size == 9000 && r.FileCount == 3 && r.FolderCount == 1);
        trash.Trashed.Should().Equal(TestTrees.P("big"));
        vm.Tree.Rows.Select(r => r.Name).Should().Equal(TestTrees.Root, "small", "top.bin");
        vm.Tree.SelectedRow!.Depth.Should().Be(0, "the row above (here the parent) is selected");
        vm.LastResult!.Root.Size.Should().Be(1500);
        vm.LastResult.Root.FileCount.Should().Be(2);
        vm.Pie.Slices.Select(s => s.Label).Should().Equal("small", "top.bin");
        vm.StatusText.Should().Contain("Moved \"big\"");
    }

    [Fact]
    public async Task Trashing_a_file_keeps_expanded_folders()
    {
        var (vm, trash, _) = await ScanAsync();
        vm.Tree.Expand(vm.Tree.Rows.Single(r => r.Name == "big"));
        Select(vm, "a.bin");

        await vm.DeleteCommand.ExecuteAsync(null);

        trash.Trashed.Should().Equal(TestTrees.P("big", "a.bin"));
        vm.Tree.Rows.Select(r => r.Name).Should().Contain(["sub", "b.bin"]).And.NotContain("a.bin");
        vm.Tree.SelectedRow!.Name.Should().Be("sub", "the row above the deleted file is selected");
        vm.Tree.Rows.Single(r => r.Name == "big").Value.Should().Be(6000);
    }

    [Fact]
    public async Task Cancelled_confirmation_deletes_nothing()
    {
        var (vm, trash, confirm) = await ScanAsync(confirm: false);
        Select(vm, "small");

        await vm.DeleteCommand.ExecuteAsync(null);

        confirm.Requests.Should().ContainSingle();
        trash.Trashed.Should().BeEmpty();
        vm.Tree.Rows.Select(r => r.Name).Should().Contain("small");
        vm.StatusText.Should().Be("Nothing was deleted.");
    }

    [Fact]
    public async Task Protected_paths_are_refused_without_asking()
    {
        var (vm, trash, confirm) = await ScanAsync(protectedPaths: new ProtectedPaths([], [TestTrees.P("big")], false));
        Select(vm, "big");

        await vm.DeleteCommand.ExecuteAsync(null);

        confirm.Requests.Should().BeEmpty();
        trash.Trashed.Should().BeEmpty();
        vm.StatusText.Should().Contain("Cannot move").And.Contain("protected");
    }

    [Fact]
    public async Task The_scan_root_is_refused()
    {
        var (vm, trash, confirm) = await ScanAsync();
        vm.Tree.SelectedRow = vm.Tree.Rows[0];

        await vm.DeleteCommand.ExecuteAsync(null);

        confirm.Requests.Should().BeEmpty();
        trash.Trashed.Should().BeEmpty();
        vm.StatusText.Should().Contain("scanned folder");
    }

    [Fact]
    public async Task Trash_failure_leaves_the_tree_unchanged()
    {
        var (vm, trash, _) = await ScanAsync();
        trash.FailWith = "Permission denied";
        Select(vm, "small");

        await vm.DeleteCommand.ExecuteAsync(null);

        vm.Tree.Rows.Select(r => r.Name).Should().Contain("small");
        vm.LastResult!.Root.Size.Should().Be(10500);
        vm.StatusText.Should().Contain("Permission denied");
    }

    [Fact]
    public async Task Deleted_folders_are_skipped_by_back_navigation()
    {
        var (vm, _, _) = await ScanAsync();
        vm.Pie.OpenSliceCommand.Execute(vm.Pie.Slices.Single(s => s.Label == "big"));
        vm.GoUpCommand.Execute(null);
        Select(vm, "big");

        await vm.DeleteCommand.ExecuteAsync(null);
        vm.BackCommand.Execute(null);

        vm.Pie.Directory!.FullPath.Should().Be(TestTrees.Root);
        vm.Tree.Rows.Select(r => r.Name).Should().NotContain("big");
    }

    [Fact]
    public void Delete_is_disabled_without_services()
    {
        var vm = new MainWindowViewModel(
            new DiskScanner(TestTrees.CreateFileSystem(), LogicalSizeProvider.Instance), new TestTrees.FakeDriveProvider(), new ScanOptions());

        vm.DeleteCommand.CanExecute(null).Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task Confirmation_dialog_returns_the_users_choice()
    {
        var owner = new Window();
        owner.Show();
        var confirmation = new DialogDeleteConfirmation(() => owner);
        var request = new DeleteRequest("/home/alice/Downloads/old", "old", true, 5L << 30, 1234, 56);

        var pending = confirmation.ConfirmAsync(request);
        Dispatcher.UIThread.RunJobs();
        var dialog = owner.OwnedWindows.OfType<ConfirmDeleteWindow>().Single();
        dialog.FindControl<TextBlock>("PathText")!.Text.Should().Be("/home/alice/Downloads/old");
        dialog.FindControl<Button>("CancelButton")!.IsDefault.Should().BeTrue("Enter must not delete");

        using (var frame = dialog.CaptureRenderedFrame())
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "TestResults");
            Directory.CreateDirectory(dir);
            frame!.Save(Path.Combine(dir, "confirm-delete.png"));
        }

        dialog.FindControl<Button>("ConfirmButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        (await pending).Should().BeTrue();
        owner.Close();
    }

    [AvaloniaFact]
    public async Task Delete_key_in_the_tree_starts_deletion()
    {
        var (vm, trash, _) = await ScanAsync();
        var window = new MainWindow { DataContext = vm };
        window.Show();
        Select(vm, "small");
        var tree = window.FindControl<ListBox>("TreeList")!;
        Dispatcher.UIThread.RunJobs();
        var container = tree.ContainerFromItem(vm.Tree.SelectedRow!)!;
        container.Focus();
        Dispatcher.UIThread.RunJobs();
        window.FocusManager!.GetFocusedElement().Should().BeSameAs(container);

        window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
        Dispatcher.UIThread.RunJobs();
        await (vm.DeleteCommand.ExecutionTask ?? Task.CompletedTask); // the trash runs on a background thread

        trash.Trashed.Should().Equal(TestTrees.P("small"));
        window.FindControl<MenuItem>("TrashMenuItem").Should().NotBeNull();
        window.Close();
    }

    [Fact]
    public async Task After_deleting_the_row_above_is_selected()
    {
        var (vm, _, _) = await ScanAsync();
        Select(vm, "top.bin"); // rows: /data, big, small, top.bin

        await vm.DeleteCommand.ExecuteAsync(null);

        vm.Tree.SelectedRow!.Name.Should().Be("small");
        vm.Path.Should().Be(TestTrees.P("small"));
    }
}
