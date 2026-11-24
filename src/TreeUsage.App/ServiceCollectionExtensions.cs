using System.IO.Abstractions;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.DependencyInjection;
using TreeUsage.Core.Drives;
using TreeUsage.Data.History;
using TreeUsage.Core.Scanning;
using TreeUsage.Platform;
using TreeUsage.Platform.Drives;
using TreeUsage.Platform.Trash;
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
        services.AddSingleton(_ => new DeletionServices(
            TrashServiceFactory.CreateForCurrentPlatform(),
            PlatformProtectedPaths.CreateForCurrentPlatform(),
            new DialogDeleteConfirmation(() =>
                (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow)));

        // Settings and theming
        services.AddSingleton<ISettingsStore>(sp => new JsonSettingsStore(sp.GetRequiredService<IFileSystem>()));
        services.AddSingleton<ThemeService>();
        services.AddSingleton<FontService>();
        services.AddSingleton(sp => ChartSettings.FromAppSettings(sp.GetRequiredService<ISettingsStore>().Load()));
        services.AddSingleton(sp => ScanSettings.FromAppSettings(sp.GetRequiredService<ISettingsStore>().Load()));
        services.AddSingleton(sp => HistorySettings.FromAppSettings(sp.GetRequiredService<ISettingsStore>().Load()));
        services.AddSingleton<IHistoryRepository>(_ => new SqliteHistoryRepository(SqliteHistoryRepository.DefaultPath()));

        // View models
        services.AddSingleton<MainWindowViewModel>();
        services.AddTransient(sp => new OptionsViewModel(
            sp.GetRequiredService<ThemeService>(),
            sp.GetRequiredService<ChartSettings>(),
            sp.GetRequiredService<ISettingsStore>(),
            sp.GetRequiredService<ScanSettings>(),
            PlatformScanDefaults.DefaultExcludedPaths,
            sp.GetRequiredService<FontService>(),
            sp.GetRequiredService<HistorySettings>(),
            (sp.GetRequiredService<IHistoryRepository>() as SqliteHistoryRepository)?.DatabasePath));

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
