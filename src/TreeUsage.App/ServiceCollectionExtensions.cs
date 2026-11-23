using System.IO.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using TreeUsage.Core.Drives;
using TreeUsage.Core.Scanning;
using TreeUsage.Platform;
using TreeUsage.Platform.Drives;
using TreeUsage.App.Settings;
using TreeUsage.App.Theming;
using TreeUsage.App.ViewModels;
using TreeUsage.App.Views;

namespace TreeUsage.App;

/// <summary>Composition root: registers all application services.</summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTreeUsageServices(this IServiceCollection services)
    {
        // Core and platform services
        services.AddSingleton<IFileSystem, FileSystem>();
        services.AddSingleton(_ => AllocatedSizeProviderFactory.CreateForCurrentPlatform());
        services.AddSingleton<IDiskScanner, DiskScanner>();
        services.AddSingleton<IDriveProvider, DriveProvider>();
        services.AddSingleton(_ => PlatformScanDefaults.CreateOptions());

        // Settings and theming
        services.AddSingleton<ISettingsStore>(sp => new JsonSettingsStore(sp.GetRequiredService<IFileSystem>()));
        services.AddSingleton<ThemeService>();
        services.AddSingleton(sp => ChartSettings.FromAppSettings(sp.GetRequiredService<ISettingsStore>().Load()));
        services.AddSingleton(sp => ScanSettings.FromAppSettings(sp.GetRequiredService<ISettingsStore>().Load()));

        // View models
        services.AddSingleton<MainWindowViewModel>();
        services.AddTransient(sp => new OptionsViewModel(
            sp.GetRequiredService<ThemeService>(),
            sp.GetRequiredService<ChartSettings>(),
            sp.GetRequiredService<ISettingsStore>(),
            sp.GetRequiredService<ScanSettings>(),
            PlatformScanDefaults.DefaultExcludedPaths));

        // Views
        services.AddTransient(sp => new OptionsWindow
        {
            DataContext = sp.GetRequiredService<OptionsViewModel>(),
        });
        services.AddSingleton(sp => new MainWindow
        {
            DataContext = sp.GetRequiredService<MainWindowViewModel>(),
            OptionsWindowFactory = sp.GetRequiredService<OptionsWindow>,
        });

        return services;
    }
}
