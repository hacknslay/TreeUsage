using Avalonia;
using Avalonia.Headless.XUnit;
using TreeUsage.App.Controls;
using TreeUsage.App.ViewModels;
using TreeUsage.Charts.Pie;

namespace TreeUsage.Tests.App;

public class PieChartControlTests
{
    private static PieChart CreateChart()
    {
        var slices = PieLayout.Compute([new PieItem("a", 750), new PieItem("b", 250)])
            .Select(s => new PieSliceViewModel(s)).ToList();
        var chart = new PieChart { Slices = slices, Width = 220, Height = 220 };
        chart.Measure(new Size(220, 220));
        chart.Arrange(new Rect(0, 0, 220, 220));
        return chart;
    }

    [AvaloniaFact]
    public void HitTest_maps_points_to_slices_and_center()
    {
        var chart = CreateChart();

        // Right of center lies in "a" (0..270 degrees), left in "b" (270..360).
        chart.HitTestSlice(new Point(200, 110), out _)!.Slice.Label.Should().Be("a");
        chart.HitTestSlice(new Point(20, 110), out _)!.Slice.Label.Should().Be("b");

        chart.HitTestSlice(new Point(110, 110), out var isCenter).Should().BeNull();
        isCenter.Should().BeTrue();

        chart.HitTestSlice(new Point(2, 2), out isCenter).Should().BeNull();
        isCenter.Should().BeFalse();
    }
}
