using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Themes;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class UnieditorThemeTests
{
    [AvaloniaFact]
    public void ThemeProvidesSemanticTokensForLightAndDark()
    {
        var theme = new UnieditorTheme();

        Assert.True(theme.TryGetResource("UnieditorAccentBrush", ThemeVariant.Light, out var lightAccent));
        Assert.True(theme.TryGetResource("UnieditorAccentBrush", ThemeVariant.Dark, out var darkAccent));
        var lightBrush = Assert.IsAssignableFrom<ISolidColorBrush>(lightAccent);
        var darkBrush = Assert.IsAssignableFrom<ISolidColorBrush>(darkAccent);
        Assert.NotEqual(lightBrush.Color, darkBrush.Color);

        Assert.True(theme.TryGetResource("UnieditorBackgroundBrush", ThemeVariant.Light, out _));
        Assert.True(theme.TryGetResource("UnieditorSurfaceBrush", ThemeVariant.Light, out _));
        Assert.True(theme.TryGetResource("UnieditorTextBrush", ThemeVariant.Light, out _));
        Assert.True(theme.TryGetResource("UnieditorMutedTextBrush", ThemeVariant.Light, out _));
        Assert.True(theme.TryGetResource("UnieditorBorderBrush", ThemeVariant.Light, out _));
        Assert.True(theme.TryGetResource("UnieditorSelectionBrush", ThemeVariant.Light, out _));
        Assert.True(theme.TryGetResource("UnieditorCaretBrush", ThemeVariant.Light, out _));
        Assert.True(theme.TryGetResource("UnieditorCompositionBrush", ThemeVariant.Light, out _));
        Assert.True(theme.TryGetResource("UnieditorLinkBrush", ThemeVariant.Light, out _));
        Assert.True(theme.TryGetResource("UnieditorCodeForegroundBrush", ThemeVariant.Light, out _));
        Assert.True(theme.TryGetResource("UnieditorCodeBackgroundBrush", ThemeVariant.Light, out _));

        Assert.True(theme.TryGetResource("UnieditorFontFamily", null, out var fontFamily));
        var family = Assert.IsType<FontFamily>(fontFamily);
        Assert.Contains("Inter", family.Name);
        Assert.True(theme.TryGetResource("UnieditorCodeFontFamily", null, out _));
        Assert.True(theme.TryGetResource("UnieditorBodyFontSize", null, out var bodySize));
        Assert.Equal(16d, Assert.IsType<double>(bodySize));
        Assert.True(theme.TryGetResource("UnieditorCodeFontSize", null, out _));

        for (int level = 1; level <= 6; level++)
        {
            Assert.True(theme.TryGetResource($"UnieditorHeading{level}FontSize", null, out var headingSize));
            Assert.IsType<double>(headingSize);
            Assert.True(theme.TryGetResource($"UnieditorHeading{level}FontWeight", null, out var headingWeight));
            Assert.IsType<FontWeight>(headingWeight);
        }

        Assert.True(theme.TryGetResource("UnieditorBlockSpacing", null, out _));
        Assert.True(theme.TryGetResource("UnieditorBlockIndent", null, out _));
        Assert.True(theme.TryGetResource("UnieditorCardRadius", null, out _));
    }
}
