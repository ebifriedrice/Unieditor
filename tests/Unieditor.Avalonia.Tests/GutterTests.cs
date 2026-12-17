using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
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

public sealed class GutterTests
{
    private static (Window Window, UnieditorView View, EditorViewModel Editor) ShowView(
        string[]? lines = null,
        double width = 800,
        double height = 600,
        ResourceDictionary? overrides = null,
        Func<DateTime>? clock = null)
    {
        lines ??= ["alpha", "bravo", "charlie", "delta"];
        var nodes = new Node[lines.Length];
        for (var i = 0; i < lines.Length; i++)
        {
            nodes[i] = BlockTestSupport.TextBlock(BlockTypes.Paragraph, lines[i]);
        }

        var document = BlockTestSupport.Page(nodes);
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, width, height, overrides);
        window.UpdateLayout();
        InputTestSupport.FocusSurface(view.Surface);
        return (window, view, editor);
    }

    private static Rect BlockRectInView(UnieditorView view, BlockViewModel block)
    {
        Assert.True(view.Surface.TryGetBlockBounds(block, out var inSurface));
        var topLeft = view.Surface.TranslatePoint(inSurface.TopLeft, view);
        var bottomRight = view.Surface.TranslatePoint(inSurface.BottomRight, view);
        Assert.NotNull(topLeft);
        Assert.NotNull(bottomRight);
        return new Rect(
            Math.Min(topLeft.Value.X, bottomRight.Value.X),
            Math.Min(topLeft.Value.Y, bottomRight.Value.Y),
            Math.Abs(bottomRight.Value.X - topLeft.Value.X),
            Math.Abs(bottomRight.Value.Y - topLeft.Value.Y));
    }

    private static Rect ControlRectInView(UnieditorView view, Control control)
    {
        var topLeft = control.TranslatePoint(default, view);
        var bottomRight = control.TranslatePoint(
            new Point(control.Bounds.Width, control.Bounds.Height),
            view);
        Assert.NotNull(topLeft);
        Assert.NotNull(bottomRight);
        return new Rect(
            Math.Min(topLeft.Value.X, bottomRight.Value.X),
            Math.Min(topLeft.Value.Y, bottomRight.Value.Y),
            Math.Abs(bottomRight.Value.X - topLeft.Value.X),
            Math.Abs(bottomRight.Value.Y - topLeft.Value.Y));
    }

    private static Point WindowPoint(UnieditorView view, Window window, Point pointInView)
    {
        var translated = view.TranslatePoint(pointInView, window);
        Assert.NotNull(translated);
        return translated!.Value;
    }

    private static void MoveMouse(Window window, UnieditorView view, Point pointInView)
    {
        window.MouseMove(WindowPoint(view, window, pointInView), RawInputModifiers.None);
        window.UpdateLayout();
    }

    private static Point BlockCenterInView(UnieditorView view, BlockViewModel block)
    {
        var rect = BlockRectInView(view, block);
        return new Point(rect.Left + Math.Min(120d, rect.Width / 2d), rect.Top + rect.Height / 2d);
    }

    [AvaloniaFact]
    public void HoveringBlockShowsGutterAlignedToBlockFirstLine()
    {
        var (window, view, editor) = ShowView();
        try
        {
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var blockRect = BlockRectInView(view, block);

            Assert.False(view.IsGutterVisible);
            MoveMouse(window, view, BlockCenterInView(view, block));

            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);
            Assert.True(view.GutterOverlay.IsVisible);
            Assert.True(view.GutterPanel.IsVisible);
            Assert.Contains("block-gutter", view.GutterPanel.Classes);
            Assert.True(view.GutterPlusButton.IsVisible);
            Assert.True(view.GutterDragHandle.IsVisible);

            var plusRect = ControlRectInView(view, view.GutterPlusButton);
            var dragRect = ControlRectInView(view, view.GutterDragHandle);
            Assert.Equal(24d, plusRect.Width, precision: 1);
            Assert.Equal(24d, plusRect.Height, precision: 1);
            Assert.Equal(24d, dragRect.Width, precision: 1);
            Assert.Equal(24d, dragRect.Height, precision: 1);
            Assert.Equal(blockRect.Left - 52d, plusRect.Left, precision: 1);
            Assert.Equal(blockRect.Left - 28d, dragRect.Left, precision: 1);
            Assert.InRange(Math.Abs(plusRect.Right - dragRect.Left), 0d, 0.5d);
            Assert.Equal(blockRect.Top + 8d, plusRect.Top, precision: 1);
            Assert.InRange(Math.Abs(plusRect.Top - dragRect.Top), 0d, 0.5d);

            var plusHint = Assert.IsType<TooltipHint>(ToolTip.GetTip(view.GutterPlusButton));
            Assert.Equal("Click to add below", plusHint.Primary);
            Assert.Equal("Alt-click to add a block above", plusHint.Secondary);
            var dragHint = Assert.IsType<TooltipHint>(ToolTip.GetTip(view.GutterDragHandle));
            Assert.Equal("Drag to move", dragHint.Primary);
            Assert.Equal(
                $"Click or {(OperatingSystem.IsMacOS() ? "Cmd+/" : "Ctrl+/")} to open menu",
                dragHint.Secondary);
            if (!OperatingSystem.IsMacOS())
            {
                Assert.Contains("Ctrl+/", dragHint.Secondary);
            }

            Assert.Equal(
                "Click to add below. Alt-click to add a block above",
                AutomationProperties.GetName(view.GutterPlusButton));
            Assert.Equal(
                "Drag to move. Click or " +
                    $"{(OperatingSystem.IsMacOS() ? "Cmd+/" : "Ctrl+/")} to open menu",
                AutomationProperties.GetName(view.GutterDragHandle));

            var plusIcon = Assert.IsType<Icon>(
                Assert.Single(view.GutterPlusButton.GetVisualDescendants().OfType<Icon>()));
            var dragIcon = Assert.IsType<Icon>(
                Assert.Single(view.GutterDragHandle.GetVisualDescendants().OfType<Icon>()));
            Assert.Equal("plus", plusIcon.IconKey);
            Assert.Equal("drag-handle", dragIcon.IconKey);
            Assert.Equal(16d, plusIcon.Size);
            Assert.Equal(16d, dragIcon.Size);
            Assert.NotNull(plusIcon.ResolvedGeometry);
            Assert.NotNull(dragIcon.ResolvedGeometry);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HoverMovesGutterBetweenBlocksAndStaysOverGutter()
    {
        var (window, view, editor) = ShowView();
        try
        {
            var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            MoveMouse(window, view, BlockCenterInView(view, first));
            var firstRect = BlockRectInView(view, first);
            Assert.Same(first, view.GutterBlock);
            var plusRect = ControlRectInView(view, view.GutterPlusButton);

            MoveMouse(window, view, BlockCenterInView(view, second));
            Assert.Same(second, view.GutterBlock);
            Assert.True(view.IsGutterVisible);
            var secondRect = BlockRectInView(view, second);
            Assert.NotEqual(firstRect.Top, secondRect.Top);
            Assert.Equal(secondRect.Left - 52d, ControlRectInView(view, view.GutterPlusButton).Left, precision: 1);
            Assert.Equal(secondRect.Top + 8d, ControlRectInView(view, view.GutterPlusButton).Top, precision: 1);

            MoveMouse(window, view, BlockCenterInView(view, second));
            Assert.Same(second, view.GutterBlock);
            var plusSecond = ControlRectInView(view, view.GutterPlusButton);
            MoveMouse(window, view, new Point(plusSecond.Center.X, plusSecond.Center.Y));
            Assert.True(view.IsGutterVisible);
            Assert.Same(second, view.GutterBlock);

            MoveMouse(window, view, new Point(view.Bounds.Width - 4d, view.Bounds.Height - 4d));
            Assert.False(view.IsGutterVisible);
            Assert.Null(view.GutterBlock);
            Assert.False(view.GutterOverlay.IsVisible);
            Assert.False(view.GutterPanel.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void GutterHidesWhenBlockScrollsOutAndWhenViewIsTooNarrow()
    {
        var lines = new string[40];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i}";
        }

        var (window, view, editor) = ShowView(lines, width: 800, height: 320);
        try
        {
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            MoveMouse(window, view, BlockCenterInView(view, block));
            Assert.Same(block, view.GutterBlock);
            Assert.True(view.IsGutterVisible);

            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            scrollViewer.Offset = new Vector(0, 900);
            window.UpdateLayout();

            Assert.False(view.IsGutterVisible);
            Assert.False(view.GutterOverlay.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }

        var (narrowWindow, narrowView, narrowEditor) = ShowView(
            ["alpha", "bravo"],
            width: 420,
            height: 600);
        try
        {
            var block = Assert.IsType<ParagraphBlockViewModel>(narrowEditor.Blocks[1]);
            MoveMouse(narrowWindow, narrowView, BlockCenterInView(narrowView, block));
            Assert.False(narrowView.IsGutterVisible);
            Assert.False(narrowView.GutterOverlay.IsVisible);
        }
        finally
        {
            narrowWindow.Close();
            narrowEditor.Dispose();
        }
    }

    [AvaloniaFact]
    public void GutterRepositionsOnScrollResizeAndThemeOverride()
    {
        var lines = new string[30];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i}";
        }

        var foreground = Color.Parse("#FF123456");
        var hover = Color.Parse("#FF654321");
        var overrides = new ResourceDictionary
        {
            ["UnieditorGutterForegroundBrush"] = new SolidColorBrush(foreground),
            ["UnieditorGutterHoverBackgroundBrush"] = new SolidColorBrush(hover),
            ["UnieditorGutterButtonSize"] = 26d,
            ["UnieditorGutterIconSize"] = 18d,
        };
        var (window, view, editor) = ShowView(lines, width: 800, height: 320, overrides: overrides);
        try
        {
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            MoveMouse(window, view, BlockCenterInView(view, block));
            Assert.True(view.IsGutterVisible);
            var plus = ControlRectInView(view, view.GutterPlusButton);
            Assert.Equal(26d, plus.Width, precision: 1);
            Assert.Equal(26d, plus.Height, precision: 1);
            var icon = Assert.Single(view.GutterPlusButton.GetVisualDescendants().OfType<Icon>());
            Assert.Equal(18d, icon.Size);
            Assert.Equal(foreground, Assert.IsAssignableFrom<ISolidColorBrush>(icon.Foreground).Color);
            Assert.Equal(
                foreground,
                Assert.IsAssignableFrom<ISolidColorBrush>(view.GutterPlusButton.Foreground).Color);
            var plusCenter = new Point(plus.Center.X, plus.Center.Y);
            MoveMouse(window, view, plusCenter);
            Assert.True(view.IsGutterVisible);
            Assert.Equal(
                hover,
                Assert.IsAssignableFrom<ISolidColorBrush>(view.GutterPlusButton.Background).Color);

            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            var beforeTop = ControlRectInView(view, view.GutterPlusButton).Top;
            scrollViewer.Offset = new Vector(0, 20);
            window.UpdateLayout();
            Assert.True(view.IsGutterVisible);
            var afterScroll = ControlRectInView(view, view.GutterPlusButton).Top;
            Assert.True(afterScroll < beforeTop - 10d, $"{afterScroll} vs {beforeTop}");

            var widthBefore = view.Bounds.Width;
            view.Width = 760d;
            window.UpdateLayout();
            Assert.True(view.Bounds.Width < widthBefore);
            if (view.IsGutterVisible)
            {
                Assert.Equal(
                    BlockRectInView(view, block).Top + 8d,
                    ControlRectInView(view, view.GutterPlusButton).Top,
                    precision: 1);
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchMoveDoesNotShowGutter()
    {
        var (window, view, editor) = ShowView();
        try
        {
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var rect = BlockRectInView(view, block);
            var start = WindowPoint(view, window, new Point(rect.Left + 80d, rect.Top + 20d));
            var end = WindowPoint(view, window, new Point(rect.Left + 84d, rect.Top + 22d));
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            window.TouchMove(touch, end, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.False(view.IsGutterVisible);
            Assert.False(view.GutterOverlay.IsVisible);
            window.TouchEnd(touch, end, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.False(view.IsGutterVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void GutterHidesForReadOnlyEditorAndReturnsWhenEditable()
    {
        var (window, view, editor) = ShowView();
        try
        {
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            editor.IsEditable = false;
            MoveMouse(window, view, BlockCenterInView(view, block));
            Assert.False(view.IsGutterVisible);

            editor.IsEditable = true;
            MoveMouse(window, view, BlockCenterInView(view, block));
            Assert.True(view.IsGutterVisible);

            editor.IsEditable = false;
            window.UpdateLayout();
            Assert.False(view.IsGutterVisible);
            Assert.False(view.GutterOverlay.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void GutterHoverZoneStaysActiveThroughGapThenHidesOnLeaveAndSwitchesBlocks()
    {
        var (window, view, editor) = ShowView();
        try
        {
            var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            MoveMouse(window, view, BlockCenterInView(view, first));
            Assert.True(view.IsGutterVisible);
            Assert.Same(first, view.GutterBlock);

            var firstRect = BlockRectInView(view, first);
            var panelRect = ControlRectInView(view, view.GutterPanel);
            var dragRect = ControlRectInView(view, view.GutterDragHandle);
            var plusRect = ControlRectInView(view, view.GutterPlusButton);
            Assert.True(dragRect.Right < firstRect.Left - 0.5d);
            var gapPoints = new[]
            {
                new Point(firstRect.Left - 0.25d, plusRect.Center.Y),
                new Point((dragRect.Right + firstRect.Left) / 2d, plusRect.Center.Y),
                new Point(dragRect.Right + 0.25d, plusRect.Center.Y),
            };
            foreach (var gapPoint in gapPoints)
            {
                Assert.False(firstRect.Contains(gapPoint));
                Assert.False(panelRect.Contains(gapPoint));
                MoveMouse(window, view, gapPoint);
                Assert.True(view.IsGutterVisible);
                Assert.Same(first, view.GutterBlock);
            }

            MoveMouse(window, view, BlockCenterInView(view, second));
            Assert.True(view.IsGutterVisible);
            Assert.Same(second, view.GutterBlock);

            var last = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[^1]);
            MoveMouse(window, view, BlockCenterInView(view, last));
            Assert.True(view.IsGutterVisible);
            Assert.Same(last, view.GutterBlock);

            var lastRect = BlockRectInView(view, last);
            var lastPanelRect = ControlRectInView(view, view.GutterPanel);
            double belowBand = Math.Max(lastRect.Bottom, lastPanelRect.Bottom) + 4d;
            Assert.True(belowBand < view.Bounds.Height);
            MoveMouse(window, view, new Point(lastPanelRect.Center.X, belowBand));
            Assert.False(view.IsGutterVisible);
            Assert.Null(view.GutterBlock);
            Assert.False(view.GutterOverlay.IsVisible);
            Assert.False(view.GutterPanel.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
