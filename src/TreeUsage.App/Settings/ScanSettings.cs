using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using TreeUsage.Core.Scanning;

namespace TreeUsage.App.Settings;

/// <summary>User scan preferences, merged into the platform's default <see cref="ScanOptions"/> for each scan.</summary>
public sealed partial class ScanSettings : ObservableObject
{
    public const int MaxParallelism = 32;

    /// <summary>Concurrently read folders; 0 = automatic (platform default).</summary>
    [ObservableProperty]
    private int _parallelism;

    /// <summary>User defined exclusions.</summary>
    public ObservableCollection<string> ExcludedPaths { get; } = [];

    public static ScanSettings FromAppSettings(AppSettings settings)
    {
        var result = new ScanSettings { Parallelism = ClampParallelism(settings.ScanParallelism) };
        foreach (var path in settings.ExcludedPaths.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct())
        {
            result.ExcludedPaths.Add(path);
        }

        return result;
    }

    public static int ClampParallelism(int value) => Math.Clamp(value, 0, MaxParallelism);

    /// <summary>Default options plus the user's exclusions and parallelism.</summary>
    public ScanOptions Apply(ScanOptions defaults) => defaults with
    {
        ExcludedPaths = defaults.ExcludedPaths.Concat(ExcludedPaths).Distinct().ToList(),
        MaxDegreeOfParallelism = Parallelism > 0 ? Parallelism : defaults.MaxDegreeOfParallelism,
    };
}
