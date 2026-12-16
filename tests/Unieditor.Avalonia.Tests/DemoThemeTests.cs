using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Unieditor.Avalonia.Themes;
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
}
