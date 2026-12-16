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
        Assert.True(theme.TryGetResource("UnieditorMathFontSize", null, out var mathFontSize));
        Assert.Equal(24d, Assert.IsType<double>(mathFontSize));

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
        Assert.True(theme.TryGetResource("UnieditorBlockCornerRadius", null, out var blockCornerRadius));
        Assert.Equal(new CornerRadius(8), Assert.IsType<CornerRadius>(blockCornerRadius));
        Assert.True(theme.TryGetResource("UnieditorCodeBlockPadding", null, out var codeBlockPadding));
        Assert.Equal(new Thickness(12, 10), Assert.IsType<Thickness>(codeBlockPadding));
        Assert.True(theme.TryGetResource("UnieditorCalloutPadding", null, out var calloutPadding));
        Assert.Equal(new Thickness(12, 8), Assert.IsType<Thickness>(calloutPadding));
        Assert.True(theme.TryGetResource("UnieditorCalloutBorderThickness", null, out var calloutBorderThickness));
        Assert.Equal(new Thickness(1), Assert.IsType<Thickness>(calloutBorderThickness));
        Assert.True(theme.TryGetResource("UnieditorColumnGap", null, out var columnGap));
        Assert.Equal(16d, Assert.IsType<double>(columnGap));
        Assert.True(theme.TryGetResource("UnieditorColumnBreakpoint", null, out var columnBreakpoint));
        Assert.Equal(520d, Assert.IsType<double>(columnBreakpoint));

        Assert.True(theme.TryGetResource("UnieditorDividerThickness", null, out var dividerThickness));
        Assert.Equal(1d, Assert.IsType<double>(dividerThickness));
        Assert.True(theme.TryGetResource("UnieditorPageMaxWidth", null, out var pageMaxWidth));
        Assert.Equal(760d, Assert.IsType<double>(pageMaxWidth));
        Assert.True(theme.TryGetResource("UnieditorBlockPadding", null, out var blockPadding));
        Assert.Equal(new Thickness(0, 2), Assert.IsType<Thickness>(blockPadding));
        Assert.True(theme.TryGetResource("UnieditorListIndent", null, out var listIndent));
        Assert.Equal(new Thickness(24, 2, 0, 0), Assert.IsType<Thickness>(listIndent));
        Assert.True(theme.TryGetResource("UnieditorMarkerMargin", null, out var markerMargin));
        Assert.Equal(new Thickness(0, 2, 8, 0), Assert.IsType<Thickness>(markerMargin));
        Assert.True(theme.TryGetResource("UnieditorQuoteBorderThickness", null, out var quoteBorderThickness));
        Assert.Equal(new Thickness(3, 0, 0, 0), Assert.IsType<Thickness>(quoteBorderThickness));
        Assert.True(theme.TryGetResource("UnieditorQuotePadding", null, out var quotePadding));
        Assert.Equal(new Thickness(12, 6, 12, 6), Assert.IsType<Thickness>(quotePadding));
        Assert.True(theme.TryGetResource("UnieditorMathBlockPadding", null, out var mathBlockPadding));
        Assert.Equal(new Thickness(16, 12), Assert.IsType<Thickness>(mathBlockPadding));
        Assert.True(theme.TryGetResource("UnieditorMathBorderThickness", null, out var mathBorderThickness));
        Assert.Equal(new Thickness(1), Assert.IsType<Thickness>(mathBorderThickness));
        Assert.True(theme.TryGetResource("UnieditorMathInputPadding", null, out var mathInputPadding));
        Assert.Equal(new Thickness(8, 6), Assert.IsType<Thickness>(mathInputPadding));
        Assert.True(theme.TryGetResource("UnieditorDividerMargin", null, out var dividerMargin));
        Assert.Equal(new Thickness(0, 8), Assert.IsType<Thickness>(dividerMargin));
        Assert.True(theme.TryGetResource("UnieditorEditorPadding", null, out var editorPadding));
        Assert.Equal(new Thickness(48, 32), Assert.IsType<Thickness>(editorPadding));

        AssertThemeBrush(theme, "UnieditorBlockMarkerBrush");
        AssertThemeBrush(theme, "UnieditorQuoteBorderBrush");
        AssertThemeBrush(theme, "UnieditorQuoteBackgroundBrush");
        AssertThemeBrush(theme, "UnieditorDividerBrush");
        AssertThemeBrush(theme, "UnieditorCheckBoxAccentBrush");
        AssertThemeBrush(theme, "UnieditorCalloutBackgroundBrush");
        AssertThemeBrush(theme, "UnieditorCalloutBorderBrush");
        AssertThemeBrush(theme, "UnieditorMathBackgroundBrush");
        AssertThemeBrush(theme, "UnieditorMathBorderBrush");
        AssertThemeColor(theme, "UnieditorMathTextColor");
        AssertThemeColor(theme, "UnieditorMathErrorColor");

        string[] linkCardBrushes =
        [
            "UnieditorLinkCardBackgroundBrush",
            "UnieditorLinkCardBorderBrush",
            "UnieditorLinkCardHoverBackgroundBrush",
            "UnieditorLinkCardHoverBorderBrush",
            "UnieditorLinkCardTitleBrush",
            "UnieditorLinkCardDescriptionBrush",
            "UnieditorLinkCardOverlineBrush",
            "UnieditorLinkCardFooterBrush",
            "UnieditorLinkCardThumbnailBackgroundBrush",
            "UnieditorLinkCardThumbnailForegroundBrush",
            "UnieditorLinkCardBadgeBackgroundBrush",
            "UnieditorLinkCardBadgeForegroundBrush",
        ];
        foreach (var key in linkCardBrushes)
        {
            AssertThemeBrush(theme, key);
        }

        Assert.True(theme.TryGetResource("UnieditorLinkCardTitleFontSize", null, out var linkCardTitleFontSize));
        Assert.Equal(16d, Assert.IsType<double>(linkCardTitleFontSize));
        Assert.True(theme.TryGetResource("UnieditorLinkCardDescriptionFontSize", null, out var linkCardDescriptionFontSize));
        Assert.Equal(14d, Assert.IsType<double>(linkCardDescriptionFontSize));
        Assert.True(theme.TryGetResource("UnieditorLinkCardOverlineFontSize", null, out var linkCardOverlineFontSize));
        Assert.Equal(12d, Assert.IsType<double>(linkCardOverlineFontSize));
        Assert.True(theme.TryGetResource("UnieditorLinkCardBadgeFontSize", null, out var linkCardBadgeFontSize));
        Assert.Equal(11d, Assert.IsType<double>(linkCardBadgeFontSize));
        Assert.True(theme.TryGetResource("UnieditorLinkCardGlyphFontSize", null, out var linkCardGlyphFontSize));
        Assert.Equal(22d, Assert.IsType<double>(linkCardGlyphFontSize));
        Assert.True(theme.TryGetResource("UnieditorLinkCardTitleFontWeight", null, out var linkCardTitleFontWeight));
        Assert.Equal(FontWeight.SemiBold, Assert.IsType<FontWeight>(linkCardTitleFontWeight));
        Assert.True(theme.TryGetResource("UnieditorLinkCardBadgeFontWeight", null, out var linkCardBadgeFontWeight));
        Assert.Equal(FontWeight.SemiBold, Assert.IsType<FontWeight>(linkCardBadgeFontWeight));
        Assert.True(theme.TryGetResource("UnieditorLinkCardPadding", null, out var linkCardPadding));
        Assert.Equal(new Thickness(12), Assert.IsType<Thickness>(linkCardPadding));
        Assert.True(theme.TryGetResource("UnieditorLinkCardBorderThickness", null, out var linkCardBorderThickness));
        Assert.Equal(new Thickness(1), Assert.IsType<Thickness>(linkCardBorderThickness));
        Assert.True(theme.TryGetResource("UnieditorLinkCardCornerRadius", null, out var linkCardCornerRadius));
        Assert.Equal(new CornerRadius(8), Assert.IsType<CornerRadius>(linkCardCornerRadius));
        Assert.True(theme.TryGetResource("UnieditorLinkCardThumbnailCornerRadius", null, out var linkCardThumbnailCornerRadius));
        Assert.Equal(new CornerRadius(6), Assert.IsType<CornerRadius>(linkCardThumbnailCornerRadius));
        Assert.True(theme.TryGetResource("UnieditorLinkCardBadgeCornerRadius", null, out var linkCardBadgeCornerRadius));
        Assert.Equal(new CornerRadius(4), Assert.IsType<CornerRadius>(linkCardBadgeCornerRadius));
        Assert.True(theme.TryGetResource("UnieditorLinkCardBadgePadding", null, out var linkCardBadgePadding));
        Assert.Equal(new Thickness(6, 2), Assert.IsType<Thickness>(linkCardBadgePadding));
        Assert.True(theme.TryGetResource("UnieditorLinkCardBadgeMargin", null, out var linkCardBadgeMargin));
        Assert.Equal(new Thickness(0, 0, 8, 0), Assert.IsType<Thickness>(linkCardBadgeMargin));
        Assert.True(theme.TryGetResource("UnieditorLinkCardTextMargin", null, out var linkCardTextMargin));
        Assert.Equal(new Thickness(12, 0, 0, 0), Assert.IsType<Thickness>(linkCardTextMargin));
        Assert.True(theme.TryGetResource("UnieditorLinkCardTextSpacing", null, out var linkCardTextSpacing));
        Assert.Equal(4d, Assert.IsType<double>(linkCardTextSpacing));
        Assert.True(theme.TryGetResource("UnieditorLinkCardThumbnailWidth", null, out var linkCardThumbnailWidth));
        Assert.Equal(120d, Assert.IsType<double>(linkCardThumbnailWidth));
        Assert.True(theme.TryGetResource("UnieditorLinkCardThumbnailHeight", null, out var linkCardThumbnailHeight));
        Assert.Equal(68d, Assert.IsType<double>(linkCardThumbnailHeight));
    }

    [AvaloniaFact]
    public void ThemeProvidesToolbarTokensForLightAndDark()
    {
        var theme = new UnieditorTheme();

        string[] toolbarBrushes =
        [
            "UnieditorToolbarSurfaceBrush",
            "UnieditorToolbarBackgroundBrush",
            "UnieditorToolbarBorderBrush",
            "UnieditorToolbarForegroundBrush",
            "UnieditorToolbarMutedForegroundBrush",
            "UnieditorToolbarHoverBrush",
            "UnieditorToolbarHoverBackgroundBrush",
            "UnieditorToolbarActiveBackgroundBrush",
            "UnieditorToolbarActiveForegroundBrush",
            "UnieditorToolbarErrorBrush",
            "UnieditorToolbarDisabledForegroundBrush",
            "UnieditorToolbarInputBackgroundBrush",
            "UnieditorToolbarLinkEditorBackgroundBrush",
        ];
        foreach (var key in toolbarBrushes)
        {
            AssertThemeBrush(theme, key);
        }

        Assert.True(theme.TryGetResource("UnieditorToolbarCornerRadius", null, out var cornerRadius));
        Assert.Equal(new CornerRadius(8), Assert.IsType<CornerRadius>(cornerRadius));
        Assert.True(theme.TryGetResource("UnieditorToolbarButtonCornerRadius", null, out var buttonRadius));
        Assert.Equal(new CornerRadius(6), Assert.IsType<CornerRadius>(buttonRadius));
        Assert.True(theme.TryGetResource("UnieditorToolbarBorderThickness", null, out var borderThickness));
        Assert.Equal(new Thickness(1), Assert.IsType<Thickness>(borderThickness));
        Assert.True(theme.TryGetResource("UnieditorToolbarPadding", null, out var padding));
        Assert.Equal(new Thickness(6), Assert.IsType<Thickness>(padding));
        Assert.True(theme.TryGetResource("UnieditorToolbarFontSize", null, out var fontSize));
        Assert.Equal(14d, Assert.IsType<double>(fontSize));
        Assert.True(theme.TryGetResource("UnieditorToolbarShadow", ThemeVariant.Light, out var lightShadow));
        Assert.True(theme.TryGetResource("UnieditorToolbarShadow", ThemeVariant.Dark, out var darkShadow));
        Assert.IsType<BoxShadows>(lightShadow);
        Assert.IsType<BoxShadows>(darkShadow);
        Assert.NotEqual(lightShadow, darkShadow);
    }

    private static void AssertThemeColor(UnieditorTheme theme, string key)
    {
        Assert.True(theme.TryGetResource(key, ThemeVariant.Light, out var light));
        Assert.True(theme.TryGetResource(key, ThemeVariant.Dark, out var dark));
        Assert.True(theme.TryGetResource(key, ThemeVariant.Default, out var fallback));
        var lightColor = Assert.IsType<Color>(light);
        var darkColor = Assert.IsType<Color>(dark);
        var fallbackColor = Assert.IsType<Color>(fallback);
        Assert.NotEqual(lightColor, darkColor);
        Assert.Equal(lightColor, fallbackColor);
    }

    private static void AssertThemeBrush(UnieditorTheme theme, string key)
    {
        Assert.True(theme.TryGetResource(key, ThemeVariant.Light, out var light));
        Assert.True(theme.TryGetResource(key, ThemeVariant.Dark, out var dark));
        Assert.True(theme.TryGetResource(key, ThemeVariant.Default, out var fallback));
        var lightBrush = Assert.IsAssignableFrom<ISolidColorBrush>(light);
        var darkBrush = Assert.IsAssignableFrom<ISolidColorBrush>(dark);
        var fallbackBrush = Assert.IsAssignableFrom<ISolidColorBrush>(fallback);
        Assert.NotEqual(lightBrush.Color, darkBrush.Color);
        Assert.Equal(lightBrush.Color, fallbackBrush.Color);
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
