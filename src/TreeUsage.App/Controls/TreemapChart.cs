using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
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

    public static readonly StyledProperty<IBrush?> TipBackgroundProperty =
        AvaloniaProperty.Register<TreemapChart, IBrush?>(nameof(TipBackground));

    public static readonly StyledProperty<IBrush?> TipBorderBrushProperty =
        AvaloniaProperty.Register<TreemapChart, IBrush?>(nameof(TipBorderBrush));

    public static readonly StyledProperty<IBrush?> TipForegroundProperty =
        AvaloniaProperty.Register<TreemapChart, IBrush?>(nameof(TipForeground));

    public static readonly StyledProperty<double> LabelFontSizeProperty =
        AvaloniaProperty.Register<TreemapChart, double>(nameof(LabelFontSize), 10.5);

    public static readonly StyledProperty<double> TipFontSizeProperty =
        AvaloniaProperty.Register<TreemapChart, double>(nameof(TipFontSize), 12);
    private const double TipMaxWidth = 300;
    private const double TipPadding = 8;
    private const double TipOffset = 16;

    private static readonly Cursor HandCursor = new(StandardCursorType.Hand);

    /// <summary>Opacity of the tile color used to tint folder areas (so skipped tiny files are not blank).</summary>
    private const double FolderTintOpacity = 0.28;

    private TreemapOptions _layoutOptions = new()
    {
        MinCellSize = 3,
        Padding = 2,
        HeaderHeight = 15,
        MinHeaderCellSize = 60,
        MaxCells = 40_000,
    };

    private IReadOnlyList<TreemapCell<FileSystemNode>> _cells = [];
    private RenderTargetBitmap? _bitmap;
    private Size _renderedSize;
    private double _renderedScale;
    private bool _dirty = true;
    private TreemapCell<FileSystemNode>? _hovered;
    private Point _pointer;

    static TreemapChart()
    {
        AffectsRender<TreemapChart>(ChartProperty, VersionProperty, FrameBrushProperty, GapBrushProperty, LabelBrushProperty, HoverBrushProperty,
            TipBackgroundProperty, TipBorderBrushProperty, TipForegroundProperty, LabelFontSizeProperty, TipFontSizeProperty);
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

    /// <summary>Size of the folder labels (follows the user's text size).</summary>
    public double LabelFontSize
    {
        get => GetValue(LabelFontSizeProperty);
        set => SetValue(LabelFontSizeProperty, value);
    }

    /// <summary>Size of the in-chart tooltip text.</summary>
    public double TipFontSize
    {
        get => GetValue(TipFontSizeProperty);
        set => SetValue(TipFontSizeProperty, value);
    }

    /// <summary>Background of the in-chart tooltip.</summary>
    public IBrush? TipBackground
    {
        get => GetValue(TipBackgroundProperty);
        set => SetValue(TipBackgroundProperty, value);
    }

    public IBrush? TipBorderBrush
    {
        get => GetValue(TipBorderBrushProperty);
        set => SetValue(TipBorderBrushProperty, value);
    }

    public IBrush? TipForeground
    {
        get => GetValue(TipForegroundProperty);
        set => SetValue(TipForegroundProperty, value);
    }

    /// <summary>Pixel scale for the cached tiles; set by the PNG export to render at export resolution.</summary>
    internal double? RenderScaleOverride { get; set; }

    /// <summary>Bounds of the in-chart tooltip in the last render, or null if none was shown.</summary>
    internal Rect? LastTipBounds { get; private set; }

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
            || change.Property == GapBrushProperty || change.Property == LabelBrushProperty
            || change.Property == LabelFontSizeProperty)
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

        var scale = RenderScaleOverride ?? TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        if (_dirty || _bitmap is null || _renderedSize != size || Math.Abs(_renderedScale - scale) > 0.001)
        {
            RenderBitmap(size, scale);
        }

        if (_bitmap is not null)
        {
            DrawBitmap(context, _bitmap, size);
        }

        // Labels are drawn directly, not into the cached bitmap: on scaled desktops text rendered into
        // a RenderTargetBitmap ended up enlarged and shifted.
        DrawLabels(context);

        if (_hovered is { } hovered && HoverBrush is { } hover)
        {
            context.DrawRectangle(null, new Pen(hover, 2), ToRect(hovered.Rect).Deflate(1));
        }

        DrawTip(context, size);
    }

    /// <summary>
    /// Tooltip drawn inside the chart instead of a popup window: a popup whose size changes with every tile
    /// flickered and was cut off at the screen edge.
    /// </summary>
    private void DrawTip(DrawingContext context, Size size)
    {
        LastTipBounds = null;
        if (_hovered is null || Chart is not { } chart || TipForeground is not { } foreground)
        {
            return;
        }

        var title = CreateTipText(chart.HoverTitle, foreground, FontWeight.SemiBold);
        var detail = CreateTipText(chart.HoverDetail, foreground, FontWeight.Normal);
        var width = Math.Min(TipMaxWidth, Math.Max(title.WidthIncludingTrailingWhitespace, detail.WidthIncludingTrailingWhitespace)) + (2 * TipPadding);
        var height = title.Height + detail.Height + 2 + (2 * TipPadding);
        var tip = PlaceTip(_pointer, new Size(width, height), size);
        LastTipBounds = tip;

        context.DrawRectangle(TipBackground, TipBorderBrush is { } border ? new Pen(border, 1) : null, tip, 6, 6);
        context.DrawText(title, new Point(tip.X + TipPadding, tip.Y + TipPadding));
        context.DrawText(detail, new Point(tip.X + TipPadding, tip.Y + TipPadding + title.Height + 2));
    }

    private FormattedText CreateTipText(string text, IBrush brush, FontWeight weight) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(TextElement.GetFontFamily(this), FontStyle.Normal, weight), TipFontSize, brush)
        {
            MaxTextWidth = TipMaxWidth,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };

    /// <summary>Places the tooltip below right of the pointer, flipped and clamped to stay inside the chart.</summary>
    internal static Rect PlaceTip(Point pointer, Size tip, Size bounds)
    {
        var x = pointer.X + TipOffset;
        if (x + tip.Width > bounds.Width)
        {
            x = pointer.X - TipOffset - tip.Width;
        }

        var y = pointer.Y + TipOffset;
        if (y + tip.Height > bounds.Height)
        {
            y = pointer.Y - TipOffset - tip.Height;
        }

        x = Math.Clamp(x, 0, Math.Max(0, bounds.Width - tip.Width));
        y = Math.Clamp(y, 0, Math.Max(0, bounds.Height - tip.Height));
        return new Rect(x, y, tip.Width, tip.Height);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        _pointer = e.GetPosition(this);
        var cell = HitTestCell(_pointer);
        if (!ReferenceEquals(cell, _hovered))
        {
            _hovered = cell;
            if (Chart is { } chart)
            {
                chart.HoveredNode = cell?.Item;
            }

            var cursor = cell?.TopLevel is DirectoryNode ? HandCursor : Cursor.Default;
            if (!ReferenceEquals(Cursor, cursor))
            {
                Cursor = cursor;
            }
        }

        // Cheap: tiles come from the cached bitmap, only outline and tooltip are drawn.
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

    /// <summary>
    /// Draws a (possibly high-DPI) bitmap so that it fills <paramref name="size"/>.
    /// Avalonia interprets the source rectangle of DrawImage in pixels, so it must be the pixel size,
    /// not <see cref="Bitmap.Size"/> (which is in device independent units).
    /// </summary>
    internal static void DrawBitmap(DrawingContext context, Bitmap bitmap, Size size) =>
        context.DrawImage(bitmap, new Rect(0, 0, bitmap.PixelSize.Width, bitmap.PixelSize.Height), new Rect(size));

    private Typeface LabelTypeface => new(TextElement.GetFontFamily(this), FontStyle.Normal, FontWeight.SemiBold);

    private FormattedText CreateLabel(string text, IBrush brush) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, LabelTypeface, LabelFontSize, brush);

    private void UpdateLayoutOptions()
    {
        // Size the label strip from the real font metrics (fallback fonts can be taller).
        var lineHeight = CreateLabel("Ag", Brushes.Black).Height;
        var headerHeight = Math.Ceiling(lineHeight) + 2;
        if (Math.Abs(headerHeight - _layoutOptions.HeaderHeight) > 0.1)
        {
            _layoutOptions = _layoutOptions with { HeaderHeight = headerHeight };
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
        UpdateLayoutOptions();
        _cells = chart?.Directory is { } root && size.Width >= 1 && size.Height >= 1
            ? TreemapLayout.LayoutNested<FileSystemNode>(
                root,
                chart.ValueOf,
                n => n is DirectoryNode d ? d.Children : [],
                new LayoutRect(0, 0, size.Width, size.Height),
                _layoutOptions)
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
        var tints = new Dictionary<(ChartColorKind, int), IBrush>();
        foreach (var cell in _cells)
        {
            var rect = ToRect(cell.Rect);
            var color = chart.ColorOf(cell.Item, cell.TopLevelIndex);
            var key = (color.ColorKind, color.ColorIndex);
            if (!brushes.TryGetValue(key, out var brush))
            {
                brush = ChartBrushes.Get(this, color);
                brushes[key] = brush;
                tints[key] = brush is ISolidColorBrush solid ? new SolidColorBrush(solid.Color, FolderTintOpacity) : brush;
            }

            if (cell.HasVisibleChildren)
            {
                // Folder: neutral frame with label strip, content area tinted in the folder's color.
                ctx.DrawRectangle(FrameBrush, gap, rect);
                var content = ToRect(ContentArea(cell.Rect));
                ctx.FillRectangle(tints[key], content);
                continue;
            }

            ctx.DrawRectangle(brush, gap, rect);
        }
    }

    private LayoutRect ContentArea(LayoutRect rect)
    {
        var o = _layoutOptions;
        var hasHeader = rect.Width >= o.MinHeaderCellSize && rect.Height >= o.MinHeaderCellSize;
        return rect.Deflate(o.Padding, o.Padding + (hasHeader ? o.HeaderHeight : 0), o.Padding, o.Padding);
    }

    /// <summary>Folder cells that get a name label (large enough for a label strip).</summary>
    internal IEnumerable<TreemapCell<FileSystemNode>> LabelCells => Cells.Where(c =>
        c.HasVisibleChildren && c.Rect.Width >= _layoutOptions.MinHeaderCellSize && c.Rect.Height >= _layoutOptions.MinHeaderCellSize);

    private void DrawLabels(DrawingContext ctx)
    {
        if (LabelBrush is null)
        {
            return;
        }

        foreach (var cell in LabelCells)
        {
            DrawLabel(ctx, cell, ToRect(cell.Rect));
        }
    }

    private void DrawLabel(DrawingContext ctx, TreemapCell<FileSystemNode> cell, Rect rect)
    {
        var o = _layoutOptions;
        if (LabelBrush is not { } brush)
        {
            return;
        }

        var text = CreateLabel(cell.Item.Name, brush);
        text.MaxTextWidth = Math.Max(1, rect.Width - 8);
        text.MaxTextHeight = o.HeaderHeight;
        text.Trimming = TextTrimming.CharacterEllipsis;

        // No PushClip: inside a scaled RenderTargetBitmap (export) the clip was applied in pixels and hid
        // labels away from the origin. MaxTextWidth/MaxTextHeight with trimming keep the text in its strip.
        ctx.DrawText(text, new Point(rect.X + 4, rect.Y + o.Padding));
    }

    private static Rect ToRect(LayoutRect r) => new(r.X, r.Y, r.Width, r.Height);
}
