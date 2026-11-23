using TreeUsage.App.ViewModels;

namespace TreeUsage.Tests.App;

public class DirectoryTreeViewModelTests
{
    private static async Task<DirectoryTreeViewModel> LoadAsync(SizeMetric metric = SizeMetric.Allocated)
    {
        var tree = new DirectoryTreeViewModel { Metric = metric };
        tree.Load(await TestTrees.ScanAsync());
        return tree;
    }

    private static string[] Names(DirectoryTreeViewModel tree) => tree.Rows.Select(r => r.Name).ToArray();

    [Fact]
    public async Task Load_shows_root_expanded_with_children_sorted_by_size()
    {
        var tree = await LoadAsync(SizeMetric.Size);

        Names(tree).Should().Equal(TestTrees.Root, "big", "small", "top.bin");
        tree.Rows[0].IsExpanded.Should().BeTrue();
        tree.Rows[0].Percent.Should().Be(100);
        tree.Rows[1].Depth.Should().Be(1);
        tree.Rows[1].Percent.Should().BeApproximately(100.0 * 9000 / 10500, 0.001);
        tree.SelectedRow.Should().BeSameAs(tree.Rows[0]);
    }

    [Fact]
    public async Task Folders_come_before_files_of_equal_size()
    {
        var tree = await LoadAsync(SizeMetric.Allocated);

        // small (1 block) and top.bin (1 block) have the same allocated size.
        Names(tree).Should().Equal(TestTrees.Root, "big", "small", "top.bin");
    }

    [Fact]
    public async Task Expand_and_collapse_insert_and_remove_descendants()
    {
        var tree = await LoadAsync(SizeMetric.Size);
        var big = tree.Rows[1];

        tree.Expand(big);
        Names(tree).Should().Equal(TestTrees.Root, "big", "sub", "a.bin", "b.bin", "small", "top.bin");

        var sub = tree.Rows.Single(r => r.Name == "sub");
        tree.Expand(sub);
        Names(tree).Should().Contain("c.bin");
        tree.Rows.Single(r => r.Name == "c.bin").Depth.Should().Be(3);

        tree.Collapse(big);
        Names(tree).Should().Equal(TestTrees.Root, "big", "small", "top.bin");
        big.IsExpanded.Should().BeFalse();
    }

    [Fact]
    public async Task Toggle_command_expands_row()
    {
        var tree = await LoadAsync();
        var small = tree.Rows.Single(r => r.Name == "small");

        small.ToggleCommand.Execute(null);

        small.IsExpanded.Should().BeTrue();
        Names(tree).Should().Contain("d.bin");
    }

    [Fact]
    public async Task Changing_metric_keeps_expanded_rows_and_selection()
    {
        var tree = await LoadAsync(SizeMetric.Size);
        var big = tree.Rows[1];
        tree.Expand(big);
        tree.SelectedRow = tree.Rows.Single(r => r.Name == "b.bin");

        tree.Metric = SizeMetric.Allocated;

        Names(tree).Should().Contain("a.bin");
        tree.SelectedRow!.Name.Should().Be("b.bin");
        tree.Rows[0].Value.Should().Be(5 * 4096);
    }

    [Fact]
    public async Task Keyboard_navigation_expands_moves_and_collapses()
    {
        var tree = await LoadAsync(SizeMetric.Size);
        tree.SelectedRow = tree.Rows[1]; // big

        tree.NavigateRight(); // expand big
        tree.Rows[1].IsExpanded.Should().BeTrue();

        tree.NavigateRight(); // first child
        tree.SelectedRow!.Name.Should().Be("sub");

        tree.NavigateLeft(); // to parent
        tree.SelectedRow!.Name.Should().Be("big");

        tree.NavigateLeft(); // collapse
        tree.Rows[1].IsExpanded.Should().BeFalse();
        Names(tree).Should().NotContain("a.bin");
    }

    [Fact]
    public void Load_null_clears_rows()
    {
        var tree = new DirectoryTreeViewModel();

        tree.Load(null);

        tree.Rows.Should().BeEmpty();
        tree.SelectedRow.Should().BeNull();
    }

    [Fact]
    public async Task SelectNode_expands_ancestors_and_selects_the_node()
    {
        var tree = await LoadAsync(SizeMetric.Size);
        var sub = ((TreeUsage.Core.Model.DirectoryNode)tree.Rows[1].Node).Directories.Single();

        tree.SelectNode(sub.Files.Single()).Should().BeTrue();

        tree.SelectedRow!.Name.Should().Be("c.bin");
        tree.Rows.Single(r => r.Name == "big").IsExpanded.Should().BeTrue();
        tree.Rows.Single(r => r.Name == "sub").IsExpanded.Should().BeTrue();
    }

    [Fact]
    public async Task SelectNode_rejects_nodes_of_another_tree()
    {
        var tree = await LoadAsync();
        var other = await TestTrees.ScanAsync();

        tree.SelectNode(other).Should().BeFalse();
    }
}
