using Avalonia.Controls;
using Avalonia.Media;
using TreeUsage.App.Theming;
using TreeUsage.App.ViewModels;
using TreeUsage.Charts.Pie;

namespace TreeUsage.App.Controls;

/// <summary>Resolves chart colors from the active theme resources.</summary>
internal static class ChartBrushes
{
    public static IBrush Get(Control control, PieSliceViewModel slice) => slice.Kind switch
    {
        PieSliceKind.Others => Find(control, "ChartOthersBrush"),
        PieSliceKind.FreeSpace => Find(control, "ChartFreeBrush"),
        _ => Find(control, ThemeResources.ChartSeriesKey(Math.Max(0, slice.ColorIndex))),
    };

    public static IBrush Find(Control control, string key) =>
        control.TryFindResource(key, control.ActualThemeVariant, out var value) && value is IBrush brush
            ? brush
            : Brushes.Gray;
}
