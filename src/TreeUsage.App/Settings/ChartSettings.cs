using CommunityToolkit.Mvvm.ComponentModel;

namespace TreeUsage.App.Settings;

/// <summary>Live chart preferences shared by the options dialog and the charts.</summary>
public sealed partial class ChartSettings : ObservableObject
{
    public const decimal DefaultOthersThresholdPercent = 2m;
    public const decimal MinOthersThresholdPercent = 0m;
    public const decimal MaxOthersThresholdPercent = 20m;

    public const int DefaultBarTopCount = 15;
    public const int MinBarTopCount = 5; // also used in OptionsWindow.axaml
    public const int MaxBarTopCount = 50; // also used in OptionsWindow.axaml

    [ObservableProperty]
    private decimal _othersThresholdPercent = DefaultOthersThresholdPercent;

    /// <summary>Number of individual bars in the bar chart; the rest is grouped into "Others".</summary>
    [ObservableProperty]
    private int _barTopCount = DefaultBarTopCount;

    public static ChartSettings FromAppSettings(AppSettings settings) => new()
    {
        OthersThresholdPercent = Clamp(settings.PieOthersThresholdPercent),
        BarTopCount = ClampBarTopCount(settings.BarTopCount),
    };

    public static int ClampBarTopCount(int count) => Math.Clamp(count, MinBarTopCount, MaxBarTopCount);

    public static decimal Clamp(decimal percent) =>
        Math.Clamp(percent, MinOthersThresholdPercent, MaxOthersThresholdPercent);
}
