using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class TooltipHintTests
{
    private static Color ColorOf(IBrush? brush)
    {
        return Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
    }

    [AvaloniaFact]
    public void GutterHintsUseTwoLinesAndPlatformMenuShortcut()
    {
        var plus = TooltipHint.CreateGutterPlus();
        var drag = TooltipHint.CreateGutterDragHandle();

        Assert.Equal("Click to add below", plus.Primary);
        Assert.Equal("Alt-click to add a block above", plus.Secondary);
        Assert.Equal("Drag to move", drag.Primary);
        Assert.Equal(OperatingSystem.IsMacOS() ? "Cmd+/" : "Ctrl+/", TooltipHint.MenuShortcutLabel);
        Assert.Equal($"Click or {TooltipHint.MenuShortcutLabel} to open menu", drag.Secondary);
        Assert.Equal("Click to add below. Alt-click to add a block above", TooltipHint.AccessibleNameOf(plus));
        Assert.Equal(
            $"Drag to move. Click or {TooltipHint.MenuShortcutLabel} to open menu",
            TooltipHint.AccessibleNameOf(drag));
    }

    [AvaloniaFact]
    public void SharedTooltipStyleRendersDarkTwoLineBubbleInLightTheme()
    {
        var hint = TooltipHint.CreateGutterPlus();
        var tooltip = new ToolTip { Content = hint };
        var window = new Window
        {
            Width = 400,
            Height = 200,
            RequestedThemeVariant = ThemeVariant.Light,
            Content = tooltip,
        };
        TestThemeSupport.ApplyTheme(window);
        window.Show();
        try
        {
            window.UpdateLayout();

            Assert.Equal(Color.Parse("#FF2C2C2B"), ColorOf(tooltip.Background));
            Assert.Equal(Color.Parse("#FF363636"), ColorOf(tooltip.BorderBrush));
            Assert.Equal(Color.Parse("#FFF0EFED"), ColorOf(tooltip.Foreground));
            Assert.Equal(new Thickness(1), tooltip.BorderThickness);
            Assert.Equal(new CornerRadius(6), tooltip.CornerRadius);
            Assert.Equal(new Thickness(10, 8), tooltip.Padding);
            Assert.Equal(12d, tooltip.FontSize);
            Assert.False(tooltip.Focusable);
            Assert.Null(tooltip.Transitions);
            Assert.Equal(1d, tooltip.Opacity);

            var surface = Assert.Single(
                tooltip.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_TooltipSurface");
            Assert.Equal(Color.Parse("#FF2C2C2B"), ColorOf(surface.Background));
            Assert.Equal(Color.Parse("#FF363636"), ColorOf(surface.BorderBrush));
            Assert.Equal(new Thickness(1), surface.BorderThickness);
            Assert.Equal(new CornerRadius(6), surface.CornerRadius);
            Assert.Equal(new Thickness(10, 8), surface.Padding);
            Assert.NotEqual(default, surface.BoxShadow);

            var lines = tooltip.GetVisualDescendants().OfType<TextBlock>().ToList();
            Assert.Equal(2, lines.Count);
            Assert.Equal("Click to add below", lines[0].Text);
            Assert.Equal("Alt-click to add a block above", lines[1].Text);
            Assert.All(lines, line =>
            {
                Assert.Equal(Color.Parse("#FFF0EFED"), ColorOf(line.Foreground));
                Assert.Equal(12d, line.FontSize);
                Assert.Equal(16d, line.LineHeight);
                Assert.Equal(TextAlignment.Center, line.TextAlignment);
                Assert.Equal(HorizontalAlignment.Center, line.HorizontalAlignment);
            });
            var layout = Assert.IsType<StackPanel>(lines[0].Parent);
            Assert.Equal(Orientation.Vertical, layout.Orientation);
            Assert.Equal(2d, layout.Spacing);
            window.CaptureRenderedFrame()?.Dispose();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SharedTooltipStyleAlsoStylesSingleLineStringContent()
    {
        var tooltip = new ToolTip { Content = "Edit equation" };
        var window = new Window
        {
            Width = 300,
            Height = 160,
            RequestedThemeVariant = ThemeVariant.Dark,
            Content = tooltip,
        };
        TestThemeSupport.ApplyTheme(window);
        window.Show();
        try
        {
            window.UpdateLayout();
            Assert.Equal(Color.Parse("#FF2C2C2B"), ColorOf(tooltip.Background));
            Assert.Equal(Color.Parse("#FFF0EFED"), ColorOf(tooltip.Foreground));
            var text = Assert.Single(tooltip.GetVisualDescendants().OfType<TextBlock>());
            Assert.Equal("Edit equation", text.Text);
            Assert.Equal(Color.Parse("#FFF0EFED"), ColorOf(text.Foreground));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void OpeningGutterTooltipDoesNotStealFocusOrDismissOverlays()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "bravo"));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, 920, 600);
        try
        {
            window.UpdateLayout();
            InputTestSupport.FocusSurface(view.Surface);
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            BlockOverlayTestSupport.HoverBlock(window, view, block);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(PlacementMode.Bottom, ToolTip.GetPlacement(view.GutterPlusButton));
            Assert.Equal(6d, ToolTip.GetVerticalOffset(view.GutterPlusButton));
            Assert.Equal(0d, ToolTip.GetHorizontalOffset(view.GutterPlusButton));

            ToolTip.SetIsOpen(view.GutterPlusButton, true);
            window.UpdateLayout();

            Assert.True(ToolTip.GetIsOpen(view.GutterPlusButton));
            Assert.True(view.Surface.IsFocused);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);
            window.CaptureRenderedFrame()?.Dispose();

            ToolTip.SetIsOpen(view.GutterPlusButton, false);
            window.UpdateLayout();
            Assert.False(ToolTip.GetIsOpen(view.GutterPlusButton));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
