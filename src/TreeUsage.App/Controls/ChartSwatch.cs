using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using TreeUsage.App.ViewModels;

namespace TreeUsage.App.Controls;

/// <summary>Small color square for a chart legend entry; follows theme changes.</summary>
public sealed class ChartSwatch : Control
{
    public static readonly StyledProperty<IChartColored?> ItemProperty =
        AvaloniaProperty.Register<ChartSwatch, IChartColored?>(nameof(Item));

    static ChartSwatch() => AffectsRender<ChartSwatch>(ItemProperty);

    public ChartSwatch()
    {
        ResourcesChanged += (_, _) => InvalidateVisual();
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    public IChartColored? Item
    {
        get => GetValue(ItemProperty);
        set => SetValue(ItemProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Item is { } item)
        {
            context.DrawRectangle(ChartBrushes.Get(this, item), null, new Rect(Bounds.Size), 3, 3);
        }
    }
}
