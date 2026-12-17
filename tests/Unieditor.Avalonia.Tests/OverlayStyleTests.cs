using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Unieditor.Avalonia.Controls;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class OverlayStyleTests
{
    private sealed class OverlayElements
    {
        public required Border Surface { get; init; }
        public required Border MenuSurface { get; init; }
        public required Button Row { get; init; }
        public required Border IconTile { get; init; }
        public required Icon MenuIcon { get; init; }
        public required TextBlock Label { get; init; }
        public required TextBlock Description { get; init; }
        public required TextBlock SectionHeader { get; init; }
        public required TextBlock Shortcut { get; init; }
        public required Button IconButton { get; init; }
        public required Button ActiveIconButton { get; init; }
        public required Button DisabledIconButton { get; init; }
        public required Button DisabledRow { get; init; }
        public required Border Footer { get; init; }
        public required TextBlock FooterText { get; init; }
        public required Border Gutter { get; init; }
        public required Icon GutterIcon { get; init; }
    }

    private static T WithClass<T>(T control, params string[] classes)
        where T : Control
    {
        foreach (var className in classes)
        {
            control.Classes.Add(className);
        }

        return control;
    }

    private static (Window Window, OverlayElements Elements) ShowOverlay(ResourceDictionary? overrides = null)
    {
        var label = WithClass(new TextBlock { Text = "Turn into" }, "menu-label");
        var description = WithClass(new TextBlock { Text = "Change block type." }, "menu-description");
        var sectionHeader = WithClass(new TextBlock { Text = "Text" }, "menu-section-header");
        var shortcut = WithClass(new TextBlock { Text = "Ctrl+D" }, "menu-shortcut");

        var menuIcon = WithClass(new Icon { IconKey = "plus" }, "menu-icon");
        var iconTile = WithClass(new Border { Child = menuIcon }, "menu-icon-tile");

        var surfaceContent = new StackPanel { Spacing = 4 };
        surfaceContent.Children.Add(iconTile);
        surfaceContent.Children.Add(label);
        surfaceContent.Children.Add(description);
        surfaceContent.Children.Add(sectionHeader);
        surfaceContent.Children.Add(shortcut);

        var surface = WithClass(new Border { Child = surfaceContent, Width = 280 }, "overlay-surface");
        var menuSurface = WithClass(new Border { Width = 280, Height = 30 }, "menu-surface");

        var row = WithClass(new Button { Content = "Duplicate" }, "menu-row");
        var disabledRow = WithClass(new Button { Content = "Disabled action", IsEnabled = false }, "menu-row");
        var iconButton = WithClass(
            new Button { Content = WithClass(new Icon { IconKey = "bold" }, "menu-icon") },
            "icon-button");
        var activeIconButton = WithClass(
            new Button { Content = WithClass(new Icon { IconKey = "italic" }, "menu-icon") },
            "icon-button",
            "active");
        var disabledIconButton = WithClass(
            new Button { Content = new Icon { IconKey = "underline" }, IsEnabled = false },
            "icon-button");

        var footerText = WithClass(new TextBlock { Text = "5 words, 34 characters" }, "menu-shortcut");
        var footer = WithClass(new Border { Child = footerText }, "overlay-footer");

        var gutterIcon = WithClass(new Icon { IconKey = "drag-handle" }, "menu-icon");
        var gutter = WithClass(new Border { Child = gutterIcon }, "gutter-button");

        var root = new StackPanel { Spacing = 8 };
        root.Children.Add(surface);
        root.Children.Add(menuSurface);
        root.Children.Add(row);
        root.Children.Add(disabledRow);
        root.Children.Add(iconButton);
        root.Children.Add(activeIconButton);
        root.Children.Add(disabledIconButton);
        root.Children.Add(footer);
        root.Children.Add(gutter);

        var window = new Window
        {
            Width = 420,
            Height = 640,
            RequestedThemeVariant = ThemeVariant.Light,
            Content = new Border
            {
                Background = Brushes.White,
                Padding = new Thickness(12),
                Child = root,
            },
        };
        TestThemeSupport.ApplyTheme(window, overrides);
        window.Show();
        window.UpdateLayout();
        return (window, new OverlayElements
        {
            Surface = surface,
            MenuSurface = menuSurface,
            Row = row,
            IconTile = iconTile,
            MenuIcon = menuIcon,
            Label = label,
            Description = description,
            SectionHeader = sectionHeader,
            Shortcut = shortcut,
            IconButton = iconButton,
            ActiveIconButton = activeIconButton,
            DisabledIconButton = disabledIconButton,
            DisabledRow = disabledRow,
            Footer = footer,
            FooterText = footerText,
            Gutter = gutter,
            GutterIcon = gutterIcon,
        });
    }

    private static Color ColorOf(IBrush? brush)
    {
        return Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
    }

    [AvaloniaFact]
    public void OverlayStylesUseFallbackTokensWithoutExplicitOverrides()
    {
        var (window, elements) = ShowOverlay();
        try
        {
            Assert.Equal(new CornerRadius(10), elements.Surface.CornerRadius);
            Assert.Equal(new Thickness(1), elements.Surface.BorderThickness);
            Assert.NotEqual(default, elements.Surface.BoxShadow);
            Assert.NotNull(elements.Surface.Background);
            Assert.NotNull(elements.Surface.BorderBrush);
            Assert.Equal(new CornerRadius(10), elements.MenuSurface.CornerRadius);
            Assert.Equal(32d, elements.Row.Height);
            Assert.Equal(32d, elements.Row.Bounds.Height);
            Assert.Equal(new CornerRadius(6), elements.Row.CornerRadius);
            Assert.Equal(20d, elements.IconTile.Width);
            Assert.Equal(20d, elements.IconTile.Height);
            Assert.Equal(new CornerRadius(4), elements.IconTile.CornerRadius);
            Assert.NotNull(elements.IconTile.Background);
            Assert.Equal(0, ColorOf(elements.IconTile.Background).A);
            Assert.Equal(Color.Parse("#FF5F5D58"), ColorOf(elements.MenuIcon.Foreground));
            Assert.Equal(20d, elements.MenuIcon.Size);
            Assert.Equal("plus", elements.MenuIcon.ResolvedLucideIconName);
            Assert.NotNull(elements.MenuIcon.ResolvedGeometry);
            Assert.Equal("grip-vertical", elements.GutterIcon.ResolvedLucideIconName);
            Assert.NotNull(elements.GutterIcon.ResolvedGeometry);
            Assert.Equal(14d, elements.Label.FontSize);
            Assert.Equal(12d, elements.Description.FontSize);
            Assert.Equal(12d, elements.SectionHeader.FontSize);
            Assert.Equal(FontWeight.Medium, elements.SectionHeader.FontWeight);
            Assert.Equal(12d, elements.Shortcut.FontSize);
            Assert.Equal(28d, elements.IconButton.Width);
            Assert.Equal(28d, elements.IconButton.Height);
            Assert.Equal(28d, elements.IconButton.Bounds.Width);
            Assert.Equal(28d, elements.IconButton.Bounds.Height);
            Assert.Equal(42d, elements.Footer.MinHeight);
            Assert.True(elements.Footer.Bounds.Height >= 42d);
            Assert.Equal(new Thickness(0, 1, 0, 0), elements.Footer.BorderThickness);
            Assert.Equal(12d, elements.FooterText.FontSize);
            Assert.Equal(24d, elements.Gutter.Width);
            Assert.Equal(24d, elements.Gutter.Height);
            Assert.Equal(24d, elements.Gutter.Bounds.Width);
            Assert.Equal(24d, elements.Gutter.Bounds.Height);
            Assert.Equal(new CornerRadius(6), elements.Gutter.CornerRadius);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void OverlayStylesReadAllTokensFromOverrides()
    {
        var surfaceColor = Color.Parse("#FF102030");
        var borderColor = Color.Parse("#FF405060");
        var textColor = Color.Parse("#FF111213");
        var mutedColor = Color.Parse("#FF707172");
        var hoverColor = Color.Parse("#FF202122");
        var selectedColor = Color.Parse("#FF303132");
        var iconBackgroundColor = Color.Parse("#FF404142");
        var iconColor = Color.Parse("#FF515253");
        var footerColor = Color.Parse("#FF505152");
        var sectionHeaderColor = Color.Parse("#FF606162");
        var rowBackgroundColor = Color.Parse("#00000000");
        var destructiveColor = Color.Parse("#FFEE2222");
        var accentColor = Color.Parse("#FF00AA00");
        var shadow = BoxShadows.Parse("0 2 4 1 #FF010203");

        var overrides = new ResourceDictionary
        {
            ["UnieditorOverlaySurfaceBrush"] = new SolidColorBrush(surfaceColor),
            ["UnieditorOverlayBorderBrush"] = new SolidColorBrush(borderColor),
            ["UnieditorOverlayShadow"] = shadow,
            ["UnieditorOverlayTextBrush"] = new SolidColorBrush(textColor),
            ["UnieditorOverlayMutedTextBrush"] = new SolidColorBrush(mutedColor),
            ["UnieditorOverlayHoverBrush"] = new SolidColorBrush(hoverColor),
            ["UnieditorOverlaySelectedBrush"] = new SolidColorBrush(selectedColor),
            ["UnieditorOverlayIconBackgroundBrush"] = new SolidColorBrush(iconBackgroundColor),
            ["UnieditorOverlayIconBrush"] = new SolidColorBrush(iconColor),
            ["UnieditorOverlayFooterTextBrush"] = new SolidColorBrush(footerColor),
            ["UnieditorOverlaySectionHeaderBrush"] = new SolidColorBrush(sectionHeaderColor),
            ["UnieditorOverlayRowBackgroundBrush"] = new SolidColorBrush(rowBackgroundColor),
            ["UnieditorOverlayDestructiveBrush"] = new SolidColorBrush(destructiveColor),
            ["UnieditorAccentBrush"] = new SolidColorBrush(accentColor),
            ["UnieditorOverlayRadius"] = new CornerRadius(13),
            ["UnieditorOverlayBorderThickness"] = new Thickness(2),
            ["UnieditorOverlaySurfacePadding"] = new Thickness(7),
            ["UnieditorOverlayRowHeight"] = 36d,
            ["UnieditorOverlayRowCornerRadius"] = new CornerRadius(8),
            ["UnieditorOverlayRowPadding"] = new Thickness(9, 1),
            ["UnieditorOverlayRowGap"] = 11d,
            ["UnieditorOverlayIconSize"] = 21d,
            ["UnieditorOverlayIconTileSize"] = 22d,
            ["UnieditorOverlayIconTileCornerRadius"] = new CornerRadius(5),
            ["UnieditorOverlayHintFontSize"] = 13d,
            ["UnieditorOverlaySectionHeaderFontWeight"] = FontWeight.SemiBold,
            ["UnieditorOverlayFooterMinHeight"] = 48d,
            ["UnieditorOverlayFooterBorderThickness"] = new Thickness(0, 2, 0, 0),
            ["UnieditorOverlayFooterPadding"] = new Thickness(13, 0),
            ["UnieditorOverlayIconButtonSize"] = 30d,
            ["UnieditorOverlayIconButtonCornerRadius"] = new CornerRadius(7),
            ["UnieditorOverlayIconButtonPadding"] = new Thickness(1),
            ["UnieditorOverlayGutterButtonSize"] = 26d,
            ["UnieditorOverlayGutterCornerRadius"] = new CornerRadius(5),
            ["UnieditorOverlayDisabledOpacity"] = 0.4d,
        };

        var (window, elements) = ShowOverlay(overrides);
        try
        {
            Assert.Equal(surfaceColor, ColorOf(elements.Surface.Background));
            Assert.Equal(borderColor, ColorOf(elements.Surface.BorderBrush));
            Assert.Equal(new Thickness(2), elements.Surface.BorderThickness);
            Assert.Equal(new CornerRadius(13), elements.Surface.CornerRadius);
            Assert.Equal(new Thickness(7), elements.Surface.Padding);
            Assert.Equal(shadow, elements.Surface.BoxShadow);

            Assert.Equal(surfaceColor, ColorOf(elements.MenuSurface.Background));
            Assert.Equal(new CornerRadius(13), elements.MenuSurface.CornerRadius);

            Assert.Equal(rowBackgroundColor, ColorOf(elements.Row.Background));
            Assert.Equal(textColor, ColorOf(elements.Row.Foreground));
            Assert.Equal(new CornerRadius(8), elements.Row.CornerRadius);
            Assert.Equal(36d, elements.Row.Height);
            Assert.Equal(36d, elements.Row.Bounds.Height);
            Assert.Equal(new Thickness(9, 1), elements.Row.Padding);
            Assert.Equal(HorizontalAlignment.Stretch, elements.Row.HorizontalContentAlignment);
            Assert.Equal(14d, elements.Row.FontSize);

            Assert.Equal(22d, elements.IconTile.Width);
            Assert.Equal(22d, elements.IconTile.Height);
            Assert.Equal(22d, elements.IconTile.Bounds.Width);
            Assert.Equal(22d, elements.IconTile.Bounds.Height);
            Assert.Equal(new CornerRadius(5), elements.IconTile.CornerRadius);
            Assert.Equal(rowBackgroundColor, ColorOf(elements.IconTile.Background));
            Assert.Equal(iconColor, ColorOf(elements.MenuIcon.Foreground));
            Assert.Equal(21d, elements.MenuIcon.Size);
            Assert.Equal(21d, elements.MenuIcon.Bounds.Width);
            Assert.Equal(21d, elements.MenuIcon.Bounds.Height);
            Assert.Equal("plus", elements.MenuIcon.ResolvedLucideIconName);
            Assert.NotNull(elements.MenuIcon.ResolvedGeometry);

            Assert.Equal(textColor, ColorOf(elements.Label.Foreground));
            Assert.Equal(14d, elements.Label.FontSize);
            Assert.Equal(TextTrimming.CharacterEllipsis, elements.Label.TextTrimming);
            Assert.Equal(mutedColor, ColorOf(elements.Description.Foreground));
            Assert.Equal(13d, elements.Description.FontSize);
            Assert.Equal(TextWrapping.Wrap, elements.Description.TextWrapping);
            Assert.Equal(sectionHeaderColor, ColorOf(elements.SectionHeader.Foreground));
            Assert.Equal(13d, elements.SectionHeader.FontSize);
            Assert.Equal(FontWeight.SemiBold, elements.SectionHeader.FontWeight);
            Assert.Equal(mutedColor, ColorOf(elements.Shortcut.Foreground));
            Assert.Equal(13d, elements.Shortcut.FontSize);
            Assert.Equal(HorizontalAlignment.Right, elements.Shortcut.HorizontalAlignment);
            Assert.Equal(TextAlignment.Right, elements.Shortcut.TextAlignment);

            Assert.Equal(30d, elements.IconButton.Width);
            Assert.Equal(30d, elements.IconButton.Height);
            Assert.Equal(30d, elements.IconButton.Bounds.Width);
            Assert.Equal(30d, elements.IconButton.Bounds.Height);
            Assert.Equal(new CornerRadius(7), elements.IconButton.CornerRadius);
            Assert.Equal(rowBackgroundColor, ColorOf(elements.IconButton.Background));
            Assert.Equal(textColor, ColorOf(elements.IconButton.Foreground));
            Assert.Equal(new Thickness(1), elements.IconButton.Padding);

            Assert.Equal(selectedColor, ColorOf(elements.ActiveIconButton.Background));
            Assert.Equal(accentColor, ColorOf(elements.ActiveIconButton.Foreground));

            Assert.Equal(0.4d, elements.DisabledIconButton.Opacity);
            Assert.Equal(mutedColor, ColorOf(elements.DisabledIconButton.Foreground));
            Assert.Equal(0.4d, elements.DisabledRow.Opacity);
            Assert.Equal(mutedColor, ColorOf(elements.DisabledRow.Foreground));

            Assert.Equal(48d, elements.Footer.MinHeight);
            Assert.True(elements.Footer.Bounds.Height >= 48d);
            Assert.Equal(new Thickness(0, 2, 0, 0), elements.Footer.BorderThickness);
            Assert.Equal(borderColor, ColorOf(elements.Footer.BorderBrush));
            Assert.Equal(new Thickness(13, 0), elements.Footer.Padding);
            Assert.Equal(footerColor, ColorOf(elements.FooterText.Foreground));
            Assert.Equal(13d, elements.FooterText.FontSize);

            Assert.Equal(26d, elements.Gutter.Width);
            Assert.Equal(26d, elements.Gutter.Height);
            Assert.Equal(26d, elements.Gutter.Bounds.Width);
            Assert.Equal(26d, elements.Gutter.Bounds.Height);
            Assert.Equal(new CornerRadius(5), elements.Gutter.CornerRadius);
            Assert.Equal(rowBackgroundColor, ColorOf(elements.Gutter.Background));
            Assert.Equal(textColor, ColorOf(elements.GutterIcon.Foreground));
            Assert.Equal("grip-vertical", elements.GutterIcon.ResolvedLucideIconName);
            Assert.NotNull(elements.GutterIcon.ResolvedGeometry);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void OverlayRowStatesResolveSelectedDestructiveAndHoverTokens()
    {
        var hoverColor = Color.Parse("#FF123456");
        var selectedColor = Color.Parse("#FF654321");
        var destructiveColor = Color.Parse("#FFEE0011");
        var overrides = new ResourceDictionary
        {
            ["UnieditorOverlayHoverBrush"] = new SolidColorBrush(hoverColor),
            ["UnieditorOverlaySelectedBrush"] = new SolidColorBrush(selectedColor),
            ["UnieditorOverlayDestructiveBrush"] = new SolidColorBrush(destructiveColor),
        };
        var (window, elements) = ShowOverlay(overrides);
        try
        {
            elements.Row.Classes.Add("selected");
            elements.Row.Classes.Add("destructive");
            window.UpdateLayout();
            Assert.Equal(selectedColor, ColorOf(elements.Row.Background));
            Assert.Equal(destructiveColor, ColorOf(elements.Row.Foreground));

            var point = elements.Row.TranslatePoint(
                new Point(elements.Row.Bounds.Width / 2d, elements.Row.Bounds.Height / 2d),
                window);
            Assert.NotNull(point);
            window.MouseMove(point.Value, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.Equal(selectedColor, ColorOf(elements.Row.Background));

            elements.Row.Classes.Remove("selected");
            window.UpdateLayout();
            Assert.Equal(hoverColor, ColorOf(elements.Row.Background));

            window.MouseMove(new Point(1, 1), RawInputModifiers.None);
            window.UpdateLayout();
            Assert.NotEqual(hoverColor, ColorOf(elements.Row.Background));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void RuntimeTokenOverridesPropagateToExistingOverlayControls()
    {
        var (window, elements) = ShowOverlay();
        try
        {
            var newSurface = new SolidColorBrush(Color.Parse("#FFABCDEF"));
            var newText = new SolidColorBrush(Color.Parse("#FF112233"));
            var updated = new ResourceDictionary
            {
                ["UnieditorOverlaySurfaceBrush"] = newSurface,
                ["UnieditorOverlayTextBrush"] = newText,
                ["UnieditorOverlayRadius"] = new CornerRadius(14),
                ["UnieditorOverlayRowHeight"] = 40d,
                ["UnieditorOverlayIconSize"] = 22d,
                ["UnieditorOverlayFooterMinHeight"] = 52d,
                ["UnieditorOverlayIconButtonSize"] = 32d,
                ["UnieditorOverlayGutterButtonSize"] = 28d,
            };
            window.Resources.MergedDictionaries.Add(updated);
            window.UpdateLayout();

            Assert.Equal(Color.Parse("#FFABCDEF"), ColorOf(elements.Surface.Background));
            Assert.Equal(Color.Parse("#FF112233"), ColorOf(elements.Label.Foreground));
            Assert.Equal(new CornerRadius(14), elements.Surface.CornerRadius);
            Assert.Equal(40d, elements.Row.Height);
            Assert.Equal(40d, elements.Row.Bounds.Height);
            Assert.Equal(22d, elements.MenuIcon.Size);
            Assert.Equal(52d, elements.Footer.MinHeight);
            Assert.True(elements.Footer.Bounds.Height >= 52d);
            Assert.Equal(32d, elements.IconButton.Width);
            Assert.Equal(32d, elements.IconButton.Bounds.Width);
            Assert.Equal(28d, elements.Gutter.Width);
            Assert.Equal(28d, elements.Gutter.Bounds.Width);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void OverlaySurfaceAndControlsRenderFrame()
    {
        var (window, elements) = ShowOverlay();
        try
        {
            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            try
            {
                Assert.True(frame.PixelSize.Width > 0);
                Assert.True(frame.PixelSize.Height > 0);
            }
            finally
            {
                frame.Dispose();
            }

            Assert.Equal("plus", elements.MenuIcon.ResolvedLucideIconName);
            Assert.NotNull(elements.MenuIcon.ResolvedGeometry);
            Assert.Equal("grip-vertical", elements.GutterIcon.ResolvedLucideIconName);
            Assert.NotNull(elements.GutterIcon.ResolvedGeometry);
        }
        finally
        {
            window.Close();
        }
    }
}
