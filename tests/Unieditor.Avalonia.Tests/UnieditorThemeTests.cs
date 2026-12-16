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

    [AvaloniaFact]
    public void ControlThemeMapsTokensThroughResourceInclude()
    {
        var window = new Window { Width = 400, Height = 200 };
        var themeInclude = new ResourceInclude(new Uri("avares://Unieditor.Avalonia/"))
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorTheme.axaml"),
        };
        window.Resources.MergedDictionaries.Add(themeInclude);
        window.Styles.Add(new StyleInclude(new Uri("avares://Unieditor.Avalonia/"))
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorControls.axaml"),
        });

        var line = new RichTextLine { Content = new RichTextContent(new[] { new InlineRun("Hello") }) };
        window.Content = line;
        window.Show();
        try
        {
            Assert.Equal(16d, line.FontSize);
            var foreground = Assert.IsAssignableFrom<ISolidColorBrush>(line.Foreground);
            Assert.Equal(Color.Parse("#FF1F2937"), foreground.Color);
            Assert.NotNull(line.SelectionBrush);
            Assert.NotNull(line.CaretBrush);
            Assert.NotNull(line.CompositionBrush);
            Assert.NotNull(line.LinkBrush);
            Assert.NotNull(line.CodeBackgroundBrush);
            Assert.NotNull(line.CodeForegroundBrush);
            Assert.Equal(14d, line.CodeFontSize);
            Assert.Equal(1.5d, line.CaretWidth);
            Assert.True(line.DesiredSize.Width > 0);
            Assert.True(line.DesiredSize.Height > 0);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ThemeResourceOverrideChangesLineTypographyAndBrush()
    {
        var window = new Window { Width = 400, Height = 200 };
        var theme = new UnieditorTheme();
        var overrides = new ResourceDictionary();
        overrides.Add("UnieditorBodyFontSize", 28d);
        overrides.Add("UnieditorTextBrush", new SolidColorBrush(Color.Parse("#FF00AA00")));
        window.Resources.MergedDictionaries.Add(theme);
        window.Resources.MergedDictionaries.Add(overrides);
        window.Styles.Add(new StyleInclude(new Uri("avares://Unieditor.Avalonia/"))
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorControls.axaml"),
        });

        var line = new RichTextLine { Content = new RichTextContent(new[] { new InlineRun("Hello") }) };
        window.Content = line;
        window.Show();
        try
        {
            Assert.Equal(28d, line.FontSize);
            var foreground = Assert.IsAssignableFrom<ISolidColorBrush>(line.Foreground);
            Assert.Equal(Color.Parse("#FF00AA00"), foreground.Color);
            Assert.True(line.GetCaretRect(0).Height > 20);
            Assert.True(line.DesiredSize.Width > 0);
        }
        finally
        {
            window.Close();
        }
    }
}
