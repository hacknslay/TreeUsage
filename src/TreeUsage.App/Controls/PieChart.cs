using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using TreeUsage.App.ViewModels;
using TreeUsage.Charts.Pie;

namespace TreeUsage.App.Controls;

/// <summary>
/// Donut chart that renders precomputed <see cref="PieLayout"/> slices.
/// Hovering highlights a slice, clicking a slice executes <see cref="OpenSliceCommand"/>,
/// clicking the hole executes <see cref="CenterCommand"/>.
/// </summary>
public sealed class PieChart : Control
{
    public static readonly StyledProperty<IReadOnlyList<PieSliceViewModel>?> SlicesProperty =
        AvaloniaProperty.Register<PieChart, IReadOnlyList<PieSliceViewModel>?>(nameof(Slices));

    public static readonly StyledProperty<PieSliceViewModel?> HoveredSliceProperty =
        AvaloniaProperty.Register<PieChart, PieSliceViewModel?>(
            nameof(HoveredSlice), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<ICommand?> OpenSliceCommandProperty =
        AvaloniaProperty.Register<PieChart, ICommand?>(nameof(OpenSliceCommand));

    public static readonly StyledProperty<ICommand?> CenterCommandProperty =
        AvaloniaProperty.Register<PieChart, ICommand?>(nameof(CenterCommand));

    public static readonly StyledProperty<IBrush?> GapBrushProperty =
        AvaloniaProperty.Register<PieChart, IBrush?>(nameof(GapBrush));

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<PieChart, IBrush?>(nameof(TrackBrush));

    public static readonly StyledProperty<double> InnerRadiusRatioProperty =
        AvaloniaProperty.Register<PieChart, double>(nameof(InnerRadiusRatio), 0.6);

    private const double HoverGrow = 6;
    private const double EdgePadding = 4;

    static PieChart()
    {
        AffectsRender<PieChart>(SlicesProperty, HoveredSliceProperty, GapBrushProperty, TrackBrushProperty, InnerRadiusRatioProperty);
    }

    public PieChart()
    {
        ResourcesChanged += (_, _) => InvalidateVisual();
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    public IReadOnlyList<PieSliceViewModel>? Slices
    {
        get => GetValue(SlicesProperty);
        set => SetValue(SlicesProperty, value);
    }

    public PieSliceViewModel? HoveredSlice
    {
        get => GetValue(HoveredSliceProperty);
        set => SetValue(HoveredSliceProperty, value);
    }

    public ICommand? OpenSliceCommand
    {
        get => GetValue(OpenSliceCommandProperty);
        set => SetValue(OpenSliceCommandProperty, value);
    }

    public ICommand? CenterCommand
    {
        get => GetValue(CenterCommandProperty);
        set => SetValue(CenterCommandProperty, value);
    }

    /// <summary>Outline between slices (usually the panel background).</summary>
    public IBrush? GapBrush
    {
        get => GetValue(GapBrushProperty);
        set => SetValue(GapBrushProperty, value);
    }

    /// <summary>Ring shown when there is nothing to display.</summary>
    public IBrush? TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public double InnerRadiusRatio
    {
        get => GetValue(InnerRadiusRatioProperty);
        set => SetValue(InnerRadiusRatioProperty, value);
    }

    private Point Center => new(Bounds.Width / 2, Bounds.Height / 2);

    private double OuterRadius => Math.Max(0, (Math.Min(Bounds.Width, Bounds.Height) / 2) - HoverGrow - EdgePadding);

    private double InnerRadius => OuterRadius * Math.Clamp(InnerRadiusRatio, 0, 0.95);

    public override void Render(DrawingContext context)
    {
        // Transparent background so the whole area receives pointer events.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

        var outer = OuterRadius;
        if (outer < 10)
        {
            return;
        }

        var inner = InnerRadius;
        var slices = Slices;
        if (slices is null || slices.Count == 0)
        {
            if (TrackBrush is { } track)
            {
                context.DrawGeometry(track, null, Segment(Center, inner, outer, 0, 360));
            }

            return;
        }

        var gap = GapBrush is { } g ? new Pen(g, 1.5) : null;
        foreach (var slice in slices)
        {
            var grow = ReferenceEquals(slice, HoveredSlice) ? HoverGrow : 0;
            var geometry = Segment(Center, inner, outer + grow, slice.Slice.StartAngle, slice.Slice.SweepAngle);
            context.DrawGeometry(ChartBrushes.Get(this, slice), gap, geometry);
        }
    }

    /// <summary>Returns the slice under <paramref name="point"/>, or null (also for the hole).</summary>
    public PieSliceViewModel? HitTestSlice(Point point, out bool isCenter)
    {
        var dx = point.X - Center.X;
        var dy = point.Y - Center.Y;
        var distance = Math.Sqrt((dx * dx) + (dy * dy));
        isCenter = distance < InnerRadius;
        if (isCenter || distance > OuterRadius + HoverGrow || Slices is not { Count: > 0 } slices)
        {
            return null;
        }

        var hit = PieLayout.HitTest(slices.Select(s => s.Slice).ToList(), PieLayout.AngleOf(dx, dy));
        return hit is null ? null : slices.FirstOrDefault(s => ReferenceEquals(s.Slice, hit));
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var slice = HitTestSlice(e.GetPosition(this), out var isCenter);
        HoveredSlice = slice;
        ToolTip.SetTip(this, slice?.ToolTip);
        var clickable = slice?.CanDrillDown == true || (isCenter && CenterCommand?.CanExecute(null) == true);
        Cursor = clickable ? new Cursor(StandardCursorType.Hand) : Cursor.Default;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        HoveredSlice = null;
        ToolTip.SetTip(this, null);
        Cursor = Cursor.Default;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton != MouseButton.Left)
        {
            return;
        }

        var slice = HitTestSlice(e.GetPosition(this), out var isCenter);
        if (slice is not null && OpenSliceCommand?.CanExecute(slice) == true)
        {
            OpenSliceCommand.Execute(slice);
            e.Handled = true;
        }
        else if (isCenter && CenterCommand?.CanExecute(null) == true)
        {
            CenterCommand.Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>Donut segment geometry; angles in degrees, 0 = 12 o'clock, clockwise.</summary>
    internal static Geometry Segment(Point center, double inner, double outer, double startAngle, double sweepAngle)
    {
        if (sweepAngle >= 359.999)
        {
            // An arc cannot describe a full circle; combine two halves.
            var group = new GeometryGroup { FillRule = FillRule.NonZero };
            group.Children.Add(Segment(center, inner, outer, startAngle, 180));
            group.Children.Add(Segment(center, inner, outer, startAngle + 180, 180));
            return group;
        }

        var end = startAngle + sweepAngle;
        var isLarge = sweepAngle > 180;
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(At(center, outer, startAngle), isFilled: true);
            ctx.ArcTo(At(center, outer, end), new Size(outer, outer), 0, isLarge, SweepDirection.Clockwise);
            ctx.LineTo(At(center, inner, end));
            if (inner > 0)
            {
                ctx.ArcTo(At(center, inner, startAngle), new Size(inner, inner), 0, isLarge, SweepDirection.CounterClockwise);
            }

            ctx.EndFigure(isClosed: true);
        }

        return geometry;
    }

    private static Point At(Point center, double radius, double angleDegrees)
    {
        var radians = angleDegrees * Math.PI / 180;
        return new Point(center.X + (radius * Math.Sin(radians)), center.Y - (radius * Math.Cos(radians)));
    }
}
