using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Avalonia.Threading;
using TreeUsage.App.Diagnostics;
using TreeUsage.App.Theming;
using TreeUsage.App.Views;

namespace TreeUsage.App;

public partial class App : Application
{
    /// <summary>Root service provider of the application.</summary>
    public IServiceProvider? Services { get; private set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);

        // Base resources so every DynamicResource resolves even before ThemeService runs (e.g. in tests).
        Resources.MergedDictionaries.Add(ThemeResources.Build(ThemePalettes.GraphiteEmerald));
        Resources.MergedDictionaries.Add(FontSizes.Default.ToResources());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        CrashHandler.Current?.InstallDispatcherHandler(Dispatcher.UIThread);

        var services = new ServiceCollection();
        services.AddTreeUsageServices();
        var provider = services.BuildServiceProvider();
        Services = provider;

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            provider.GetRequiredService<ThemeService>().Attach(this);
            provider.GetRequiredService<FontService>().Attach(this);
            desktop.MainWindow = provider.GetRequiredService<MainWindow>();
            desktop.Exit += (_, _) => provider.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
