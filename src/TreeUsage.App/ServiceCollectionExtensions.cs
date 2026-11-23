using System.IO.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using TreeUsage.Core.Drives;
using TreeUsage.Core.Scanning;
using TreeUsage.Platform;
using TreeUsage.Platform.Drives;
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

        // View models
        services.AddSingleton<MainWindowViewModel>();

        // Views
        services.AddSingleton(sp => new MainWindow
        {
            DataContext = sp.GetRequiredService<MainWindowViewModel>(),
        });

        return services;
    }
}
