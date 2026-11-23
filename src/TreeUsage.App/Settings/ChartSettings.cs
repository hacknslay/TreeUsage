using CommunityToolkit.Mvvm.ComponentModel;

namespace TreeUsage.App.Settings;

/// <summary>Live chart preferences shared by the options dialog and the charts.</summary>
public sealed partial class ChartSettings : ObservableObject
{
    public const decimal DefaultOthersThresholdPercent = 2m;
    public const decimal MinOthersThresholdPercent = 0m;
    public const decimal MaxOthersThresholdPercent = 20m;

    [ObservableProperty]
    private decimal _othersThresholdPercent = DefaultOthersThresholdPercent;

    public static ChartSettings FromAppSettings(AppSettings settings) => new()
    {
        OthersThresholdPercent = Clamp(settings.PieOthersThresholdPercent),
    };

    public static decimal Clamp(decimal percent) =>
        Math.Clamp(percent, MinOthersThresholdPercent, MaxOthersThresholdPercent);
}
