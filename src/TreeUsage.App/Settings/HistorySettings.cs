using CommunityToolkit.Mvvm.ComponentModel;
using TreeUsage.Data.History;

namespace TreeUsage.App.Settings;

/// <summary>Live history preferences shared by the options dialog and the main window.</summary>
public sealed partial class HistorySettings : ObservableObject
{
    public const int MinKeep = 1;
    public const int MaxKeep = 500; // also used in OptionsWindow.axaml

    /// <summary>Save every completed scan to the history database.</summary>
    [ObservableProperty]
    private bool _saveEveryScan = true;

    /// <summary>Number of scans kept per scanned path; older ones are deleted.</summary>
    [ObservableProperty]
    private int _keepPerRoot = HistoryDefaults.KeepPerRoot;

    public static HistorySettings FromAppSettings(AppSettings settings) => new()
    {
        SaveEveryScan = settings.HistoryEnabled,
        KeepPerRoot = ClampKeep(settings.HistoryKeepPerRoot),
    };

    public static int ClampKeep(int value) => Math.Clamp(value, MinKeep, MaxKeep);
}
