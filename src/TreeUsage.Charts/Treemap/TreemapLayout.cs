namespace TreeUsage.Charts.Treemap;

/// <summary>Axis-aligned rectangle (UI independent).</summary>
public readonly record struct LayoutRect(double X, double Y, double Width, double Height)
{
    public double Area => Width * Height;

    public double Right => X + Width;

    public double Bottom => Y + Height;

    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>Longer side divided by shorter side (1 = square).</summary>
    public double AspectRatio => Math.Max(Width, Height) / Math.Min(Width, Height);

    public bool Contains(double x, double y) => x >= X && x < Right && y >= Y && y < Bottom;

    public LayoutRect Deflate(double left, double top, double right, double bottom) =>
        new(X + left, Y + top, Math.Max(0, Width - left - right), Math.Max(0, Height - top - bottom));
}

/// <summary>A positioned node of a nested treemap.</summary>
/// <param name="Depth">0 for the children of the root, 1 for grandchildren, ...</param>
/// <param name="TopLevelIndex">Index (by size) of the depth-0 ancestor among the root's children.</param>
/// <param name="HasVisibleChildren">True if the node's children were laid out inside it (it is drawn as a frame).</param>
public sealed record TreemapCell<T>(T Item, LayoutRect Rect, int Depth, int TopLevelIndex, T TopLevel, bool HasVisibleChildren);

public sealed record TreemapOptions
{
    /// <summary>Maximum nesting depth (1 = only the root's children).</summary>
    public int MaxDepth { get; init; } = 32;

    /// <summary>Cells whose width or height is below this size are not drawn and not descended into.</summary>
    public double MinCellSize { get; init; } = 2;

    /// <summary>Inner padding of a container cell.</summary>
    public double Padding { get; init; } = 2;

    /// <summary>Height of the label strip of a container (only if the cell is large enough).</summary>
    public double HeaderHeight { get; init; } = 16;

    /// <summary>Minimum container size (width and height) that gets a label strip.</summary>
    public double MinHeaderCellSize { get; init; } = 48;

    /// <summary>Upper bound for the number of cells (protects against huge trees).</summary>
    public int MaxCells { get; init; } = 60_000;
}

/// <summary>Squarified treemap layout (Bruls, Huizing, van Wijk 2000).</summary>
public static class TreemapLayout
{
    /// <summary>
    /// Lays out items (one level) inside <paramref name="bounds"/>. Areas are proportional to the values;
    /// items with value &lt;= 0 are ignored. The result is ordered by value, largest first.
    /// </summary>
    public static IReadOnlyList<(T Item, LayoutRect Rect)> Squarify<T>(
        IEnumerable<T> items,
        Func<T, long> value,
        LayoutRect bounds)
    {
        var sorted = items
            .Select(i => (Item: i, Value: value(i)))
            .Where(i => i.Value > 0)
            .OrderByDescending(i => i.Value)
            .ToList();
        var result = new List<(T, LayoutRect)>(sorted.Count);
        if (sorted.Count == 0 || bounds.IsEmpty)
        {
            return result;
        }

        double total = sorted.Sum(i => i.Value);
        var scale = bounds.Area / total;
        var areas = sorted.Select(i => i.Value * scale).ToArray();

        var remaining = bounds;
        var start = 0;
        while (start < areas.Length)
        {
            var side = Math.Min(remaining.Width, remaining.Height);
            var end = start + 1;
            var rowSum = areas[start];
            var worst = Worst(areas, start, end, rowSum, side);
            while (end < areas.Length)
            {
                var nextSum = rowSum + areas[end];
                var nextWorst = Worst(areas, start, end + 1, nextSum, side);
                if (nextWorst > worst)
                {
                    break;
                }

                worst = nextWorst;
                rowSum = nextSum;
                end++;
            }

            var isLastRow = end == areas.Length;
            remaining = LayoutRow(sorted, areas, start, end, rowSum, remaining, isLastRow, result);
            start = end;
        }

        return result;
    }

