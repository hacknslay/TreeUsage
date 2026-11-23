using TreeUsage.Charts.Treemap;

namespace TreeUsage.Tests.Charts;

public class TreemapLayoutTests
{
    private sealed record Node(string Name, long Own, IReadOnlyList<Node> Kids)
    {
        public long Value => Kids.Count == 0 ? Own : Kids.Sum(k => k.Value);
    }

    private static Node Leaf(string name, long value) => new(name, value, []);

    private static Node Dir(string name, params Node[] kids) => new(name, 0, kids);

    private static readonly LayoutRect Bounds = new(10, 20, 600, 400);

    private static void ShouldBeInside(LayoutRect inner, LayoutRect outer)
    {
        inner.X.Should().BeGreaterThanOrEqualTo(outer.X - 1e-6);
        inner.Y.Should().BeGreaterThanOrEqualTo(outer.Y - 1e-6);
        inner.Right.Should().BeLessThanOrEqualTo(outer.Right + 1e-6);
        inner.Bottom.Should().BeLessThanOrEqualTo(outer.Bottom + 1e-6);
    }

    private static bool Overlap(LayoutRect a, LayoutRect b) =>
        a.X < b.Right - 1e-6 && b.X < a.Right - 1e-6 && a.Y < b.Bottom - 1e-6 && b.Y < a.Bottom - 1e-6;

    [Fact]
    public void Areas_sum_to_bounds_and_are_proportional_to_values()
    {
        long[] values = [600, 600, 400, 400, 300, 200, 200, 100, 50, 3];

        var rects = TreemapLayout.Squarify(values, v => v, Bounds);

        rects.Sum(r => r.Rect.Area).Should().BeApproximately(Bounds.Area, 1e-6);
        var total = values.Sum();
        foreach (var (value, rect) in rects)
        {
            rect.Area.Should().BeApproximately(Bounds.Area * value / total, 1e-6);
        }
    }

    [Fact]
    public void Rects_stay_inside_bounds_and_do_not_overlap()
    {
        var values = Enumerable.Range(1, 40).Select(i => (long)(i * i % 97 + 1)).ToList();

        var rects = TreemapLayout.Squarify(values, v => v, Bounds).Select(r => r.Rect).ToList();

        rects.Should().HaveCount(40);
        foreach (var r in rects)
        {
            ShouldBeInside(r, Bounds);
        }

        for (var i = 0; i < rects.Count; i++)
        {
            for (var j = i + 1; j < rects.Count; j++)
            {
                Overlap(rects[i], rects[j]).Should().BeFalse($"rect {i} and {j} must not overlap");
            }
        }
    }

    [Fact]
    public void Equal_items_in_a_square_become_squares()
    {
        var rects = TreemapLayout.Squarify(Enumerable.Repeat(1L, 16), v => v, new LayoutRect(0, 0, 400, 400));

        rects.Should().OnlyContain(r => r.Rect.AspectRatio < 1.01);
    }

    [Fact]
    public void Aspect_ratios_are_much_better_than_slice_and_dice()
    {
        // Slice-and-dice would create 50 slivers of 12 x 400 (ratio ~33).
        var values = Enumerable.Range(1, 50).Select(i => (long)(1000 / i)).ToList();

        var rects = TreemapLayout.Squarify(values, v => v, Bounds);

        // The paper's squarified results stay small on average; very small tail items may be thinner.
        var ratios = rects.Select(r => r.Rect.AspectRatio).ToList();
        ratios.Average().Should().BeLessThan(3);
        ratios.Take(10).Should().OnlyContain(r => r < 3);
    }

    [Fact]
    public void Zero_values_and_empty_bounds_are_ignored()
    {
        TreemapLayout.Squarify(new long[] { 0, 5 }, v => v, Bounds).Should().ContainSingle()
            .Which.Rect.Should().Be(Bounds);
        TreemapLayout.Squarify(new long[] { 5 }, v => v, new LayoutRect(0, 0, 0, 10)).Should().BeEmpty();
        TreemapLayout.Squarify(Array.Empty<long>(), v => v, Bounds).Should().BeEmpty();
    }

