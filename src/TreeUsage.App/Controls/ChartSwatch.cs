using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using TreeUsage.App.ViewModels;

namespace TreeUsage.App.Controls;

/// <summary>Small color square for a chart legend entry; follows theme changes.</summary>
public sealed class ChartSwatch : Control
{
    public static readonly StyledProperty<PieSliceViewModel?> SliceProperty =
        AvaloniaProperty.Register<ChartSwatch, PieSliceViewModel?>(nameof(Slice));

    static ChartSwatch() => AffectsRender<ChartSwatch>(SliceProperty);

    public ChartSwatch()
    {
        ResourcesChanged += (_, _) => InvalidateVisual();
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    public PieSliceViewModel? Slice
    {
        get => GetValue(SliceProperty);
        set => SetValue(SliceProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Slice is { } slice)
        {
            context.DrawRectangle(ChartBrushes.Get(this, slice), null, new Rect(Bounds.Size), 3, 3);
        }
    }
}
