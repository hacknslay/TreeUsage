using TreeUsage.Charts.Pie;

namespace TreeUsage.Tests.Charts;

public class PieLayoutTests
{
    private static PieItem I(string label, long value) => new(label, value, label);

    [Fact]
    public void Slices_are_sorted_descending_and_cover_full_circle()
    {
        var slices = PieLayout.Compute([I("b", 200), I("a", 500), I("c", 300)]);

        slices.Select(s => s.Label).Should().Equal("a", "c", "b");
        slices[0].StartAngle.Should().Be(0);
        slices[0].SweepAngle.Should().BeApproximately(180, 1e-9);
        slices[1].StartAngle.Should().BeApproximately(180, 1e-9);
        slices.Sum(s => s.SweepAngle).Should().BeApproximately(360, 1e-9);
        slices[^1].EndAngle.Should().Be(360);
        slices.Sum(s => s.Fraction).Should().BeApproximately(1, 1e-9);
        slices.Select(s => s.ColorIndex).Should().Equal(0, 1, 2);
        slices[0].Tag.Should().Be("a");
    }

    [Fact]
    public void Small_items_are_grouped_into_others()
    {
        var slices = PieLayout.Compute(
            [I("big", 900), I("s1", 10), I("s2", 10), I("s3", 5), I("mid", 75)],
            options: new PieLayoutOptions { OthersThreshold = 0.05 });

        slices.Select(s => s.Kind).Should().Equal(PieSliceKind.Item, PieSliceKind.Item, PieSliceKind.Others);
        var others = slices[^1];
        others.Value.Should().Be(25);
        others.Members.Select(m => m.Label).Should().Equal("s1", "s2", "s3");
        others.ColorIndex.Should().Be(-1);
    }

    [Fact]
    public void Others_with_a_single_member_is_shown_as_item()
    {
        var slices = PieLayout.Compute([I("big", 990), I("tiny", 10)], options: new PieLayoutOptions { OthersThreshold = 0.05 });

        slices.Select(s => s.Label).Should().Equal("big", "tiny");
        slices.Should().OnlyContain(s => s.Kind == PieSliceKind.Item);
    }

    [Fact]
    public void Max_item_slices_limits_individual_slices()
    {
        var items = Enumerable.Range(1, 20).Select(i => I($"i{i:D2}", 100)).ToList();

        var slices = PieLayout.Compute(items, options: new PieLayoutOptions { OthersThreshold = 0, MaxItemSlices = 5 });

        slices.Should().HaveCount(6);
        slices.Take(5).Should().OnlyContain(s => s.Kind == PieSliceKind.Item);
        slices[^1].Kind.Should().Be(PieSliceKind.Others);
        slices[^1].Members.Should().HaveCount(15);
    }

    [Fact]
    public void Free_space_is_its_own_last_slice_and_part_of_the_total()
    {
        var slices = PieLayout.Compute([I("a", 250), I("b", 250)], freeSpace: 500);

        slices.Select(s => s.Kind).Should().Equal(PieSliceKind.Item, PieSliceKind.Item, PieSliceKind.FreeSpace);
        slices[0].Fraction.Should().Be(0.25);
        slices[^1].Label.Should().Be(PieLayout.FreeSpaceLabel);
        slices[^1].StartAngle.Should().BeApproximately(180, 1e-9);
        slices[^1].SweepAngle.Should().BeApproximately(180, 1e-9);
    }

    [Fact]
    public void Threshold_is_relative_to_total_including_free_space()
    {
        // 30 of 1000 = 3 % -> grouped at 5 % threshold although it is 30 % of the used space.
        var slices = PieLayout.Compute([I("a", 70), I("b", 15), I("c", 15)], freeSpace: 900,
            new PieLayoutOptions { OthersThreshold = 0.05 });

        slices.Select(s => s.Label).Should().Equal("a", PieLayout.OthersLabel, PieLayout.FreeSpaceLabel);
    }

    [Fact]
    public void Zero_and_empty_input_give_no_slices()
    {
        PieLayout.Compute([]).Should().BeEmpty();
        PieLayout.Compute([I("zero", 0)]).Should().BeEmpty();
    }

    [Fact]
    public void Single_item_fills_the_circle()
    {
        var slices = PieLayout.Compute([I("only", 42), I("zero", 0)]);

        slices.Should().ContainSingle().Which.SweepAngle.Should().Be(360);
    }

    [Theory]
    [InlineData(0, -1, 0)]      // up
    [InlineData(1, 0, 90)]      // right
    [InlineData(0, 1, 180)]     // down
    [InlineData(-1, 0, 270)]    // left
    public void AngleOf_starts_at_top_and_runs_clockwise(double dx, double dy, double expected) =>
        PieLayout.AngleOf(dx, dy).Should().BeApproximately(expected, 1e-9);

    [Fact]
    public void HitTest_finds_slice_by_angle()
    {
        var slices = PieLayout.Compute([I("a", 300), I("b", 100)]);

        PieLayout.HitTest(slices, 10)!.Label.Should().Be("a");
        PieLayout.HitTest(slices, 300)!.Label.Should().Be("b");
        PieLayout.HitTest(slices, -10)!.Label.Should().Be("b");
        PieLayout.HitTest(slices, 360)!.Label.Should().Be("a");
    }
}
