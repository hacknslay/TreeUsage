using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using TreeUsage.App.ViewModels;

namespace TreeUsage.App.Controls;

/// <summary>A horizontal bar filling <see cref="Fraction"/> of the available width in the item's theme color.</summary>
public sealed class BarFill : Control
{
    public static readonly StyledProperty<IChartColored?> ItemProperty =
        AvaloniaProperty.Register<BarFill, IChartColored?>(nameof(Item));

    public static readonly StyledProperty<double> FractionProperty =
        AvaloniaProperty.Register<BarFill, double>(nameof(Fraction));

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<BarFill, IBrush?>(nameof(TrackBrush));

    static BarFill() => AffectsRender<BarFill>(ItemProperty, FractionProperty, TrackBrushProperty);

    public BarFill()
    {
        ResourcesChanged += (_, _) => InvalidateVisual();
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    public IChartColored? Item
    {
        get => GetValue(ItemProperty);
        set => SetValue(ItemProperty, value);
    }

    /// <summary>Filled share of the width, 0..1.</summary>
    public double Fraction
    {
        get => GetValue(FractionProperty);
        set => SetValue(FractionProperty, value);
    }

    public IBrush? TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var size = Bounds.Size;
        var radius = size.Height / 2;
        if (TrackBrush is { } track)
        {
            context.DrawRectangle(track, null, new Rect(size), radius, radius);
        }

        if (Item is not { } item || Fraction <= 0)
        {
            return;
        }

        // Keep tiny values visible as a dot.
        var width = Math.Max(size.Height, size.Width * Math.Clamp(Fraction, 0, 1));
        context.DrawRectangle(ChartBrushes.Get(this, item), null, new Rect(0, 0, width, size.Height), radius, radius);
    }
}
