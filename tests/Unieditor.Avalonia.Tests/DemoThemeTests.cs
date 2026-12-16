using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Unieditor.Avalonia.Themes;
using Unieditor.Demo;
using Unieditor.Demo.Themes;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class DemoThemeTests
{
    [AvaloniaFact]
    public void DemoBrandOverridesOnlyCoverGradientAfterMerge()
    {
        var resources = new ResourceDictionary();
        resources.MergedDictionaries.Add(new UnieditorTheme());
        resources.MergedDictionaries.Add(new DemoBrand());

        Assert.True(resources.TryGetResource("UnieditorPageCoverBrush", ThemeVariant.Light, out var lightCover));
        var lightGradient = Assert.IsType<LinearGradientBrush>(lightCover);
        Assert.Equal(
            new[] { Color.Parse("#FFE6E8FF"), Color.Parse("#FFD9E7FF"), Color.Parse("#FFD2F0F4") },
            lightGradient.GradientStops.Select(stop => stop.Color).ToArray());
        Assert.True(resources.TryGetResource("UnieditorPageCoverBrush", ThemeVariant.Dark, out var darkCover));
        var darkGradient = Assert.IsType<LinearGradientBrush>(darkCover);
        Assert.Equal(
            new[] { Color.Parse("#FF2D3355"), Color.Parse("#FF243A4F"), Color.Parse("#FF1E4347") },
            darkGradient.GradientStops.Select(stop => stop.Color).ToArray());
        Assert.True(resources.TryGetResource("UnieditorPageCoverBrush", ThemeVariant.Default, out var defaultCover));
        Assert.Equal(
            lightGradient.GradientStops.Select(stop => stop.Color),
            Assert.IsType<LinearGradientBrush>(defaultCover).GradientStops.Select(stop => stop.Color));

        Assert.True(resources.TryGetResource("UnieditorAccentBrush", ThemeVariant.Light, out var lightAccent));
        Assert.Equal(Color.Parse("#FF2383E2"), Assert.IsAssignableFrom<ISolidColorBrush>(lightAccent).Color);
        Assert.True(resources.TryGetResource("UnieditorAccentBrush", ThemeVariant.Dark, out var darkAccent));
        Assert.Equal(Color.Parse("#FF2383E2"), Assert.IsAssignableFrom<ISolidColorBrush>(darkAccent).Color);
        Assert.True(resources.TryGetResource("UnieditorSelectionBrush", ThemeVariant.Light, out var selection));
        Assert.Equal(Color.Parse("#332383E2"), Assert.IsAssignableFrom<ISolidColorBrush>(selection).Color);
        Assert.True(resources.TryGetResource("UnieditorToolbarSurfaceBrush", ThemeVariant.Light, out var toolbarSurface));
        Assert.Equal(Color.Parse("#FF2C2C2B"), Assert.IsAssignableFrom<ISolidColorBrush>(toolbarSurface).Color);

        Assert.True(resources.TryGetResource("UnieditorHeading1FontSize", null, out var heading1));
        Assert.Equal(30d, Assert.IsType<double>(heading1));
        Assert.True(resources.TryGetResource("UnieditorHeading2FontSize", null, out var heading2));
        Assert.Equal(24d, Assert.IsType<double>(heading2));

        Assert.True(resources.TryGetResource("UnieditorCodeBackgroundBrush", ThemeVariant.Light, out var codeBackground));
        Assert.Equal(Color.Parse("#FFF1F1EF"), Assert.IsAssignableFrom<ISolidColorBrush>(codeBackground).Color);
    }

    [AvaloniaFact]
    public void DemoAppDefaultsToLightThemeAndKeepsIconAndOverlayResources()
    {
        var app = new App();
        app.Initialize();

        Assert.Equal(ThemeVariant.Light, app.RequestedThemeVariant);
        Assert.Equal(ThemeVariant.Light, app.ActualThemeVariant);

        Assert.True(app.TryFindResource("UnieditorIconPlus", out var icon));
        Assert.NotNull(icon);
        Assert.True(app.TryFindResource("UnieditorAccentBrush", out var accent));
        Assert.Equal(Color.Parse("#FF2383E2"), Assert.IsAssignableFrom<ISolidColorBrush>(accent).Color);
        Assert.True(app.TryFindResource("UnieditorOverlaySurfaceBrush", out var overlaySurface));
        Assert.Equal(Color.Parse("#FFFFFFFF"), Assert.IsAssignableFrom<ISolidColorBrush>(overlaySurface).Color);
        Assert.True(app.TryFindResource("UnieditorPageCoverBrush", out var cover));
        var coverGradient = Assert.IsType<LinearGradientBrush>(cover);
        Assert.Equal(Color.Parse("#FFE6E8FF"), coverGradient.GradientStops[0].Color);

        Assert.IsType<FluentTheme>(app.Styles[0]);
        Assert.Equal(8, app.Styles.Count);
    }
}
