using TreeUsage.App.Navigation;

namespace TreeUsage.Tests.Navigation;

public class NavigationHistoryTests
{
    [Fact]
    public void Back_and_forward_walk_the_visited_entries()
    {
        var h = new NavigationHistory<string>();
        h.Visit("a");
        h.Visit("b");
        h.Visit("c");

        h.CanGoForward.Should().BeFalse();
        h.GoBack().Should().Be("b");
        h.GoBack().Should().Be("a");
        h.CanGoBack.Should().BeFalse();
        h.GoBack().Should().BeNull();
        h.Current.Should().Be("a");
        h.GoForward().Should().Be("b");
        h.GoForward().Should().Be("c");
        h.GoForward().Should().BeNull();
    }

    [Fact]
    public void Visiting_after_going_back_drops_forward_entries()
    {
        var h = new NavigationHistory<string>();
        h.Visit("a");
        h.Visit("b");
        h.Visit("c");
        h.GoBack();

        h.Visit("d");

        h.CanGoForward.Should().BeFalse();
        h.GoBack().Should().Be("b");
        h.Count.Should().Be(3);
    }

    [Fact]
    public void Visiting_the_current_entry_again_is_ignored()
    {
        var h = new NavigationHistory<string>();
        var a = "a";
        h.Visit(a);
        h.Visit(a);

        h.Count.Should().Be(1);
        h.CanGoBack.Should().BeFalse();
    }

    [Fact]
    public void Invalid_entries_are_skipped_and_removed()
    {
        var h = new NavigationHistory<string>();
        h.Visit("a");
        h.Visit("deleted");
        h.Visit("c");

        h.GoBack(e => e != "deleted").Should().Be("a");
        h.Count.Should().Be(2);
        h.GoForward(e => e != "deleted").Should().Be("c");
    }

    [Fact]
    public void Capacity_limits_the_history()
    {
        var h = new NavigationHistory<string>(capacity: 3);
        foreach (var e in new[] { "a", "b", "c", "d" })
        {
            h.Visit(e);
        }

        h.Count.Should().Be(3);
        h.GoBack().Should().Be("c");
        h.GoBack().Should().Be("b");
        h.GoBack().Should().BeNull();
    }

    [Fact]
    public void Clear_resets_everything()
    {
        var h = new NavigationHistory<string>();
        h.Visit("a");
        h.Visit("b");

        h.Clear();

        h.Current.Should().BeNull();
        h.CanGoBack.Should().BeFalse();
        h.CanGoForward.Should().BeFalse();
    }
}
