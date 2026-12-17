using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Themes;
using Unieditor.Avalonia.Views;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class UnieditorThemeTests
{
    [AvaloniaFact]
    public void ThemeProvidesNotionPaletteForLightAndDark()
    {
        var theme = new UnieditorTheme();

        AssertBrush(theme, "UnieditorBackgroundBrush", "#FFFFFFFF", "#FF191919");
        AssertBrush(theme, "UnieditorSurfaceBrush", "#FFF9F8F7", "#FF202020");
        AssertBrush(theme, "UnieditorSurfaceTertiaryBrush", "#FFF0EFED", "#FF252525");
        AssertBrush(theme, "UnieditorTextBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorMutedTextBrush", "#FF7D7A75", "#FF7D7A75");
        AssertBrush(theme, "UnieditorSecondaryTextBrush", "#FF7D7A75", "#FFBCBAB6");
        AssertBrush(theme, "UnieditorTertiaryTextBrush", "#FFA19E99", "#FFADA9A3");
        AssertBrush(theme, "UnieditorDisabledTextBrush", "#FFBCBAB6", "#FF7D7A75");
        AssertBrush(theme, "UnieditorPlaceholderBrush", "#FFA19E99", "#4FF0EFED");
        AssertBrush(theme, "UnieditorBorderBrush", "#FFE6E5E3", "#FF383836");
        AssertBrush(theme, "UnieditorBorderSecondaryBrush", "#FFF0EFED", "#FF2E2E2D");
        AssertBrush(theme, "UnieditorBorderStrongBrush", "#FFD4D3CF", "#FF4A4947");
        AssertBrush(theme, "UnieditorHoverBrush", "#0F37352F", "#0EFFFFFF");
        AssertBrush(theme, "UnieditorSubtleSurfaceBrush", "#0837352F", "#08FCFCFC");
        AssertBrush(theme, "UnieditorPressedBrush", "#2937352F", "#1AFFFFFF");
        AssertBrush(theme, "UnieditorAccentBrush", "#FF2383E2", "#FF2383E2");
        AssertBrush(theme, "UnieditorSelectionBrush", "#332383E2", "#388AB4F8");
        AssertBrush(theme, "UnieditorSelectionHandleBrush", "#FF2383E2", "#FF2383E2");
        AssertBrush(theme, "UnieditorCaretBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorCompositionBrush", "#332383E2", "#388AB4F8");
        AssertBrush(theme, "UnieditorLinkBrush", "#FF2383E2", "#FF5C9EE6");
        AssertBrush(theme, "UnieditorCodeForegroundBrush", "#FFEB5757", "#FF66A2CC");
        AssertBrush(theme, "UnieditorCodeBackgroundBrush", "#FFF1F1EF", "#08FCFCFC");
        AssertBrush(theme, "UnieditorCodeBlockBackgroundBrush", "#FFF7F7F5", "#08FCFCFC");
        AssertBrush(theme, "UnieditorCodeBlockBorderBrush", "#FFE9E8E6", "#FF2E2E2D");
        AssertBrush(theme, "UnieditorCodeLanguageForegroundBrush", "#FF5F5D58", "#FFB8B5AF");
        AssertBrush(theme, "UnieditorCodeLanguageHoverBackgroundBrush", "#0F37352F", "#14FFFFFF");
        AssertBrush(theme, "UnieditorCodeLanguagePressedBackgroundBrush", "#1F37352F", "#24FFFFFF");
        AssertBrush(theme, "UnieditorSyntaxKeywordBrush", "#FF8B3AA8", "#FFD2A8FF");
        AssertBrush(theme, "UnieditorSyntaxTypeBrush", "#FF0369A1", "#FF79C0FF");
        AssertBrush(theme, "UnieditorSyntaxStringBrush", "#FF2F7D4F", "#FF7EE787");
        AssertBrush(theme, "UnieditorSyntaxNumberBrush", "#FFB45309", "#FFFFA657");
        AssertBrush(theme, "UnieditorSyntaxCommentBrush", "#FF6F6B66", "#FF8B949E");
        AssertBrush(theme, "UnieditorSyntaxFunctionBrush", "#FF1D4ED8", "#FFFFD866");
        AssertBrush(theme, "UnieditorSyntaxPropertyBrush", "#FF0F766E", "#FF56D4DD");
        AssertBrush(theme, "UnieditorSyntaxOperatorBrush", "#FF57606A", "#FFC9D1D9");
        AssertBrush(theme, "UnieditorSyntaxPunctuationBrush", "#FF6B7280", "#FF9DA7B3");
        AssertBrush(theme, "UnieditorSyntaxTagBrush", "#FFC2410C", "#FFFF7B72");
        AssertBrush(theme, "UnieditorSyntaxAttributeBrush", "#FF9A6700", "#FFE3B341");
        AssertBrush(theme, "UnieditorSyntaxConstantBrush", "#FFB45309", "#FFFF9E64");

        AssertBrush(theme, "UnieditorMathBackgroundBrush", "#FFF9F8F7", "#FF202020");
        AssertBrush(theme, "UnieditorMathBorderBrush", "#FFE6E5E3", "#FF383836");
        AssertThemeColor(theme, "UnieditorMathTextColor", "#FF2C2C2B", "#FFF0EFED");
        AssertThemeColor(theme, "UnieditorMathErrorColor", "#FFEB5757", "#FFFF7369");

        AssertBrush(theme, "UnieditorBlockMarkerBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorQuoteBorderBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorQuoteBackgroundBrush", "#00000000", "#00000000");
        AssertBrush(theme, "UnieditorCalloutBackgroundBrush", "#FFF7F6F3", "#FF383836");
        AssertBrush(theme, "UnieditorCalloutBorderBrush", "#FFEDECE9", "#FF2E2E2D");
        AssertBrush(theme, "UnieditorDividerBrush", "#FFE6E5E3", "#FF383836");
        AssertBrush(theme, "UnieditorCheckBoxAccentBrush", "#FF2383E2", "#FF2383E2");
        AssertBrush(theme, "UnieditorCheckBoxGlyphBrush", "#FFFFFFFF", "#FFFFFFFF");
        AssertBrush(theme, "UnieditorInlineLightBackgroundForegroundBrush", "#FF2C2C2B", "#FF2C2C2B");

        AssertBrush(theme, "UnieditorLinkCardBackgroundBrush", "#FFFFFFFF", "#FF202020");
        AssertBrush(theme, "UnieditorLinkCardBorderBrush", "#FFE6E5E3", "#FF383836");
        AssertBrush(theme, "UnieditorLinkCardHoverBackgroundBrush", "#FFF9F8F7", "#FF252525");
        AssertBrush(theme, "UnieditorLinkCardHoverBorderBrush", "#FFD4D3CF", "#FF4A4947");
        AssertBrush(theme, "UnieditorLinkCardTitleBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorLinkCardDescriptionBrush", "#FF7D7A75", "#FFBCBAB6");
        AssertBrush(theme, "UnieditorLinkCardOverlineBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorLinkCardFooterBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorLinkCardThumbnailBackgroundBrush", "#FFF0EFED", "#FF2E2E2D");
        AssertBrush(theme, "UnieditorLinkCardThumbnailForegroundBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorLinkCardBadgeBackgroundBrush", "#FFE6F0FB", "#332383E2");
        AssertBrush(theme, "UnieditorLinkCardBadgeForegroundBrush", "#FF2383E2", "#FF8AB4F8");

        AssertCoverBrush(theme);
    }

    [AvaloniaFact]
    public void ThemeProvidesNotionPageGutterAndOverlayTokens()
    {
        var theme = new UnieditorTheme();

        AssertBrush(theme, "UnieditorPageControlsForegroundBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorPageControlHoverBackgroundBrush", "#0F37352F", "#0EFFFFFF");
        AssertBrush(theme, "UnieditorPageControlBackdropBrush", "#D9FFFFFF", "#D9252525");
        AssertBrush(theme, "UnieditorPageControlPressedBackgroundBrush", "#2937352F", "#1AFFFFFF");
        AssertBrush(theme, "UnieditorPageControlHoverForegroundBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorGutterForegroundBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorGutterHoverBackgroundBrush", "#0F37352F", "#0EFFFFFF");
        AssertBrush(theme, "UnieditorGutterHoverForegroundBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorGutterPressedBackgroundBrush", "#2937352F", "#1AFFFFFF");
        AssertBrush(theme, "UnieditorBlockRowControlsActiveBackgroundBrush", "#00000000", "#00000000");
        AssertBrush(theme, "UnieditorBlockRowControlsPinnedBackgroundBrush", "#00000000", "#00000000");
        AssertBrush(theme, "UnieditorBlockRowDropTargetBackgroundBrush", "#00000000", "#00000000");
        AssertBrush(theme, "UnieditorContentEditableOffBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorContentEditableOffBackgroundBrush", "#FFF0EFED", "#FF2B2B2A");
        AssertBrush(theme, "UnieditorDropIndicatorBrush", "#FF2383E2", "#FF2383E2");
        AssertBrush(theme, "UnieditorDropPlaceholderBrush", "#242383E2", "#2E8AB4F8");
        AssertBrush(theme, "UnieditorDropPlaceholderBorderBrush", "#992383E2", "#B35C9EE6");
        AssertBrush(theme, "UnieditorDropGuideBrush", "#FF2383E2", "#FF5C9EE6");
        AssertBrush(theme, "UnieditorBlockRowSelectedBackgroundBrush", "#1F2383E2", "#2A8AB4F8");
        AssertBrush(theme, "UnieditorBlockRowSelectedBorderBrush", "#4D2383E2", "#665C9EE6");
        AssertBrush(theme, "UnieditorTooltipBackgroundBrush", "#FF2C2C2B", "#FF2C2C2B");
        AssertBrush(theme, "UnieditorTooltipBorderBrush", "#FF363636", "#FF363636");
        AssertBrush(theme, "UnieditorTooltipForegroundBrush", "#FFF0EFED", "#FFF0EFED");
        AssertBrush(theme, "UnieditorDragGhostBackgroundBrush", "#D9F9F8F7", "#D9252525");
        AssertBrush(theme, "UnieditorDragGhostBorderBrush", "#FFE6E5E3", "#FF383836");
        AssertBrush(theme, "UnieditorDragGhostTextBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorDragGhostMutedTextBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorDropHighlightBrush", "#242383E2", "#248AB4F8");
        AssertBrush(theme, "UnieditorDropHighlightBorderBrush", "#FF2383E2", "#FF5C9EE6");

        AssertBrush(theme, "UnieditorOverlaySurfaceBrush", "#FFFFFFFF", "#FF252525");
        AssertBrush(theme, "UnieditorOverlayBorderBrush", "#FFE6E5E3", "#FF383836");
        AssertBrush(theme, "UnieditorOverlayTextBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorOverlayMutedTextBrush", "#FF7D7A75", "#FF7D7A75");
        AssertBrush(theme, "UnieditorOverlayHoverBrush", "#0F37352F", "#0EFFFFFF");
        AssertBrush(theme, "UnieditorOverlaySelectedBrush", "#1A37352F", "#1AFFFFFF");
        AssertBrush(theme, "UnieditorOverlayIconBackgroundBrush", "#FFF0EFED", "#FF2E2E2D");
        AssertBrush(theme, "UnieditorOverlayIconBrush", "#FF5F5D58", "#FFE6E5E3");
        AssertBrush(theme, "UnieditorOverlayFooterTextBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorOverlaySectionHeaderBrush", "#FFA19E99", "#FFADA9A3");

        AssertShadow(theme, "UnieditorOverlayShadow");
        AssertShadow(theme, "UnieditorDragGhostShadow");
        AssertShadow(theme, "UnieditorFocusRingShadow");
        AssertShadow(theme, "UnieditorToolbarShadow");
        Assert.True(Assert.IsType<BoxShadows>(
            Require(theme, "UnieditorTooltipShadow", ThemeVariant.Default)).Count > 0);
    }

    [AvaloniaFact]
    public void ThemeProvidesTableHandleSelectionMenuAndSheetTokens()
    {
        var theme = new UnieditorTheme();

        AssertBrush(theme, "UnieditorTableHandleBackgroundBrush", "#FFEDECE9", "#FF2E2E2D");
        AssertBrush(theme, "UnieditorTableHandleForegroundBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorTableHandleHoverBackgroundBrush", "#FFE3E2DF", "#FF3D3C3A");
        AssertBrush(theme, "UnieditorTableHandleHoverForegroundBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorTableHandleActiveBackgroundBrush", "#FF2383E2", "#FF2383E2");
        AssertBrush(theme, "UnieditorTableHandleActiveForegroundBrush", "#FFFFFFFF", "#FFFFFFFF");
        AssertBrush(theme, "UnieditorTableSelectionOutlineBrush", "#FF2383E2", "#FF5C9EE6");
        AssertBrush(theme, "UnieditorTableInsertIndicatorBrush", "#FF2383E2", "#FF5C9EE6");
        AssertBrush(theme, "UnieditorTableSwitchTrackOffBrush", "#FFD4D3CF", "#FF4A4947");
        AssertBrush(theme, "UnieditorTableSwitchTrackOnBrush", "#FF2383E2", "#FF2383E2");
        AssertBrush(theme, "UnieditorTableSwitchThumbBrush", "#FFFFFFFF", "#FFFFFFFF");
        AssertBrush(theme, "UnieditorTableMobileToolbarBackgroundBrush", "#FF2C2C2B", "#FF2F2F2E");
        AssertBrush(theme, "UnieditorTableMobileToolbarBorderBrush", "#FF3D3C3A", "#FF3D3C3A");
        AssertBrush(theme, "UnieditorTableMobileToolbarForegroundBrush", "#FFF0EFED", "#FFF0EFED");
        AssertBrush(theme, "UnieditorTableSheetBackgroundBrush", "#FFFFFFFF", "#FF1F1F1E");
        AssertBrush(theme, "UnieditorTableSheetBackdropBrush", "#66000000", "#99000000");
        AssertBrush(theme, "UnieditorTableSheetTextBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorTableSheetDividerBrush", "#FFE6E5E3", "#FF383836");
        AssertBrush(theme, "UnieditorTableMenuSearchBackgroundBrush", "#FFF7F7F5", "#FF1E1E1D");
        AssertBrush(theme, "UnieditorTableMenuSearchBorderBrush", "#FFE6E5E3", "#FF383836");
        AssertBrush(theme, "UnieditorTableMenuSearchFocusBorderBrush", "#FF2383E2", "#FF5C9EE6");

        Assert.True(theme.TryGetResource("UnieditorTableDefaultColumnWidth", null, out var defaultWidth));
        Assert.Equal(220d, Assert.IsType<double>(defaultWidth));
        Assert.True(theme.TryGetResource("UnieditorTableBlockWrapperPadding", null, out var tableWrapperPadding));
        Assert.Equal(new Thickness(0), Assert.IsType<Thickness>(tableWrapperPadding));
        Assert.True(theme.TryGetResource("UnieditorTableBlockPadding", null, out var padding));
        Assert.Equal(new Thickness(8, 12, 8, 8), Assert.IsType<Thickness>(padding));
        Assert.True(theme.TryGetResource("UnieditorTableBlockMobilePadding", null, out var mobilePadding));
        Assert.Equal(new Thickness(26, 46, 6, 12), Assert.IsType<Thickness>(mobilePadding));
        Assert.True(theme.TryGetResource("UnieditorTableCellBlockPadding", null, out var cellPadding));
        Assert.Equal(new Thickness(8, 8), Assert.IsType<Thickness>(cellPadding));
        Assert.True(theme.TryGetResource("UnieditorTableHandleTouchHeight", null, out var touchHeight));
        Assert.Equal(36d, Assert.IsType<double>(touchHeight));
        Assert.True(theme.TryGetResource("UnieditorTableSheetMaxHeight", null, out var sheetMax));
        Assert.Equal(520d, Assert.IsType<double>(sheetMax));
    }

    [AvaloniaFact]
    public void ThemeProvidesNotionTypographyAndLayoutTokens()
    {
        var theme = new UnieditorTheme();

        Assert.True(theme.TryGetResource("UnieditorFontFamily", null, out var fontFamily));
        var family = Assert.IsType<FontFamily>(fontFamily);
        Assert.Contains("Inter", family.Name);
        Assert.True(theme.TryGetResource("UnieditorCodeFontFamily", null, out var codeFamily));
        Assert.Contains("JetBrains Mono", Assert.IsType<FontFamily>(codeFamily).Name);
        Assert.True(theme.TryGetResource("UnieditorEmojiFontFamily", null, out var emojiFamily));
        Assert.Contains("Noto Color Emoji", Assert.IsType<FontFamily>(emojiFamily).Name);

        AssertDouble(theme, "UnieditorBodyFontSize", 16d);
        AssertDouble(theme, "UnieditorBodyLineHeight", 24d);
        AssertDouble(theme, "UnieditorSmallFontSize", 12d);
        AssertDouble(theme, "UnieditorSmallLineHeight", 14d);
        AssertDouble(theme, "UnieditorCodeFontSize", 13.6d);
        AssertDouble(theme, "UnieditorCodeLineHeight", 20.4d);
        AssertDouble(theme, "UnieditorMathFontSize", 24d);
        AssertDouble(theme, "UnieditorPageTitleFontSize", 40d);
        AssertDouble(theme, "UnieditorPageTitleLineHeight", 48d);
        AssertWeight(theme, "UnieditorPageTitleFontWeight", FontWeight.Bold);
        AssertCornerRadius(theme, "UnieditorTooltipCornerRadius", new CornerRadius(6));
        AssertThickness(theme, "UnieditorTooltipBorderThickness", new Thickness(1));
        AssertThickness(theme, "UnieditorTooltipPadding", new Thickness(10, 8));
        AssertDouble(theme, "UnieditorTooltipFontSize", 12d);
        AssertDouble(theme, "UnieditorTooltipLineHeight", 16d);
        AssertDouble(theme, "UnieditorTooltipLineGap", 2d);
        AssertDouble(theme, "UnieditorTooltipOffset", 6d);

        double[] headingSizes = [30d, 24d, 20d, 18d, 16d, 14d];
        double[] headingLineHeights = [39d, 31.2d, 26d, 24d, 24d, 21d];
        for (int level = 1; level <= 6; level++)
        {
            AssertDouble(theme, $"UnieditorHeading{level}FontSize", headingSizes[level - 1]);
            AssertDouble(theme, $"UnieditorHeading{level}LineHeight", headingLineHeights[level - 1]);
            AssertWeight(theme, $"UnieditorHeading{level}FontWeight", FontWeight.SemiBold);
        }

        AssertWeight(theme, "UnieditorBoldFontWeight", FontWeight.Bold);
        AssertWeight(theme, "UnieditorLinkCardTitleFontWeight", FontWeight.SemiBold);
        AssertWeight(theme, "UnieditorLinkCardBadgeFontWeight", FontWeight.SemiBold);

        AssertDouble(theme, "UnieditorLinkCardTitleFontSize", 16d);
        AssertDouble(theme, "UnieditorLinkCardDescriptionFontSize", 14d);
        AssertDouble(theme, "UnieditorLinkCardOverlineFontSize", 12d);
        AssertDouble(theme, "UnieditorLinkCardBadgeFontSize", 11d);
        AssertDouble(theme, "UnieditorLinkCardGlyphFontSize", 22d);

        AssertDouble(theme, "UnieditorBlockSpacing", 2d);
        AssertDouble(theme, "UnieditorBlockIndent", 32d);
        AssertDouble(theme, "UnieditorCardRadius", 8d);
        AssertCornerRadius(theme, "UnieditorCardCornerRadius", new CornerRadius(8));
        AssertCornerRadius(theme, "UnieditorBlockCornerRadius", new CornerRadius(6));
        AssertDouble(theme, "UnieditorCaretWidth", 1.5d);
        AssertDouble(theme, "UnieditorDividerThickness", 1d);
        AssertDouble(theme, "UnieditorPageMaxWidth", 720d);
        AssertDouble(theme, "UnieditorPageFullWidthBreakpoint", 960d);
        AssertDouble(theme, "UnieditorGridGap", 16d);
        AssertDouble(theme, "UnieditorGridWideBreakpoint", 960d);
        AssertDouble(theme, "UnieditorGridCompactBreakpoint", 640d);
        AssertThickness(theme, "UnieditorPageFullWidthMargin", new Thickness(96, 0, 96, 0));
        AssertThickness(theme, "UnieditorPageFullWidthCompactMargin", new Thickness(24, 0, 24, 0));
        AssertThickness(theme, "UnieditorBlockPadding", new Thickness(6));
        AssertThickness(theme, "UnieditorListIndent", new Thickness(32, 0, 0, 0));
        AssertThickness(theme, "UnieditorMarkerMargin", new Thickness(2, 0, 0, 0));
        AssertDouble(theme, "UnieditorMarkerWidth", 24d);
        AssertThickness(theme, "UnieditorQuoteBorderThickness", new Thickness(3, 0, 0, 0));
        AssertThickness(theme, "UnieditorQuoteBlockPadding", new Thickness(8));
        AssertThickness(theme, "UnieditorQuotePadding", new Thickness(0, 0, 14, 0));
        AssertThickness(theme, "UnieditorCodeBlockPadding", new Thickness(22, 24));
        AssertThickness(theme, "UnieditorCodeBlockWrapperPadding", new Thickness(8));
        AssertCornerRadius(theme, "UnieditorCodeBlockCornerRadius", new CornerRadius(10));
        AssertThickness(theme, "UnieditorCodeBlockBorderThickness", new Thickness(0));
        AssertThickness(theme, "UnieditorCodeLanguagePadding", new Thickness(8, 3));
        AssertCornerRadius(theme, "UnieditorCodeLanguageCornerRadius", new CornerRadius(6));
        AssertDouble(theme, "UnieditorCodeLanguageFontSize", 12d);
        AssertDouble(theme, "UnieditorCodeLanguageLineHeight", 16d);
        AssertThickness(theme, "UnieditorCodeLanguageMargin", new Thickness(0, -24, 0, 0));
        AssertDouble(theme, "UnieditorCodeLanguageChevronSize", 12d);
        AssertDouble(theme, "UnieditorCodeLanguagePickerWidth", 220d);
        AssertDouble(theme, "UnieditorCodeLanguagePickerMaxHeight", 320d);
        AssertThickness(theme, "UnieditorCodeLanguagePickerPadding", new Thickness(4));
        AssertDouble(theme, "UnieditorCodeLanguageOptionHeight", 32d);
        AssertThickness(theme, "UnieditorCodeLanguageOptionPadding", new Thickness(8, 0));
        AssertCornerRadius(theme, "UnieditorCodeLanguageOptionCornerRadius", new CornerRadius(6));
        AssertDouble(theme, "UnieditorCodeLanguageOptionSpacing", 8d);
        AssertDouble(theme, "UnieditorCodeLanguageOptionFontSize", 13d);
        AssertDouble(theme, "UnieditorCodeLanguageCheckSize", 14d);
        AssertThickness(theme, "UnieditorMathBlockPadding", new Thickness(16, 16));
        AssertThickness(theme, "UnieditorMathBorderThickness", new Thickness(0));
        AssertCornerRadius(theme, "UnieditorMathCornerRadius", new CornerRadius(10));
        AssertThickness(theme, "UnieditorMathInputPadding", new Thickness(8, 6));
        AssertThickness(theme, "UnieditorCalloutPadding", new Thickness(12));
        AssertThickness(theme, "UnieditorCalloutBlockPadding", new Thickness(8));
        AssertThickness(theme, "UnieditorCalloutBorderThickness", new Thickness(0));
        AssertCornerRadius(theme, "UnieditorCalloutCornerRadius", new CornerRadius(10));
        AssertDouble(theme, "UnieditorColumnGap", 16d);
        AssertDouble(theme, "UnieditorColumnBreakpoint", 520d);
        AssertThickness(theme, "UnieditorDividerMargin", new Thickness(0, 4));
        AssertThickness(theme, "UnieditorEditorPadding", new Thickness(0, 16, 0, 80));
        AssertThickness(theme, "UnieditorEditorCompactPadding", new Thickness(18, 16, 18, 80));

        AssertThickness(theme, "UnieditorLinkCardPadding", new Thickness(12));
        AssertThickness(theme, "UnieditorLinkCardBorderThickness", new Thickness(1));
        AssertCornerRadius(theme, "UnieditorLinkCardCornerRadius", new CornerRadius(10));
        AssertCornerRadius(theme, "UnieditorLinkCardThumbnailCornerRadius", new CornerRadius(6));
        AssertCornerRadius(theme, "UnieditorLinkCardBadgeCornerRadius", new CornerRadius(4));
        AssertThickness(theme, "UnieditorLinkCardBadgePadding", new Thickness(6, 2));
        AssertThickness(theme, "UnieditorLinkCardBadgeMargin", new Thickness(0, 0, 8, 0));
        AssertThickness(theme, "UnieditorLinkCardTextMargin", new Thickness(12, 0, 0, 0));
        AssertDouble(theme, "UnieditorLinkCardTextSpacing", 4d);
        AssertDouble(theme, "UnieditorLinkCardThumbnailWidth", 120d);
        AssertDouble(theme, "UnieditorLinkCardThumbnailHeight", 68d);

        AssertDouble(theme, "UnieditorPageCoverHeight", 180d);
        AssertDouble(theme, "UnieditorPageIconButtonSize", 64d);
        AssertDouble(theme, "UnieditorPageIconFontSize", 48d);
        AssertDouble(theme, "UnieditorPageCompactBreakpoint", 640d);
        AssertThickness(theme, "UnieditorPageHeaderPadding", new Thickness(0));
        AssertThickness(theme, "UnieditorPageHeaderContentPadding", new Thickness(8, 32, 8, 0));
        AssertThickness(theme, "UnieditorPageHeaderCoveredContentPadding", new Thickness(8, 16, 8, 0));
        AssertThickness(theme, "UnieditorPageHeaderCompactContentPadding", new Thickness(24, 24, 24, 0));
        AssertThickness(theme, "UnieditorPageHeaderCompactCoveredContentPadding", new Thickness(24, 16, 24, 0));
        AssertThickness(theme, "UnieditorPageHeaderControlsMargin", new Thickness(0, 10, 12, 0));
        AssertThickness(theme, "UnieditorPageHeaderCompactControlsMargin", new Thickness(0, 8, 8, 4));
        AssertThickness(theme, "UnieditorPageHeaderBodyMargin", new Thickness(8, 0, 8, 0));
        AssertThickness(theme, "UnieditorPageHeaderCompactBodyMargin", new Thickness(24, 0, 24, 0));
        AssertThickness(theme, "UnieditorPageCoverOverlapMargin", new Thickness(0, 0, 0, 32));
        AssertDouble(theme, "UnieditorPageHeaderContentSpacing", 16d);
        AssertDouble(theme, "UnieditorPageControlHeight", 28d);
        AssertDouble(theme, "UnieditorPageControlSpacing", 6d);
        AssertDouble(theme, "UnieditorPageControlIconSize", 16d);
        AssertCornerRadius(theme, "UnieditorPageControlRadius", new CornerRadius(6));
        AssertDouble(theme, "UnieditorGutterButtonSize", 24d);
        AssertCornerRadius(theme, "UnieditorOverlayGutterCornerRadius", new CornerRadius(6));
        AssertDouble(theme, "UnieditorEmojiPickerListMaxHeight", 236d);
        AssertDouble(theme, "UnieditorEmojiSearchHeight", 32d);
        AssertThickness(theme, "UnieditorEmojiSearchPadding", new Thickness(8, 0));
        AssertCornerRadius(theme, "UnieditorEmojiSearchCornerRadius", new CornerRadius(6));
        AssertDouble(theme, "UnieditorEmojiSearchFontSize", 14d);
        AssertDouble(theme, "UnieditorCoverPickerWidth", 272d);
        AssertThickness(theme, "UnieditorCoverOptionPadding", new Thickness(2));
        AssertDouble(theme, "UnieditorCoverSwatchWidth", 58d);
        AssertDouble(theme, "UnieditorCoverSwatchHeight", 38d);
        AssertCornerRadius(theme, "UnieditorCoverSwatchCornerRadius", new CornerRadius(6));
        AssertDouble(theme, "UnieditorCoverPresetSpacing", 6d);
        AssertDouble(theme, "UnieditorCoverCheckSize", 18d);
        AssertCornerRadius(theme, "UnieditorCoverCheckCornerRadius", new CornerRadius(9));
        AssertDouble(theme, "UnieditorGutterIconSize", 16d);
        AssertDouble(theme, "UnieditorBlockRowControlsLaneWidth", 52d);
        AssertDouble(theme, "UnieditorBlockRowControlsTrailingGap", 4d);
        AssertDouble(theme, "UnieditorBlockRowControlsFirstLineOffset", 0d);
        AssertDouble(theme, "UnieditorBlockRowControlsHiddenOpacity", 0d);
        AssertDouble(theme, "UnieditorBlockRowControlsVisibleOpacity", 1d);
        AssertDouble(theme, "UnieditorBlockRowControlsActiveOpacity", 1d);
        AssertDouble(theme, "UnieditorBlockRowControlsPinnedOpacity", 1d);
        AssertDouble(theme, "UnieditorBlockRowDropIndicatorOpacity", 1d);
        AssertDouble(theme, "UnieditorBlockRowDropPlaceholderOpacity", 1d);
        AssertDouble(theme, "UnieditorBlockRowDropGuideOpacity", 1d);
        AssertDouble(theme, "UnieditorBlockRowSelectedOpacity", 1d);
        AssertDouble(theme, "UnieditorBlockRowDropHighlightOpacity", 1d);
        AssertDouble(theme, "UnieditorBlockRowDropHighlightDuration", 420d);
        AssertDouble(theme, "UnieditorDropIndicatorThickness", 2d);
        AssertDouble(theme, "UnieditorDropGuideThickness", 3d);
        AssertThickness(theme, "UnieditorDropPlaceholderBorderThickness", new Thickness(1));
        AssertCornerRadius(theme, "UnieditorDropPlaceholderCornerRadius", new CornerRadius(6));
        AssertThickness(theme, "UnieditorBlockRowSelectedBorderThickness", new Thickness(1));
        AssertCornerRadius(theme, "UnieditorBlockRowSelectedCornerRadius", new CornerRadius(6));
        AssertDouble(theme, "UnieditorDragGhostIconSize", 16d);
        AssertDouble(theme, "UnieditorDragGhostGripSize", 14d);
        AssertDouble(theme, "UnieditorDragGhostContentMaxWidth", 300d);
        AssertCornerRadius(theme, "UnieditorDropHighlightCornerRadius", new CornerRadius(6));
        AssertThickness(theme, "UnieditorDropHighlightBorderThickness", new Thickness(1.5));
        AssertDouble(theme, "UnieditorDragGhostSpacing", 8d);
        AssertThickness(theme, "UnieditorDragGhostPadding", new Thickness(10, 8));
        AssertCornerRadius(theme, "UnieditorDragGhostCornerRadius", new CornerRadius(8));
        AssertDouble(theme, "UnieditorOverlayIconSize", 20d);
        AssertDouble(theme, "UnieditorOverlayRowHeight", 32d);
        AssertDouble(theme, "UnieditorOverlayRowSpacing", 1d);
        AssertDouble(theme, "UnieditorOverlayLabelLineHeight", 16.8d);
        AssertDouble(theme, "UnieditorOverlayHintLineHeight", 14.4d);
        AssertCornerRadius(theme, "UnieditorOverlayRadius", new CornerRadius(10));
        AssertDouble(theme, "UnieditorToolbarHeight", 36d);
        AssertDouble(theme, "UnieditorToolbarIconSize", 18d);
        AssertDouble(theme, "UnieditorToolbarButtonSize", 30d);
        AssertDouble(theme, "UnieditorOverlayCheckIconSize", 16d);
        AssertDouble(theme, "UnieditorToolbarDividerWidth", 1d);
        AssertDouble(theme, "UnieditorToolbarDividerHeight", 18d);
        AssertThickness(theme, "UnieditorToolbarDividerMargin", new Thickness(2, 0));
        AssertThickness(theme, "UnieditorToolbarIconButtonPadding", new Thickness(0));
        AssertDouble(theme, "UnieditorToolbarDisabledOpacity", 0.5d);
        AssertDouble(theme, "UnieditorToolbarPopoverGap", 4d);
        AssertThickness(theme, "UnieditorToolbarPopoverPadding", new Thickness(6));
        AssertDouble(theme, "UnieditorToolbarPopoverSpacing", 6d);
        AssertDouble(theme, "UnieditorToolbarBlockPopoverWidth", 220d);
        AssertDouble(theme, "UnieditorToolbarBlockPopoverMaxHeight", 360d);
        AssertThickness(theme, "UnieditorToolbarLinkPopoverPadding", new Thickness(8));
        AssertDouble(theme, "UnieditorToolbarLinkInputMinHeight", 32d);
        AssertDouble(theme, "UnieditorToolbarLinkActionMinHeight", 30d);
        AssertThickness(theme, "UnieditorToolbarLinkActionPadding", new Thickness(10, 4));
        AssertDouble(theme, "UnieditorToolbarLinkActionSpacing", 6d);
        AssertDouble(theme, "UnieditorColorPopoverWidth", 196d);
        AssertThickness(theme, "UnieditorColorPopoverPadding", new Thickness(8));
        AssertDouble(theme, "UnieditorColorPopoverSpacing", 8d);
        AssertDouble(theme, "UnieditorColorSwatchCellWidth", 40d);
        AssertDouble(theme, "UnieditorColorSwatchCellHeight", 36d);
        AssertDouble(theme, "UnieditorColorSwatchSize", 22d);
        AssertCornerRadius(theme, "UnieditorColorSwatchCornerRadius", new CornerRadius(11));
        AssertDouble(theme, "UnieditorColorSwatchCheckSize", 12d);
        AssertCornerRadius(theme, "UnieditorColorSwatchCheckCornerRadius", new CornerRadius(6));
        AssertDouble(theme, "UnieditorColorSwatchCheckIconSize", 10d);
    }

    [AvaloniaFact]
    public void CoverPresetsProvideDistinctLightAndDarkGradientBrushes()
    {
        var theme = new UnieditorTheme();
        var resourceKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var preset in PageHeaderView.CoverPresets)
        {
            var key = PageHeaderView.CoverBrushResourceKeyForPreset(preset);
            Assert.True(resourceKeys.Add(key), $"Duplicate cover brush resource key '{key}'.");
            var light = Assert.IsType<LinearGradientBrush>(Require(theme, key, ThemeVariant.Light));
            var dark = Assert.IsType<LinearGradientBrush>(Require(theme, key, ThemeVariant.Dark));
            var fallback = Assert.IsType<LinearGradientBrush>(Require(theme, key, ThemeVariant.Default));
            Assert.True(light.GradientStops.Count >= 2, $"{key} light stops");
            Assert.True(dark.GradientStops.Count >= 2, $"{key} dark stops");
            Assert.Equal(
                light.GradientStops.Select(stop => stop.Color),
                fallback.GradientStops.Select(stop => stop.Color));
            Assert.NotEqual(
                light.GradientStops.Select(stop => stop.Color),
                dark.GradientStops.Select(stop => stop.Color));
        }

        Assert.Equal(7, resourceKeys.Count);
        Assert.Equal("UnieditorPageCoverOceanBrush", PageHeaderView.CoverBrushResourceKeyForPreset("ocean"));
        Assert.Equal("UnieditorPageCoverSlateBrush", PageHeaderView.CoverBrushResourceKeyForPreset("slate"));
        Assert.Equal("UnieditorPageCoverBrush", PageHeaderView.CoverBrushResourceKeyForPreset("unknown"));
    }

    [AvaloniaFact]
    public void ThemeProvidesCoherentLightAndDarkMobileInteractionTokens()
    {
        var theme = new UnieditorTheme();

        AssertBrush(theme, "UnieditorMobileToolbarBackgroundBrush", "#FFFFFFFF", "#FF202020");
        AssertBrush(theme, "UnieditorMobileToolbarBorderBrush", "#FFE6E5E3", "#FF383836");
        AssertBrush(theme, "UnieditorMobileToolbarForegroundBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorMobileToolbarMutedForegroundBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorMobileToolbarHoverBrush", "#0F37352F", "#14FFFFFF");
        AssertBrush(theme, "UnieditorMobileToolbarPressedBrush", "#2937352F", "#26FFFFFF");
        AssertBrush(theme, "UnieditorMobileToolbarActiveBackgroundBrush", "#1A2383E2", "#332383E2");
        AssertBrush(theme, "UnieditorMobileToolbarActiveForegroundBrush", "#FF2383E2", "#FF8AB4F8");
        AssertBrush(theme, "UnieditorMobileToolbarDividerBrush", "#FFE6E5E3", "#FF383836");
        AssertBrush(theme, "UnieditorMobileToolbarDisabledForegroundBrush", "#FFBCBAB6", "#FF7D7A75");

        AssertBrush(theme, "UnieditorMobileSheetBackgroundBrush", "#FFFFFFFF", "#FF1F1F1E");
        AssertBrush(theme, "UnieditorMobileSheetDividerBrush", "#FFF0EFED", "#FF2E2E2D");
        AssertBrush(theme, "UnieditorMobileSheetTextBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorMobileSheetMutedTextBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorMobileSheetSectionHeaderBrush", "#FFA19E99", "#FFADA9A3");
        AssertBrush(theme, "UnieditorMobileSheetHoverBrush", "#0F37352F", "#0EFFFFFF");
        AssertBrush(theme, "UnieditorMobileSheetPressedBrush", "#2937352F", "#1AFFFFFF");
        AssertBrush(theme, "UnieditorMobileSheetSelectedBrush", "#1A37352F", "#1AFFFFFF");
        AssertBrush(theme, "UnieditorMobileSheetAccentBrush", "#FF2383E2", "#FF5C9EE6");
        AssertBrush(theme, "UnieditorMobileSheetDestructiveBrush", "#FFD44C47", "#FFFF7369");

        AssertBrush(theme, "UnieditorMobilePopoverSurfaceBrush", "#FFFFFFFF", "#FF252525");
        AssertBrush(theme, "UnieditorMobilePopoverBorderBrush", "#FFE6E5E3", "#FF383836");
        AssertBrush(theme, "UnieditorMobilePopoverTextBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorMobilePopoverMutedTextBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorMobilePopoverHoverBrush", "#0F37352F", "#0EFFFFFF");
        AssertBrush(theme, "UnieditorMobilePopoverPressedBrush", "#2937352F", "#1AFFFFFF");
        AssertBrush(theme, "UnieditorMobilePopoverSelectedBrush", "#1A37352F", "#1AFFFFFF");
        AssertBrush(theme, "UnieditorMobilePopoverInputBackgroundBrush", "#FFF9F8F7", "#FF1E1E1D");
        AssertBrush(theme, "UnieditorMobilePopoverErrorBrush", "#FFEB5757", "#FFFF8A80");

        Assert.True(theme.TryGetResource("UnieditorMobilePopoverShadow", ThemeVariant.Light, out var lightShadow));
        Assert.True(theme.TryGetResource("UnieditorMobilePopoverShadow", ThemeVariant.Dark, out var darkShadow));
        Assert.IsType<BoxShadows>(lightShadow);
        Assert.IsType<BoxShadows>(darkShadow);
        Assert.NotEqual(lightShadow, darkShadow);

        AssertDouble(theme, "UnieditorMobileToolbarHeight", 52d);
        AssertDouble(theme, "UnieditorMobileToolbarButtonSize", 40d);
        AssertDouble(theme, "UnieditorMobileToolbarIconSize", 20d);
        AssertDouble(theme, "UnieditorMobileToolbarChevronSize", 14d);
        AssertDouble(theme, "UnieditorMobileToolbarFontSize", 14d);
        AssertDouble(theme, "UnieditorMobileSheetHeaderHeight", 56d);
        AssertDouble(theme, "UnieditorMobileSheetTouchTarget", 44d);
        AssertDouble(theme, "UnieditorMobileSheetTitleFontSize", 16d);
        AssertDouble(theme, "UnieditorMobileSheetActionFontSize", 16d);
        AssertDouble(theme, "UnieditorMobileSheetRowHeight", 54d);
        AssertDouble(theme, "UnieditorMobileSheetRowFontSize", 16d);
        AssertDouble(theme, "UnieditorMobileSheetRowIconSize", 20d);
        AssertDouble(theme, "UnieditorMobileSheetShortcutFontSize", 14d);
        AssertDouble(theme, "UnieditorMobileSheetSectionHeaderFontSize", 13d);
        AssertDouble(theme, "UnieditorMobileSheetFooterMinHeight", 44d);
        AssertDouble(theme, "UnieditorMobileColorTabHeight", 44d);
        AssertDouble(theme, "UnieditorMobileColorSwatchCellHeight", 44d);
        AssertDouble(theme, "UnieditorMobileColorSwatchSize", 24d);
        AssertDouble(theme, "UnieditorMobileColorDefaultHeight", 48d);
        AssertDouble(theme, "UnieditorMobileLinkInputHeight", 44d);
        AssertDouble(theme, "UnieditorMobileLinkActionHeight", 44d);
        AssertThickness(theme, "UnieditorMobileToolbarPinnedPadding", new Thickness(4));
        AssertThickness(theme, "UnieditorMobileSheetHeaderPadding", new Thickness(4));
        AssertThickness(theme, "UnieditorMobileSheetRowPadding", new Thickness(16, 0, 16, 0));
        AssertCornerRadius(theme, "UnieditorMobileToolbarButtonRadius", new CornerRadius(8));
        AssertCornerRadius(theme, "UnieditorMobilePopoverCornerRadius", new CornerRadius(14));
        AssertCornerRadius(theme, "UnieditorMobileColorSwatchRadius", new CornerRadius(12));
    }

    [AvaloniaFact]
    public void ThemeProvidesColumnResizeTokens()
    {
        var theme = new UnieditorTheme();

        AssertDouble(theme, "UnieditorColumnMinWidth", 96d);
        AssertDouble(theme, "UnieditorColumnSplitterThickness", 2d);
        AssertBrush(theme, "UnieditorColumnSplitterBrush", "#FFD4D3CF", "#FF4A4947");
        AssertBrush(theme, "UnieditorColumnSplitterActiveBrush", "#FF2383E2", "#FF2383E2");
    }

    [AvaloniaFact]
    public void EmojiFontTokenUsesBundledNotoFamilyWithDefaultFallback()
    {
        var theme = new UnieditorTheme();

        Assert.True(theme.TryGetResource("UnieditorEmojiFontFamily", null, out var raw));
        var family = Assert.IsType<FontFamily>(raw);
        Assert.Equal("Noto Color Emoji", family.Name);
        Assert.Equal(["Noto Color Emoji", "$Default"], family.FamilyNames);
        Assert.NotNull(family.Key);
        Assert.Contains(
            "avares://Unieditor.Avalonia/Assets/Fonts/NotoColorEmoji.ttf#Noto Color Emoji",
            family.Key.Source.ToString(),
            StringComparison.Ordinal);
        Assert.True(AssetLoader.Exists(
            new Uri("avares://Unieditor.Avalonia/Assets/Fonts/NotoColorEmoji.ttf")));
        Assert.True(FontManager.Current.TryGetGlyphTypeface(new Typeface(family), out var glyphTypeface));
        Assert.Equal("Noto Color Emoji", glyphTypeface.FamilyName);
    }

    [AvaloniaFact]
    public void ThemeProvidesScrollbarAndFocusTokens()
    {
        var theme = new UnieditorTheme();
        AssertThemeColor(theme, "ScrollBarThumbBackgroundColor", "#40000000", "#40FFFFFF");
        AssertThemeColor(theme, "ScrollBarPanningThumbBackgroundColor", "#40000000", "#40FFFFFF");
        AssertBrush(theme, "UnieditorScrollbarThumbBrush", "#40000000", "#40FFFFFF");
        AssertBrush(theme, "UnieditorScrollbarThumbHoverBrush", "#66000000", "#66FFFFFF");
        AssertBrush(theme, "UnieditorScrollbarThumbPressedBrush", "#99000000", "#80FFFFFF");
        AssertBrush(theme, "ScrollBarThumbFillPointerOver", "#66000000", "#66FFFFFF");
        AssertBrush(theme, "ScrollBarThumbFillPressed", "#99000000", "#80FFFFFF");
        AssertBrush(theme, "ScrollBarThumbFillDisabled", "#00000000", "#00000000");
        AssertBrush(theme, "ScrollBarTrackFill", "#00000000", "#00000000");
        AssertBrush(theme, "ScrollBarTrackStroke", "#00000000", "#00000000");
        AssertShadow(theme, "UnieditorFocusRingShadow");
    }

    [AvaloniaFact]
    public void ThemeProvidesDarkNotionToolbarTokensForLightAndDark()
    {
        var theme = new UnieditorTheme();

        AssertBrush(theme, "UnieditorToolbarSurfaceBrush", "#FF2C2C2B", "#FF2C2C2B");
        AssertBrush(theme, "UnieditorToolbarBackgroundBrush", "#FF2C2C2B", "#FF2C2C2B");
        AssertBrush(theme, "UnieditorToolbarBorderBrush", "#00000000", "#FF383836");
        AssertBrush(theme, "UnieditorToolbarForegroundBrush", "#FFF0EFED", "#FFF0EFED");
        AssertBrush(theme, "UnieditorToolbarMutedForegroundBrush", "#FFADA9A3", "#FFADA9A3");
        AssertBrush(theme, "UnieditorToolbarHoverBrush", "#14FFFFFF", "#14FFFFFF");
        AssertBrush(theme, "UnieditorToolbarHoverBackgroundBrush", "#14FFFFFF", "#14FFFFFF");
        AssertBrush(theme, "UnieditorToolbarActiveBackgroundBrush", "#332383E2", "#408AB4F8");
        AssertBrush(theme, "UnieditorToolbarActiveForegroundBrush", "#FF8AB4F8", "#FF8AB4F8");
        AssertBrush(theme, "UnieditorToolbarSeparatorBrush", "#FF454443", "#FF454443");
        AssertBrush(theme, "UnieditorToolbarErrorBrush", "#FFFF8A80", "#FFFF8A80");
        AssertBrush(theme, "UnieditorToolbarDisabledForegroundBrush", "#FF7D7A75", "#FF7D7A75");
        AssertBrush(theme, "UnieditorToolbarButtonBackgroundBrush", "#00000000", "#00000000");
        AssertBrush(theme, "UnieditorToolbarButtonBorderBrush", "#00000000", "#00000000");
        AssertBrush(theme, "UnieditorToolbarInputBackgroundBrush", "#FF1F1F1E", "#FF1E1E1D");
        AssertBrush(theme, "UnieditorToolbarLinkEditorBackgroundBrush", "#FF252524", "#FF232322");

        AssertCornerRadius(theme, "UnieditorToolbarCornerRadius", new CornerRadius(8));
        AssertCornerRadius(theme, "UnieditorToolbarButtonCornerRadius", new CornerRadius(6));
        AssertThickness(theme, "UnieditorToolbarBorderThickness", new Thickness(1));
        AssertThickness(theme, "UnieditorToolbarButtonBorderThickness", new Thickness(1));
        AssertThickness(theme, "UnieditorToolbarPadding", new Thickness(6, 2));
        AssertThickness(theme, "UnieditorToolbarButtonPadding", new Thickness(8, 4));
        AssertThickness(theme, "UnieditorToolbarInputPadding", new Thickness(6, 4));
        AssertThickness(theme, "UnieditorToolbarPickerPadding", new Thickness(4));
        AssertThickness(theme, "UnieditorToolbarLinkEditorPadding", new Thickness(4));
        AssertDouble(theme, "UnieditorToolbarFontSize", 14d);
        AssertDouble(theme, "UnieditorToolbarButtonMinWidth", 30d);
        AssertDouble(theme, "UnieditorToolbarButtonMinHeight", 30d);
        AssertDouble(theme, "UnieditorToolbarItemSpacing", 4d);
        AssertDouble(theme, "UnieditorToolbarLineSpacing", 4d);
        AssertDouble(theme, "UnieditorToolbarLayoutSpacing", 4d);
        AssertDouble(theme, "UnieditorToolbarBlockPickerMinWidth", 160d);
        AssertDouble(theme, "UnieditorToolbarLinkInputMinWidth", 220d);

        Assert.True(theme.TryGetResource("UnieditorToolbarShadow", ThemeVariant.Light, out var lightShadow));
        Assert.True(theme.TryGetResource("UnieditorToolbarShadow", ThemeVariant.Dark, out var darkShadow));
        Assert.IsType<BoxShadows>(lightShadow);
        Assert.IsType<BoxShadows>(darkShadow);
        Assert.NotEqual(lightShadow, darkShadow);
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
            Assert.Equal(24d, line.LineHeight);
            Assert.Equal(FontWeight.Normal, line.FontWeight);
            var foreground = Assert.IsAssignableFrom<ISolidColorBrush>(line.Foreground);
            Assert.Equal(Color.Parse("#FF2C2C2B"), foreground.Color);
            Assert.NotNull(line.SelectionBrush);
            Assert.NotNull(line.CaretBrush);
            Assert.NotNull(line.CompositionBrush);
            Assert.NotNull(line.LinkBrush);
            Assert.NotNull(line.CodeBackgroundBrush);
            Assert.NotNull(line.CodeForegroundBrush);
            Assert.Equal(13.6d, line.CodeFontSize);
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
        overrides.Add("UnieditorBodyLineHeight", 32d);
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
            Assert.Equal(32d, line.LineHeight);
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

    [AvaloniaFact]
    public void ThemeProvidesFileMediaTokensForLightAndDark()
    {
        var theme = new UnieditorTheme();

        AssertBrush(theme, "UnieditorFileUploadBackgroundBrush", "#FFF7F7F5", "#FF232322");
        AssertBrush(theme, "UnieditorFileUploadHoverBackgroundBrush", "#FFF1F1EF", "#FF2B2B2A");
        AssertBrush(theme, "UnieditorFileUploadBorderBrush", "#FFE3E2DF", "#FF3A3A38");
        AssertBrush(theme, "UnieditorFileUploadDragOverBackgroundBrush", "#142383E2", "#242383E2");
        AssertBrush(theme, "UnieditorFileUploadDragOverBorderBrush", "#FF2383E2", "#FF8AB4F8");
        AssertBrush(theme, "UnieditorFileUploadIconBackgroundBrush", "#FFEDECE9", "#FF2E2E2D");
        AssertBrush(theme, "UnieditorFileUploadIconForegroundBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorFileUploadTitleBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorFileUploadSubtitleBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorFileUploadBrowseBackgroundBrush", "#FF2383E2", "#FF2383E2");
        AssertBrush(theme, "UnieditorFileUploadBrowseHoverBackgroundBrush", "#FF1F74C9", "#FF3D95EE");
        AssertBrush(theme, "UnieditorFileUploadBrowseForegroundBrush", "#FFFFFFFF", "#FFFFFFFF");
        AssertBrush(theme, "UnieditorFileErrorBackgroundBrush", "#FFFDECEC", "#FF3A2323");
        AssertBrush(theme, "UnieditorFileErrorBorderBrush", "#FFF5C2C2", "#FF6B3232");
        AssertBrush(theme, "UnieditorFileErrorForegroundBrush", "#FFB42318", "#FFFF8A80");
        AssertBrush(theme, "UnieditorFileProgressTrackBrush", "#FFE6E5E3", "#FF383836");
        AssertBrush(theme, "UnieditorFileProgressFillBrush", "#FF2383E2", "#FF5C9EE6");
        AssertBrush(theme, "UnieditorMediaCardBackgroundBrush", "#FFF7F7F5", "#FF202020");
        AssertBrush(theme, "UnieditorMediaCardBorderBrush", "#FFE6E5E3", "#FF383836");
        AssertBrush(theme, "UnieditorMediaCardHoverBorderBrush", "#FFD4D3CF", "#FF4A4947");
        AssertBrush(theme, "UnieditorMediaCardDragOverBorderBrush", "#FF2383E2", "#FF8AB4F8");
        AssertBrush(theme, "UnieditorMediaToolbarBackgroundBrush", "#FFFFFFFF", "#FF2B2B2A");
        AssertBrush(theme, "UnieditorMediaToolbarBorderBrush", "#FFE6E5E3", "#FF3A3A38");
        AssertBrush(theme, "UnieditorMediaToolbarForegroundBrush", "#FF5F5D58", "#FFF0EFED");
        AssertBrush(theme, "UnieditorMediaToolbarHoverBackgroundBrush", "#0F37352F", "#14FFFFFF");
        AssertBrush(theme, "UnieditorMediaIconTileBackgroundBrush", "#FFEDECE9", "#FF2E2E2D");
        AssertBrush(theme, "UnieditorMediaIconTileForegroundBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorMediaMetaTextBrush", "#FF7D7A75", "#FFADA9A3");
        AssertBrush(theme, "UnieditorMediaTitleBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorPdfPreviewSurroundBrush", "#FFF1F1EF", "#FF191919");
        AssertBrush(theme, "UnieditorPdfPageBackgroundBrush", "#FFFFFFFF", "#FFFFFFFF");
        AssertBrush(theme, "UnieditorPdfPageBorderBrush", "#FFE3E2DF", "#FF3A3A38");
        AssertBrush(theme, "UnieditorVideoSurfaceBrush", "#FF101010", "#FF101010");
        AssertBrush(theme, "UnieditorVideoOverlayBackgroundBrush", "#CC1F1F1E", "#CC1F1F1E");
        AssertBrush(theme, "UnieditorVideoForegroundBrush", "#FFFFFFFF", "#FFFFFFFF");
        AssertBrush(theme, "UnieditorVideoMutedForegroundBrush", "#FFD0CECB", "#FFD0CECB");
        AssertBrush(theme, "UnieditorVideoButtonHoverBackgroundBrush", "#33FFFFFF", "#33FFFFFF");
        AssertBrush(theme, "UnieditorVideoBigPlayBackgroundBrush", "#CC1F1F1E", "#CC1F1F1E");
        AssertBrush(theme, "UnieditorVideoBigPlayForegroundBrush", "#FFFFFFFF", "#FFFFFFFF");
        AssertBrush(theme, "UnieditorVideoSliderTrackBrush", "#66FFFFFF", "#66FFFFFF");
        AssertBrush(theme, "UnieditorVideoSliderFillBrush", "#FFFFFFFF", "#FFFFFFFF");
        AssertBrush(theme, "UnieditorVideoSliderThumbBrush", "#FFFFFFFF", "#FFFFFFFF");
        AssertBrush(theme, "UnieditorFileSkeletonBackgroundBrush", "#FFEDECE9", "#FF262625");
        AssertBrush(theme, "UnieditorFileDropOverlayBackgroundBrush", "#F2FFFFFF", "#F2191919");
        AssertBrush(theme, "UnieditorFileDropOverlayBorderBrush", "#FF2383E2", "#FF8AB4F8");
        AssertBrush(theme, "UnieditorFileDropOverlayForegroundBrush", "#FF2C2C2B", "#FFF0EFED");
        AssertBrush(theme, "UnieditorFileDropOverlayMutedBrush", "#FF7D7A75", "#FFADA9A3");

        AssertDouble(theme, "UnieditorFileUploadMinHeight", 68d);
        AssertThickness(theme, "UnieditorFileUploadPadding", new Thickness(12));
        AssertCornerRadius(theme, "UnieditorFileUploadCornerRadius", new CornerRadius(10));
        AssertDouble(theme, "UnieditorFileUploadIconTileSize", 38d);
        AssertDouble(theme, "UnieditorFileUploadTitleFontSize", 14d);
        AssertThickness(theme, "UnieditorFileAttachmentPadding", new Thickness(10));
        AssertThickness(theme, "UnieditorMediaCardPadding", new Thickness(8));
        AssertDouble(theme, "UnieditorImagePreviewMaxHeight", 520d);
        AssertDouble(theme, "UnieditorVideoBigPlaySize", 54d);
        AssertCornerRadius(theme, "UnieditorVideoBigPlayCornerRadius", new CornerRadius(27));
        AssertDouble(theme, "UnieditorVideoControlsHeight", 42d);
        AssertThickness(theme, "UnieditorPdfPreviewPadding", new Thickness(14));
    }

    [AvaloniaFact]
    public void BundledInterFontResolvesForNotionWeights()
    {
        var theme = new UnieditorTheme();
        var family = Assert.IsType<FontFamily>(Require(theme, "UnieditorFontFamily", ThemeVariant.Default));
        foreach (var weight in new[] { FontWeight.Normal, FontWeight.Medium, FontWeight.SemiBold, FontWeight.Bold })
        {
            var typeface = new Typeface(family, FontStyle.Normal, weight);
            Assert.True(
                FontManager.Current.TryGetGlyphTypeface(typeface, out var glyph),
                $"Inter {weight} did not resolve from '{family.Name}'.");
            Assert.StartsWith("Inter", glyph.FamilyName);
            Assert.Equal(weight, glyph.Weight);
        }

        Assert.True(
            FontManager.Current.TryGetGlyphTypeface(
                new Typeface(family, FontStyle.Italic, FontWeight.Normal),
                out var italic));
        Assert.StartsWith("Inter", italic.FamilyName);
        Assert.Equal(FontStyle.Italic, italic.Style);
    }

    private static object Require(UnieditorTheme theme, string key, ThemeVariant variant)
    {
        Assert.True(theme.TryGetResource(key, variant, out var value), $"Missing theme resource '{key}' for {variant}.");
        Assert.NotNull(value);
        return value;
    }

    private static void AssertBrush(UnieditorTheme theme, string key, string expectedLight, string expectedDark)
    {
        var lightBrush = Assert.IsAssignableFrom<ISolidColorBrush>(Require(theme, key, ThemeVariant.Light));
        var darkBrush = Assert.IsAssignableFrom<ISolidColorBrush>(Require(theme, key, ThemeVariant.Dark));
        var defaultBrush = Assert.IsAssignableFrom<ISolidColorBrush>(Require(theme, key, ThemeVariant.Default));
        Assert.Equal(Color.Parse(expectedLight), lightBrush.Color);
        Assert.Equal(Color.Parse(expectedDark), darkBrush.Color);
        Assert.Equal(lightBrush.Color, defaultBrush.Color);
    }

    private static void AssertThemeColor(UnieditorTheme theme, string key, string expectedLight, string expectedDark)
    {
        var light = Assert.IsType<Color>(Require(theme, key, ThemeVariant.Light));
        var dark = Assert.IsType<Color>(Require(theme, key, ThemeVariant.Dark));
        var fallback = Assert.IsType<Color>(Require(theme, key, ThemeVariant.Default));
        Assert.Equal(Color.Parse(expectedLight), light);
        Assert.Equal(Color.Parse(expectedDark), dark);
        Assert.Equal(light, fallback);
    }

    private static void AssertCoverBrush(UnieditorTheme theme)
    {
        var light = Assert.IsType<LinearGradientBrush>(Require(theme, "UnieditorPageCoverBrush", ThemeVariant.Light));
        var dark = Assert.IsType<LinearGradientBrush>(Require(theme, "UnieditorPageCoverBrush", ThemeVariant.Dark));
        var fallback = Assert.IsType<LinearGradientBrush>(Require(theme, "UnieditorPageCoverBrush", ThemeVariant.Default));
        Assert.Equal(
            new[] { Color.Parse("#FFE8E3FF"), Color.Parse("#FFD7E2FF"), Color.Parse("#FFC9E8F5") },
            light.GradientStops.Select(stop => stop.Color).ToArray());
        Assert.Equal(light.GradientStops.Select(stop => stop.Color), fallback.GradientStops.Select(stop => stop.Color));
        Assert.Equal(
            new[] { Color.Parse("#FF322E52"), Color.Parse("#FF25324D"), Color.Parse("#FF1F3B44") },
            dark.GradientStops.Select(stop => stop.Color).ToArray());
    }

    private static void AssertShadow(UnieditorTheme theme, string key)
    {
        var light = Assert.IsType<BoxShadows>(Require(theme, key, ThemeVariant.Light));
        var dark = Assert.IsType<BoxShadows>(Require(theme, key, ThemeVariant.Dark));
        var fallback = Assert.IsType<BoxShadows>(Require(theme, key, ThemeVariant.Default));
        Assert.NotEqual(light, dark);
        Assert.Equal(light, fallback);
        Assert.True(light.Count > 0);
        Assert.True(dark.Count > 0);
    }

    private static void AssertDouble(UnieditorTheme theme, string key, double expected)
    {
        Assert.Equal(expected, Assert.IsType<double>(Require(theme, key, ThemeVariant.Default)));
    }

    private static void AssertWeight(UnieditorTheme theme, string key, FontWeight expected)
    {
        Assert.Equal(expected, Assert.IsType<FontWeight>(Require(theme, key, ThemeVariant.Default)));
    }

    private static void AssertThickness(UnieditorTheme theme, string key, Thickness expected)
    {
        Assert.Equal(expected, Assert.IsType<Thickness>(Require(theme, key, ThemeVariant.Default)));
    }

    private static void AssertCornerRadius(UnieditorTheme theme, string key, CornerRadius expected)
    {
        Assert.Equal(expected, Assert.IsType<CornerRadius>(Require(theme, key, ThemeVariant.Default)));
    }
}
