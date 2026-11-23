using Microsoft.Extensions.DependencyInjection;
using TreeUsage.App.ViewModels;
using TreeUsage.App.Views;

namespace TreeUsage.App;

/// <summary>Composition root: registers all application services.</summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTreeUsageServices(this IServiceCollection services)
    {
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
