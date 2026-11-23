using Microsoft.Extensions.DependencyInjection;
using TreeUsage.App;
using TreeUsage.App.ViewModels;
using TreeUsage.Core.Scanning;

namespace TreeUsage.Tests;

public class CompositionRootTests
{
    [Fact]
    public void MainWindowViewModel_can_be_resolved()
    {
        using var provider = new ServiceCollection()
            .AddTreeUsageServices()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = false, ValidateScopes = true });

        provider.GetRequiredService<MainWindowViewModel>().Title.Should().Be("TreeUsage");
    }

    [Fact]
    public void DiskScanner_can_be_resolved()
    {
        using var provider = new ServiceCollection().AddTreeUsageServices().BuildServiceProvider();

        provider.GetRequiredService<IDiskScanner>().Should().BeOfType<DiskScanner>();
    }
}