    /// <summary>
    /// Nested layout of the descendants of <paramref name="root"/> inside <paramref name="bounds"/>.
    /// Parents come before their children in the result (draw order).
    /// </summary>
    public static IReadOnlyList<TreemapCell<T>> LayoutNested<T>(
        T root,
        Func<T, long> value,
        Func<T, IEnumerable<T>> children,
        LayoutRect bounds,
        TreemapOptions? options = null)
    {
        options ??= new TreemapOptions();
        var cells = new List<TreemapCell<T>>();
        var top = Squarify(children(root), value, bounds);
        var stack = new Stack<(T Item, LayoutRect Rect, int Depth, int TopIndex, T TopLevel)>();
        for (var i = top.Count - 1; i >= 0; i--)
        {
            stack.Push((top[i].Item, top[i].Rect, 0, i, top[i].Item));
        }

        while (stack.Count > 0 && cells.Count < options.MaxCells)
        {
            var (item, rect, depth, topIndex, topLevel) = stack.Pop();
            if (rect.Width < options.MinCellSize || rect.Height < options.MinCellSize)
            {
                continue;
            }

            IReadOnlyList<(T Item, LayoutRect Rect)> inner = [];
            if (depth + 1 < options.MaxDepth)
            {
                var hasHeader = rect.Width >= options.MinHeaderCellSize && rect.Height >= options.MinHeaderCellSize;
                var content = rect.Deflate(
                    options.Padding,
                    options.Padding + (hasHeader ? options.HeaderHeight : 0),
                    options.Padding,
                    options.Padding);
                if (content.Width >= options.MinCellSize && content.Height >= options.MinCellSize)
                {
                    inner = Squarify(children(item), value, content);
                }
            }

            cells.Add(new TreemapCell<T>(item, rect, depth, topIndex, topLevel, inner.Count > 0));
            for (var i = inner.Count - 1; i >= 0; i--)
            {
                stack.Push((inner[i].Item, inner[i].Rect, depth + 1, topIndex, topLevel));
            }
        }

        return cells;
    }

    /// <summary>Returns the deepest cell containing the point, or null.</summary>
    public static TreemapCell<T>? HitTest<T>(IReadOnlyList<TreemapCell<T>> cells, double x, double y)
    {
        // Children follow their parents, so the last match is the deepest one.
        for (var i = cells.Count - 1; i >= 0; i--)
        {
            if (cells[i].Rect.Contains(x, y))
            {
                return cells[i];
            }
        }

        return null;
    }

    private static double Worst(double[] areas, int start, int end, double sum, double side)
    {
        // Largest aspect ratio of the row items when the row is laid along a side of length 'side'.
        double max = 0, min = double.MaxValue;
        for (var i = start; i < end; i++)
        {
            max = Math.Max(max, areas[i]);
            min = Math.Min(min, areas[i]);
        }

        var side2 = side * side;
        var sum2 = sum * sum;
        return Math.Max(side2 * max / sum2, sum2 / (side2 * min));
    }

    private static LayoutRect LayoutRow<T>(
        List<(T Item, long Value)> sorted,
        double[] areas,
        int start,
        int end,
        double rowSum,
        LayoutRect r,
        bool isLastRow,
        List<(T, LayoutRect)> result)
    {
        if (r.Width >= r.Height)
        {
            // Column on the left, items stacked top to bottom.
            var columnWidth = isLastRow ? r.Width : rowSum / r.Height;
            var y = r.Y;
            for (var i = start; i < end; i++)
            {
                var height = i == end - 1 ? r.Bottom - y : areas[i] / columnWidth;
                result.Add((sorted[i].Item, new LayoutRect(r.X, y, columnWidth, height)));
                y += height;
            }

            return new LayoutRect(r.X + columnWidth, r.Y, Math.Max(0, r.Width - columnWidth), r.Height);
        }
        else
        {
            // Row on top, items left to right.
            var rowHeight = isLastRow ? r.Height : rowSum / r.Width;
            var x = r.X;
            for (var i = start; i < end; i++)
            {
                var width = i == end - 1 ? r.Right - x : areas[i] / rowHeight;
                result.Add((sorted[i].Item, new LayoutRect(x, r.Y, width, rowHeight)));
                x += width;
            }

            return new LayoutRect(r.X, r.Y + rowHeight, r.Width, Math.Max(0, r.Height - rowHeight));
        }
    }
}
