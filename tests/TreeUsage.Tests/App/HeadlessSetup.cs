using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(TreeUsage.Tests.App.HeadlessSetup))]

namespace TreeUsage.Tests.App;

public static class HeadlessSetup
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TreeUsage.App.App>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
