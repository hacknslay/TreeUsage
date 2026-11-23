using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using TreeUsage.App.ViewModels;
using TreeUsage.Charts.Treemap;
using TreeUsage.Core.Model;

namespace TreeUsage.App.Controls;

/// <summary>
/// Renders a <see cref="TreemapViewModel"/>. Tiles are drawn once into a bitmap (re-rendered when data,
/// size or theme change); hovering only draws an outline on top, so pointer moves stay cheap.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Reliability",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "Controls are not disposed by Avalonia; the bitmap is released when the control leaves the visual tree.")]
public sealed class TreemapChart : Control
{
    public static readonly StyledProperty<TreemapViewModel?> ChartProperty =
        AvaloniaProperty.Register<TreemapChart, TreemapViewModel?>(nameof(Chart));

    /// <summary>Bound to <see cref="TreemapViewModel.Version"/> to trigger re-rendering.</summary>
    public static readonly StyledProperty<int> VersionProperty =
        AvaloniaProperty.Register<TreemapChart, int>(nameof(Version));

    public static readonly StyledProperty<IBrush?> FrameBrushProperty =
        AvaloniaProperty.Register<TreemapChart, IBrush?>(nameof(FrameBrush));

    public static readonly StyledProperty<IBrush?> GapBrushProperty =
        AvaloniaProperty.Register<TreemapChart, IBrush?>(nameof(GapBrush));

    public static readonly StyledProperty<IBrush?> LabelBrushProperty =
        AvaloniaProperty.Register<TreemapChart, IBrush?>(nameof(LabelBrush));

    public static readonly StyledProperty<IBrush?> HoverBrushProperty =
        AvaloniaProperty.Register<TreemapChart, IBrush?>(nameof(HoverBrush));

    private static readonly TreemapOptions LayoutOptions = new()
    {
        MinCellSize = 3,
        Padding = 2,
        HeaderHeight = 15,
        MinHeaderCellSize = 60,
        MaxCells = 40_000,
    };

    private static readonly Typeface LabelTypeface = new("Inter", FontStyle.Normal, FontWeight.SemiBold);

    private IReadOnlyList<TreemapCell<FileSystemNode>> _cells = [];
    private RenderTargetBitmap? _bitmap;
    private Size _renderedSize;
    private double _renderedScale;
    private bool _dirty = true;
    private TreemapCell<FileSystemNode>? _hovered;

    static TreemapChart()
    {
        AffectsRender<TreemapChart>(ChartProperty, VersionProperty, FrameBrushProperty, GapBrushProperty, LabelBrushProperty, HoverBrushProperty);
    }

    public TreemapChart()
    {
        ResourcesChanged += (_, _) => Invalidate();
        ActualThemeVariantChanged += (_, _) => Invalidate();
    }

    public TreemapViewModel? Chart
    {
        get => GetValue(ChartProperty);
        set => SetValue(ChartProperty, value);
    }

    public int Version
    {
        get => GetValue(VersionProperty);
        set => SetValue(VersionProperty, value);
    }

    /// <summary>Background of folders that contain visible tiles.</summary>
    public IBrush? FrameBrush
    {
        get => GetValue(FrameBrushProperty);
        set => SetValue(FrameBrushProperty, value);
    }

    /// <summary>Lines between tiles.</summary>
    public IBrush? GapBrush
    {
        get => GetValue(GapBrushProperty);
        set => SetValue(GapBrushProperty, value);
    }

