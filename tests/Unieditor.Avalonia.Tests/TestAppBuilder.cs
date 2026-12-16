using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(Unieditor.Avalonia.Tests.TestAppBuilder))]

namespace Unieditor.Avalonia.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<Application>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .UseSkia();
}
