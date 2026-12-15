using Avalonia;
using Avalonia.Headless.XUnit;
using Unieditor.Avalonia.Themes;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class HeadlessSmokeTests
{
    [AvaloniaFact]
    public void ApplicationStartsWithHeadlessPlatform()
    {
        Assert.NotNull(Application.Current);
    }

    [AvaloniaFact]
    public void ThemeDictionaryProvidesAccentBrush()
    {
        var theme = new UnieditorTheme();

        Assert.True(theme.TryGetResource("UnieditorAccentBrush", null, out var brush));
        Assert.NotNull(brush);
    }
}