    /// <summary>Folder name labels.</summary>
    public IBrush? LabelBrush
    {
        get => GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    /// <summary>Outline of the tile under the pointer.</summary>
    public IBrush? HoverBrush
    {
        get => GetValue(HoverBrushProperty);
        set => SetValue(HoverBrushProperty, value);
    }

    /// <summary>The laid out tiles (for tests and hit testing).</summary>
    public IReadOnlyList<TreemapCell<FileSystemNode>> Cells
    {
        get
        {
            EnsureLayout();
            return _cells;
        }
    }

    /// <summary>The deepest tile at <paramref name="point"/>, or null.</summary>
    public TreemapCell<FileSystemNode>? HitTestCell(Point point) => TreemapLayout.HitTest(Cells, point.X, point.Y);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ChartProperty || change.Property == VersionProperty || change.Property == FrameBrushProperty
            || change.Property == GapBrushProperty || change.Property == LabelBrushProperty)
        {
            Invalidate();
        }
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        Invalidate();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _bitmap?.Dispose();
        _bitmap = null;
        _dirty = true;
    }

    public override void Render(DrawingContext context)
    {
        var size = Bounds.Size;
        context.FillRectangle(Brushes.Transparent, new Rect(size));
        if (size.Width < 1 || size.Height < 1)
        {
            return;
        }

        var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        if (_dirty || _bitmap is null || _renderedSize != size || Math.Abs(_renderedScale - scale) > 0.001)
        {
            RenderBitmap(size, scale);
        }

        if (_bitmap is not null)
        {
            context.DrawImage(_bitmap, new Rect(size));
        }

        if (_hovered is { } hovered && HoverBrush is { } hover)
        {
            context.DrawRectangle(null, new Pen(hover, 2), ToRect(hovered.Rect).Deflate(1));
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var cell = HitTestCell(e.GetPosition(this));
        if (ReferenceEquals(cell, _hovered))
        {
            return;
        }

        _hovered = cell;
        if (Chart is { } chart)
        {
            chart.HoveredNode = cell?.Item;
            ToolTip.SetTip(this, cell is null ? null : chart.HoverText);
        }

        Cursor = cell?.TopLevel is DirectoryNode ? new Cursor(StandardCursorType.Hand) : Cursor.Default;
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _hovered = null;
        if (Chart is { } chart)
        {
            chart.HoveredNode = null;
        }

        ToolTip.SetTip(this, null);
        Cursor = Cursor.Default;
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton != MouseButton.Left || Chart is not { } chart)
        {
            return;
        }

        // One level down, like the other charts: open the top-level folder under the pointer.
        if (HitTestCell(e.GetPosition(this))?.TopLevel is DirectoryNode folder && chart.OpenNodeCommand.CanExecute(folder))
        {
            chart.OpenNodeCommand.Execute(folder);
            e.Handled = true;
        }
    }

    private void Invalidate()
    {
        _dirty = true;
        _hovered = null;
        InvalidateVisual();
    }

    private void EnsureLayout()
    {
        if (!_dirty && _renderedSize == Bounds.Size)
        {
            return;
        }

        var chart = Chart;
        var size = Bounds.Size;
        _cells = chart?.Directory is { } root && size.Width >= 1 && size.Height >= 1
            ? TreemapLayout.LayoutNested<FileSystemNode>(
                root,
                chart.ValueOf,
                n => n is DirectoryNode d ? d.Children : [],
                new LayoutRect(0, 0, size.Width, size.Height),
                LayoutOptions)
            : [];
        _renderedSize = size;
    }

    private void RenderBitmap(Size size, double scale)
    {
        _dirty = true;
        EnsureLayout();
        _dirty = false;
        _renderedScale = scale;

        var pixelSize = new PixelSize(Math.Max(1, (int)Math.Ceiling(size.Width * scale)), Math.Max(1, (int)Math.Ceiling(size.Height * scale)));
        if (_bitmap is null || _bitmap.PixelSize != pixelSize)
        {
            _bitmap?.Dispose();
            _bitmap = new RenderTargetBitmap(pixelSize, new Vector(96 * scale, 96 * scale));
        }

        using var ctx = _bitmap.CreateDrawingContext();
        ctx.FillRectangle(Brushes.Transparent, new Rect(size));
        DrawCells(ctx);
    }

    private void DrawCells(DrawingContext ctx)
    {
        if (Chart is not { } chart)
        {
            return;
        }

        var gap = GapBrush is { } g ? new Pen(g, 1) : null;
        var brushes = new Dictionary<(ChartColorKind, int), IBrush>();
        foreach (var cell in _cells)
        {
            var rect = ToRect(cell.Rect);
            if (cell.HasVisibleChildren)
            {
                ctx.DrawRectangle(FrameBrush, gap, rect);
                DrawLabel(ctx, cell, rect);
                continue;
            }

            var color = chart.ColorOf(cell.Item, cell.TopLevelIndex);
            if (!brushes.TryGetValue((color.ColorKind, color.ColorIndex), out var brush))
            {
                brush = ChartBrushes.Get(this, color);
                brushes[(color.ColorKind, color.ColorIndex)] = brush;
            }

            ctx.DrawRectangle(brush, gap, rect);
        }
    }

    private void DrawLabel(DrawingContext ctx, TreemapCell<FileSystemNode> cell, Rect rect)
    {
        if (LabelBrush is null || rect.Width < LayoutOptions.MinHeaderCellSize || rect.Height < LayoutOptions.MinHeaderCellSize)
        {
            return;
        }

        var text = new FormattedText(
            cell.Item.Name,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            LabelTypeface,
            10.5,
            LabelBrush)
        {
            MaxTextWidth = Math.Max(1, rect.Width - 8),
            MaxTextHeight = LayoutOptions.HeaderHeight,
            Trimming = TextTrimming.CharacterEllipsis,
        };

        using (ctx.PushClip(new Rect(rect.X, rect.Y, rect.Width, LayoutOptions.HeaderHeight + LayoutOptions.Padding)))
        {
            ctx.DrawText(text, new Point(rect.X + 4, rect.Y + 2));
        }
    }

    private static Rect ToRect(LayoutRect r) => new(r.X, r.Y, r.Width, r.Height);
}
