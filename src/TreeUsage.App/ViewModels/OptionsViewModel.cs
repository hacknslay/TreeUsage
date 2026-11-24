using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TreeUsage.App.Settings;
using TreeUsage.App.Theming;

namespace TreeUsage.App.ViewModels;

/// <summary>One entry of the theme selector.</summary>
public sealed record ThemeOption(AppTheme Theme, string DisplayName, string Description);

/// <summary>Backs the options dialog. Changes are applied and saved immediately.</summary>
public sealed partial class OptionsViewModel : ViewModelBase
{
    private readonly ThemeService _themeService;
    private readonly ISettingsStore? _store;
    private readonly FontService? _fontService;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BaseFontSizeText))]
    [NotifyCanExecuteChangedFor(nameof(ResetFontSizeCommand))]
    private double _baseFontSize;

    [ObservableProperty]
    private ThemeOption _selectedTheme;

    [ObservableProperty]
    private decimal? _pieOthersThresholdPercent;

    [ObservableProperty]
    private decimal? _barTopCount;

    [ObservableProperty]
    private decimal? _scanParallelism;

    [ObservableProperty]
    private bool _saveEveryScan;

    [ObservableProperty]
    private decimal? _historyKeepPerRoot;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddExcludedPathCommand))]
    private string _newExcludedPath = string.Empty;

    [ObservableProperty]
    private string? _excludedPathError;

    public OptionsViewModel(
        ThemeService themeService,
        ChartSettings? chartSettings = null,
        ISettingsStore? store = null,
        ScanSettings? scanSettings = null,
        IReadOnlyList<string>? defaultExcludedPaths = null,
        FontService? fontService = null,
        HistorySettings? historySettings = null,
        string? historyDatabasePath = null)
    {
        HistorySettings = historySettings ?? new HistorySettings();
        HistoryDatabasePath = historyDatabasePath ?? string.Empty;
        _saveEveryScan = HistorySettings.SaveEveryScan;
        _historyKeepPerRoot = HistorySettings.KeepPerRoot;
        _fontService = fontService;
        _baseFontSize = fontService?.Sizes.Base ?? FontSizes.DefaultBase;
        _themeService = themeService;
        _store = store;
        ChartSettings = chartSettings ?? new ChartSettings();
        ScanSettings = scanSettings ?? new ScanSettings();
        _scanParallelism = ScanSettings.Parallelism;
        DefaultExcludedPathsText = defaultExcludedPaths is { Count: > 0 }
            ? "Always excluded: " + string.Join(", ", defaultExcludedPaths)
            : string.Empty;
        _pieOthersThresholdPercent = ChartSettings.OthersThresholdPercent;
        _barTopCount = ChartSettings.BarTopCount;
        Themes =
        [
            new ThemeOption(
                AppTheme.System,
                "Automatic (system)",
                $"Follows the system: {ThemePalettes.Get(ThemeResolver.DefaultDark).DisplayName} in dark mode, {ThemePalettes.Get(ThemeResolver.DefaultLight).DisplayName} in light mode."),
            .. ThemePalettes.All.Select(p => new ThemeOption(p.Id, p.DisplayName, p.IsDark ? "Dark theme" : "Light theme")),
        ];
        _selectedTheme = Themes.First(t => t.Theme == themeService.SelectedTheme);
    }

    public IReadOnlyList<ThemeOption> Themes { get; }

    public ChartSettings ChartSettings { get; }

    public HistorySettings HistorySettings { get; }

    /// <summary>Location of the history database (shown in the dialog).</summary>
    public string HistoryDatabasePath { get; }

    partial void OnSaveEveryScanChanged(bool value)
    {
        if (HistorySettings.SaveEveryScan == value)
        {
            return;
        }

        HistorySettings.SaveEveryScan = value;
        _store?.Save(_store.Load() with { HistoryEnabled = value });
    }

    partial void OnHistoryKeepPerRootChanged(decimal? value)
    {
        var keep = HistorySettings.ClampKeep((int)Math.Round(value ?? TreeUsage.Data.History.HistoryDefaults.KeepPerRoot));
        if (keep == HistorySettings.KeepPerRoot)
        {
            return;
        }

        HistorySettings.KeepPerRoot = keep;
        _store?.Save(_store.Load() with { HistoryKeepPerRoot = keep });
    }

    public string BaseFontSizeText => $"{BaseFontSize:0} px";

    partial void OnBaseFontSizeChanged(double value)
    {
        var clamped = FontSizes.Clamp(value);
        if (Math.Abs(clamped - value) > 0.001)
        {
            BaseFontSize = clamped; // snaps slider values to whole pixels
            return;
        }

        _fontService?.SetBaseSize(clamped);
    }

    private bool CanResetFontSize() => Math.Abs(BaseFontSize - FontSizes.DefaultBase) > 0.001;

    [RelayCommand(CanExecute = nameof(CanResetFontSize))]
    private void ResetFontSize() => BaseFontSize = FontSizes.DefaultBase;

    public ScanSettings ScanSettings { get; }

    public ObservableCollection<string> ExcludedPaths => ScanSettings.ExcludedPaths;

    public string DefaultExcludedPathsText { get; }

    partial void OnScanParallelismChanged(decimal? value)
    {
        var parallelism = ScanSettings.ClampParallelism((int)Math.Round(value ?? 0));
        if (parallelism == ScanSettings.Parallelism)
        {
            return;
        }

        ScanSettings.Parallelism = parallelism;
        _store?.Save(_store.Load() with { ScanParallelism = parallelism });
    }

    private bool CanAddExcludedPath() => !string.IsNullOrWhiteSpace(NewExcludedPath);

    /// <summary>Adds <see cref="NewExcludedPath"/> (an absolute path) to the exclusions.</summary>
    [RelayCommand(CanExecute = nameof(CanAddExcludedPath))]
    private void AddExcludedPath()
    {
        var path = NewExcludedPath.Trim();
        if (!Path.IsPathRooted(path))
        {
            ExcludedPathError = "Please enter an absolute path.";
            return;
        }

        var trimmed = path.Length > 1 ? path.TrimEnd('/', '\\') : path;
        if (trimmed.Length == 0)
        {
            trimmed = path;
        }

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (ExcludedPaths.Any(p => string.Equals(p, trimmed, comparison)))
        {
            ExcludedPathError = "This folder is already excluded.";
            return;
        }

        ExcludedPathError = null;
        ExcludedPaths.Add(trimmed);
        NewExcludedPath = string.Empty;
        SaveExcludedPaths();
    }

    [RelayCommand]
    private void RemoveExcludedPath(string? path)
    {
        if (path is not null && ExcludedPaths.Remove(path))
        {
            SaveExcludedPaths();
        }
    }

    private void SaveExcludedPaths() =>
        _store?.Save(_store.Load() with { ExcludedPaths = ExcludedPaths.ToList() });

    partial void OnPieOthersThresholdPercentChanged(decimal? value)
    {
        var percent = ChartSettings.Clamp(value ?? ChartSettings.DefaultOthersThresholdPercent);
        if (percent == ChartSettings.OthersThresholdPercent)
        {
            return;
        }

        ChartSettings.OthersThresholdPercent = percent;
        _store?.Save(_store.Load() with { PieOthersThresholdPercent = percent });
    }

    partial void OnBarTopCountChanged(decimal? value)
    {
        var count = ChartSettings.ClampBarTopCount((int)Math.Round(value ?? ChartSettings.DefaultBarTopCount));
        if (count == ChartSettings.BarTopCount)
        {
            return;
        }

        ChartSettings.BarTopCount = count;
        _store?.Save(_store.Load() with { BarTopCount = count });
    }

    partial void OnSelectedThemeChanged(ThemeOption value) => _themeService.SetTheme(value.Theme);
}
