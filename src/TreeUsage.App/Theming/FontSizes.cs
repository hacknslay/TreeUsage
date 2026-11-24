using Avalonia.Controls;

namespace TreeUsage.App.Theming;

/// <summary>
/// All text sizes of the app, derived from one user-selected base size. At the default base size (13 px)
/// the app looks as designed; every other size keeps the same proportions.
/// </summary>
public sealed record FontSizes(double Base)
{
    public const double DefaultBase = 13;
    public const double MinBase = 11;
    public const double MaxBase = 18;

    /// <summary>Resource keys referenced with DynamicResource in the views.</summary>
    public static readonly IReadOnlyList<string> Keys =
    [
        "ListFontSize", "ControlFontSize", "HeaderFontSize", "SmallFontSize", "TitleFontSize", "LargeFontSize",
        "ChartLabelFontSize", "ListRowHeight", "ControlContentThemeFontSize",
    ];

    /// <summary>Lists and tables (B2, C, D3b-D6) and titles.</summary>
    public double List => Base;

    /// <summary>Buttons, text boxes and other controls (A, dialogs); default text of windows.</summary>
    public double Control => Base + 1;

    /// <summary>Column headers and section labels (B1, table headers).</summary>
    public double Header => Base - 2;

    /// <summary>Secondary text: status bar, hints, legends.</summary>
    public double Small => Base - 1;

    /// <summary>Dialog titles.</summary>
    public double Title => Base + 3;

    /// <summary>The big number in the middle of the pie chart.</summary>
    public double Large => Math.Round(Base * 22 / 13);

    /// <summary>Folder labels drawn inside the treemap.</summary>
    public double ChartLabel => Base - 2.5;

    /// <summary>Row height of the tree and the tables.</summary>
    public double ListRowHeight => Math.Round(Base * 2);

    /// <summary>Factor relative to the default size, used for pixel widths of columns.</summary>
    public double Scale => Base / DefaultBase;

    public static double Clamp(double value) =>
        double.IsFinite(value) ? Math.Round(Math.Clamp(value, MinBase, MaxBase)) : DefaultBase;

    public static FontSizes Default { get; } = new(DefaultBase);

    public ResourceDictionary ToResources()
    {
        var d = new ResourceDictionary
        {
            ["ListFontSize"] = List,
            ["ControlFontSize"] = Control,
            ["HeaderFontSize"] = Header,
            ["SmallFontSize"] = Small,
            ["TitleFontSize"] = Title,
            ["LargeFontSize"] = Large,
            ["ChartLabelFontSize"] = ChartLabel,
            ["ListRowHeight"] = ListRowHeight,

            // Fluent default for buttons, text boxes, combo boxes, toggle switches, ...
            ["ControlContentThemeFontSize"] = Control,
        };
        return d;
    }
}
