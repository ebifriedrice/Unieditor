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
    public void DemoBrandOverridesLibraryTokensAfterMerge()
    {
        var resources = new ResourceDictionary();
        resources.MergedDictionaries.Add(new UnieditorTheme());
        resources.MergedDictionaries.Add(new DemoBrand());

        Assert.True(resources.TryGetResource("UnieditorAccentBrush", ThemeVariant.Light, out var lightAccent));
        Assert.Equal(Color.Parse("#FF7C3AED"), Assert.IsAssignableFrom<ISolidColorBrush>(lightAccent).Color);
        Assert.True(resources.TryGetResource("UnieditorAccentBrush", ThemeVariant.Dark, out var darkAccent));
        Assert.Equal(Color.Parse("#FFA78BFA"), Assert.IsAssignableFrom<ISolidColorBrush>(darkAccent).Color);
        Assert.True(resources.TryGetResource("UnieditorSelectionBrush", ThemeVariant.Light, out var selection));
        Assert.Equal(Color.Parse("#667C3AED"), Assert.IsAssignableFrom<ISolidColorBrush>(selection).Color);
        Assert.True(resources.TryGetResource("UnieditorToolbarActiveBackgroundBrush", ThemeVariant.Dark, out var active));
        Assert.Equal(Color.Parse("#FF2E1065"), Assert.IsAssignableFrom<ISolidColorBrush>(active).Color);

        Assert.True(resources.TryGetResource("UnieditorHeading1FontSize", null, out var heading1));
        Assert.Equal(34d, Assert.IsType<double>(heading1));
        Assert.True(resources.TryGetResource("UnieditorHeading2FontSize", null, out var heading2));
        Assert.Equal(26d, Assert.IsType<double>(heading2));

        Assert.True(resources.TryGetResource("UnieditorCodeBackgroundBrush", ThemeVariant.Light, out var codeBackground));
        Assert.Equal(Color.Parse("#FFF3F4F6"), Assert.IsAssignableFrom<ISolidColorBrush>(codeBackground).Color);
    }
}