    private static Node SampleTree() => Dir("root",
        Dir("a", Leaf("a1", 400), Leaf("a2", 200), Dir("a3", Leaf("a3x", 100), Leaf("a3y", 100))),
        Dir("b", Leaf("b1", 300)),
        Leaf("c", 100));

    [Fact]
    public void Nested_children_lie_inside_their_parent_content_area()
    {
        var root = SampleTree();
        var options = new TreemapOptions { Padding = 3, HeaderHeight = 14, MinHeaderCellSize = 40 };

        var cells = TreemapLayout.LayoutNested(root, n => n.Value, n => n.Kids, Bounds, options).ToList();

        cells.Select(c => c.Item.Name).Should().Contain(["a", "a1", "a2", "a3", "a3x", "a3y", "b", "b1", "c"]);
        var byItem = cells.ToDictionary(c => c.Item);
        foreach (var cell in cells.Where(c => c.Depth > 0))
        {
            var parent = cells.Single(c => c.Item.Kids.Contains(cell.Item));
            ShouldBeInside(cell.Rect, parent.Rect.Deflate(3, 3, 3, 3));
            cell.Depth.Should().Be(parent.Depth + 1);
            cell.TopLevel.Should().Be(parent.TopLevel);
            cells.IndexOf(parent).Should().BeLessThan(cells.IndexOf(cell), "parents are drawn first");
        }

        byItem[root.Kids[0]].HasVisibleChildren.Should().BeTrue();
        byItem[root.Kids[2]].HasVisibleChildren.Should().BeFalse();
        cells.Where(c => c.Depth == 0).Sum(c => c.Rect.Area).Should().BeApproximately(Bounds.Area, 1e-6);
        byItem[root.Kids[0]].TopLevelIndex.Should().Be(0);
        byItem[root.Kids[1]].TopLevelIndex.Should().Be(1);
    }

    [Fact]
    public void Max_depth_limits_nesting()
    {
        var cells = TreemapLayout.LayoutNested(SampleTree(), n => n.Value, n => n.Kids, Bounds, new TreemapOptions { MaxDepth = 1 });

        cells.Should().OnlyContain(c => c.Depth == 0);
        cells.Should().HaveCount(3);
        cells.Should().OnlyContain(c => !c.HasVisibleChildren);
    }

    [Fact]
    public void Cells_below_min_size_are_skipped()
    {
        var root = Dir("root", Leaf("huge", 1_000_000), Leaf("tiny", 1));

        var cells = TreemapLayout.LayoutNested(root, n => n.Value, n => n.Kids, new LayoutRect(0, 0, 100, 100),
            new TreemapOptions { MinCellSize = 2 });

        cells.Select(c => c.Item.Name).Should().Equal("huge");
    }

    [Fact]
    public void Max_cells_caps_the_result()
    {
        var root = Dir("root", Enumerable.Range(0, 500).Select(i => Leaf($"f{i}", 10)).ToArray());

        var cells = TreemapLayout.LayoutNested(root, n => n.Value, n => n.Kids, Bounds, new TreemapOptions { MaxCells = 100 });

        cells.Should().HaveCount(100);
    }

    [Fact]
    public void HitTest_returns_the_deepest_cell()
    {
        var cells = TreemapLayout.LayoutNested(SampleTree(), n => n.Value, n => n.Kids, Bounds);
        var a1 = cells.Single(c => c.Item.Name == "a1");
        var center = (X: a1.Rect.X + (a1.Rect.Width / 2), Y: a1.Rect.Y + (a1.Rect.Height / 2));

        TreemapLayout.HitTest(cells, center.X, center.Y)!.Item.Name.Should().Be("a1");
        TreemapLayout.HitTest(cells, 0, 0).Should().BeNull();
    }
}
