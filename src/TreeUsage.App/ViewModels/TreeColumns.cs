using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TreeUsage.App.ViewModels;

/// <summary>
/// Widths of the tree's fixed columns (Size, bar, % parent, Files). The Name column takes the rest.
/// Shared by the header and all rows so resizing the header resizes every row.
/// </summary>
public sealed partial class TreeColumns : ObservableObject
{
    public static readonly IReadOnlyList<double> Defaults = [90, 110, 80, 90];

    private static readonly (double Min, double Max)[] Limits = [(60, 220), (30, 400), (60, 160), (50, 180)];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeColumn))]
    private double _sizeWidth = Defaults[0];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BarColumn))]
    private double _barWidth = Defaults[1];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PercentColumn))]
    private double _percentWidth = Defaults[2];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilesColumn))]
    private double _filesWidth = Defaults[3];

    /// <summary>Factor of the user's text size relative to the default; stored widths are at the default size.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeColumn), nameof(BarColumn), nameof(PercentColumn), nameof(FilesColumn))]
    private double _scale = 1;

    public GridLength SizeColumn => new(Math.Round(SizeWidth * Scale));

    public GridLength BarColumn => new(Math.Round(BarWidth * Scale));

    public GridLength PercentColumn => new(Math.Round(PercentWidth * Scale));

    public GridLength FilesColumn => new(Math.Round(FilesWidth * Scale));

    /// <summary>Current widths in column order (Size, bar, % parent, Files).</summary>
    public IReadOnlyList<double> Widths => [SizeWidth, BarWidth, PercentWidth, FilesWidth];

    /// <summary>Applies stored widths; invalid or missing values fall back to the defaults.</summary>
    public void Apply(IReadOnlyList<double>? widths)
    {
        double Get(int i) => widths is { Count: 4 } && double.IsFinite(widths[i]) ? Clamp(i, widths[i]) : Defaults[i];
        SizeWidth = Get(0);
        BarWidth = Get(1);
        PercentWidth = Get(2);
        FilesWidth = Get(3);
    }

    /// <summary>Changes the width of column <paramref name="index"/> (0 = Size ... 3 = Files) by <paramref name="delta"/> screen pixels.</summary>
    public void Resize(int index, double delta)
    {
        delta /= Scale > 0 ? Scale : 1;
        switch (index)
        {
            case 0: SizeWidth = Clamp(0, SizeWidth + delta); break;
            case 1: BarWidth = Clamp(1, BarWidth + delta); break;
            case 2: PercentWidth = Clamp(2, PercentWidth + delta); break;
            case 3: FilesWidth = Clamp(3, FilesWidth + delta); break;
            default: throw new ArgumentOutOfRangeException(nameof(index));
        }
    }

    public void Reset() => Apply(null);

    private static double Clamp(int index, double value) => Math.Round(Math.Clamp(value, Limits[index].Min, Limits[index].Max));
}
