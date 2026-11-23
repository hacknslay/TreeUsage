using TreeUsage.Charts.Bar;

namespace TreeUsage.Tests.Charts;

public class BarLayoutTests
{
    private static BarItem I(string label, long value) => new(label, value, label);

    [Fact]
    public void Bars_are_sorted_and_scaled_to_the_largest()
    {
        var bars = BarLayout.Compute([I("b", 50), I("a", 200), I("c", 150), I("zero", 0)], topCount: 10);

        bars.Select(b => b.Label).Should().Equal("a", "c", "b");
        bars.Select(b => b.LengthFraction).Should().Equal(1.0, 0.75, 0.25);
        bars.Select(b => b.ShareOfTotal).Should().Equal(0.5, 0.375, 0.125);
        bars.Select(b => b.ColorIndex).Should().Equal(0, 1, 2);
        bars[0].Tag.Should().Be("a");
    }

    [Fact]
    public void Items_beyond_top_count_are_grouped_into_others()
    {
        var items = Enumerable.Range(1, 10).Select(i => I($"i{i:D2}", 100 * i)).ToList();

        var bars = BarLayout.Compute(items, topCount: 3);

        bars.Should().HaveCount(4);
        bars.Take(3).Select(b => b.Label).Should().Equal("i10", "i09", "i08");
        var others = bars[^1];
        others.Kind.Should().Be(BarKind.Others);
        others.Value.Should().Be(100 * (1 + 2 + 3 + 4 + 5 + 6 + 7));
        others.Members.Should().HaveCount(7);
        others.ColorIndex.Should().Be(-1);
    }

    [Fact]
    public void Others_longer_than_top_bar_defines_the_scale()
    {
        var items = new[] { I("top", 100) }.Concat(Enumerable.Range(0, 5).Select(i => I($"s{i}", 90))).ToList();

        var bars = BarLayout.Compute(items, topCount: 1);

        bars[^1].Value.Should().Be(450);
        bars[^1].LengthFraction.Should().Be(1);
        bars[0].LengthFraction.Should().BeApproximately(100.0 / 450, 1e-9);
    }

    [Fact]
    public void A_single_remaining_item_is_shown_instead_of_others()
    {
        var bars = BarLayout.Compute([I("a", 3), I("b", 2), I("c", 1)], topCount: 2);

        bars.Select(b => b.Label).Should().Equal("a", "b", "c");
        bars.Should().OnlyContain(b => b.Kind == BarKind.Item);
    }

    [Fact]
    public void Empty_input_gives_no_bars()
    {
        BarLayout.Compute([], 10).Should().BeEmpty();
        BarLayout.Compute([I("zero", 0)], 10).Should().BeEmpty();
    }

    [Fact]
    public void Top_count_below_one_is_treated_as_one()
    {
        BarLayout.Compute([I("a", 3), I("b", 2), I("c", 1)], 0).Should().HaveCount(2);
    }
}
