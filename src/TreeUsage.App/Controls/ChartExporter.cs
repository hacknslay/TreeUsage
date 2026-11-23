using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using TreeUsage.App.ViewModels;

namespace TreeUsage.App.Controls;

/// <summary>Renders a visual (the visible chart) to a PNG file.</summary>
public static class ChartExporter
{
    /// <summary>Renders <paramref name="visual"/> on <paramref name="background"/> and writes a PNG.</summary>
    /// <param name="scale">Pixel scale; 2 gives a sharp image on high resolution screens and in documents.</param>
    /// <returns>Pixel size of the written image.</returns>
    public static PixelSize ExportPng(Visual visual, IBrush? background, Stream output, double scale = 2)
    {
        var size = visual.Bounds.Size;
        if (size.Width < 1 || size.Height < 1)
        {
            throw new InvalidOperationException("The chart is not visible.");
        }

        var pixelSize = new PixelSize((int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale));
        var dpi = new Vector(96 * scale, 96 * scale);

        // Treemaps cache their tiles at screen resolution; render them at export resolution instead.
        var treemaps = visual.GetSelfAndVisualDescendants().OfType<TreemapChart>().ToList();
        foreach (var treemap in treemaps)
        {
            treemap.RenderScaleOverride = scale;
        }

        using var content = new RenderTargetBitmap(pixelSize, dpi);
        try
        {
            content.Render(visual);
        }
        finally
        {
            foreach (var treemap in treemaps)
            {
                treemap.RenderScaleOverride = null;
                treemap.InvalidateVisual();
            }
        }

        using var image = new RenderTargetBitmap(pixelSize, dpi);
        using (var ctx = image.CreateDrawingContext())
        {
            if (background is not null)
            {
                ctx.FillRectangle(background, new Rect(size));
            }

            TreemapChart.DrawBitmap(ctx, content, size);
        }

        image.Save(output);
        return pixelSize;
    }

    /// <summary>Suggested file name, e.g. "TreeUsage-Downloads-treemap-2026-11-23.png".</summary>
    public static string SuggestFileName(string? directoryName, ChartView view, DateTime now)
    {
        var name = string.IsNullOrWhiteSpace(directoryName) ? "chart" : directoryName;
        var invalid = Path.GetInvalidFileNameChars().Concat(['/', '\\', ':']).ToHashSet();
        var safe = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim('_', ' ', '.');
        if (safe.Length == 0)
        {
            safe = "root";
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"TreeUsage-{safe}-{view.ToString().ToLowerInvariant()}-{now:yyyy-MM-dd}.png");
    }
}
