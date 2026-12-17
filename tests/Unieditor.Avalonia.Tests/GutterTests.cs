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
        double width = 920,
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

    private static Rect FirstLineRectInView(UnieditorView view, BlockViewModel block)
    {
        Assert.True(view.Surface.TryGetBlockFirstLineBounds(block, out var inSurface));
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
            Assert.NotNull(view.ActiveRow);
            Assert.True(view.ActiveRow.Lane.IsVisible);
            Assert.True(view.GutterPanel.IsVisible);
            Assert.Contains("block-row-lane", view.GutterPanel.Classes);
            Assert.True(view.GutterPlusButton.IsVisible);
            Assert.True(view.GutterDragHandle.IsVisible);

            var activeRow = Assert.IsType<BlockRow>(view.ActiveRow);
            Assert.Same(activeRow.Lane, view.GutterPanel);
            var laneRect = ControlRectInView(view, activeRow.Lane);
            var plusRect = ControlRectInView(view, view.GutterPlusButton);
            var dragRect = ControlRectInView(view, view.GutterDragHandle);
            Assert.Equal(24d, plusRect.Width, precision: 1);
            Assert.Equal(24d, plusRect.Height, precision: 1);
            Assert.Equal(24d, dragRect.Width, precision: 1);
            Assert.Equal(24d, dragRect.Height, precision: 1);
            Assert.Equal(blockRect.Left, laneRect.Right, precision: 1);
            Assert.Equal(laneRect.Left, plusRect.Left, precision: 1);
            Assert.Equal(plusRect.Right, dragRect.Left, precision: 1);
            Assert.True(dragRect.Right <= laneRect.Right + 0.5d);
            Assert.Equal(activeRow.EffectiveLaneWidth, laneRect.Width, precision: 1);
            Assert.Equal(FirstLineRectInView(view, block).Top, plusRect.Top, precision: 1);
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
            var secondRow = Assert.IsType<BlockRow>(view.ActiveRow);
            var secondLane = ControlRectInView(view, secondRow.Lane);
            Assert.Equal(secondRect.Left, secondLane.Right, precision: 1);
            Assert.Equal(secondLane.Left, ControlRectInView(view, view.GutterPlusButton).Left, precision: 1);
            Assert.Equal(FirstLineRectInView(view, second).Top, ControlRectInView(view, view.GutterPlusButton).Top, precision: 1);

            MoveMouse(window, view, BlockCenterInView(view, second));
            Assert.Same(second, view.GutterBlock);
            var plusSecond = ControlRectInView(view, view.GutterPlusButton);
            MoveMouse(window, view, new Point(plusSecond.Center.X, plusSecond.Center.Y));
            Assert.True(view.IsGutterVisible);
            Assert.Same(second, view.GutterBlock);

            MoveMouse(window, view, new Point(view.Bounds.Width - 4d, view.Bounds.Height - 4d));
            Assert.False(view.IsGutterVisible);
            Assert.Null(view.GutterBlock);
            Assert.Null(view.ActiveRow);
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

        var (window, view, editor) = ShowView(lines, width: 920, height: 320);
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
            Assert.Null(view.ActiveRow);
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
            Assert.Null(narrowView.ActiveRow);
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
        var hoverForeground = Color.Parse("#FFABCDEF");
        var overrides = new ResourceDictionary
        {
            ["UnieditorGutterForegroundBrush"] = new SolidColorBrush(foreground),
            ["UnieditorGutterHoverBackgroundBrush"] = new SolidColorBrush(hover),
            ["UnieditorGutterHoverForegroundBrush"] = new SolidColorBrush(hoverForeground),
            ["UnieditorGutterButtonSize"] = 26d,
            ["UnieditorGutterIconSize"] = 18d,
        };
        var (window, view, editor) = ShowView(lines, width: 920, height: 320, overrides: overrides);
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
            Assert.Equal(
                hoverForeground,
                Assert.IsAssignableFrom<ISolidColorBrush>(icon.Foreground).Color);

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
                    FirstLineRectInView(view, block).Top,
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
            Assert.Null(view.ActiveRow);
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
            Assert.Null(view.ActiveRow);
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
            Assert.Equal(firstRect.Left - 4d, dragRect.Right, precision: 1);
            Assert.Equal(firstRect.Left, panelRect.Right, precision: 1);
            var gapPoints = new[]
            {
                new Point(firstRect.Left - 0.25d, plusRect.Center.Y),
                new Point((dragRect.Right + firstRect.Left) / 2d, plusRect.Center.Y),
                new Point(dragRect.Right + 0.25d, plusRect.Center.Y),
            };
            foreach (var gapPoint in gapPoints)
            {
                Assert.False(firstRect.Contains(gapPoint));
                Assert.True(panelRect.Contains(gapPoint));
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
            Assert.Null(view.ActiveRow);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HoveringDirectlyInLeftGutterShowsGutterAlignedToBlock()
    {
        var (window, view, editor) = ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var firstRect = BlockRectInView(view, first);
            var firstRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(first));
            var firstLane = ControlRectInView(view, firstRow.Lane);
            var firstPoint = new Point(firstLane.Left + 2d, firstRect.Top + firstRect.Height / 2d);
            Assert.False(firstRect.Contains(firstPoint));

            MoveMouse(window, view, firstPoint);
            Assert.True(view.IsGutterVisible);
            Assert.Same(first, view.GutterBlock);
            Assert.Same(firstRow, view.ActiveRow);
            Assert.True(view.GutterPlusButton.IsVisible);
            var plusRect = ControlRectInView(view, view.GutterPlusButton);
            Assert.Equal(firstLane.Left, plusRect.Left, precision: 1);
            Assert.Equal(firstRect.Left, firstLane.Right, precision: 1);
            Assert.Equal(FirstLineRectInView(view, first).Top, plusRect.Top, precision: 1);

            var secondRect = BlockRectInView(view, second);
            var secondRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(second));
            var secondLane = ControlRectInView(view, secondRow.Lane);
            MoveMouse(window, view, new Point(secondLane.Left + 2d, secondRect.Top + secondRect.Height / 2d));
            Assert.True(view.IsGutterVisible);
            Assert.Same(second, view.GutterBlock);
            plusRect = ControlRectInView(view, view.GutterPlusButton);
            Assert.Equal(secondLane.Left, plusRect.Left, precision: 1);
            Assert.Equal(secondRect.Left, secondLane.Right, precision: 1);
            Assert.Equal(FirstLineRectInView(view, second).Top, plusRect.Top, precision: 1);
            Assert.Equal(
                ControlRectInView(view, view.GutterPlusButton).Height,
                view.GutterPanel.Bounds.Height,
                precision: 1);

            var last = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[^1]);
            var lastRect = BlockRectInView(view, last);
            double belowLast = lastRect.Bottom + 4d;
            Assert.True(belowLast < view.Bounds.Height);
            MoveMouse(window, view, new Point(secondLane.Left + 2d, belowLast));
            Assert.False(view.IsGutterVisible);
            Assert.Null(view.GutterBlock);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MovingHorizontallyFromBlockIntoLeftGutterKeepsSameBlock()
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
            var plusRect = ControlRectInView(view, view.GutterPlusButton);
            var dragRect = ControlRectInView(view, view.GutterDragHandle);
            var laneRect = ControlRectInView(view, view.GutterPanel);
            double y = plusRect.Center.Y;
            var xs = new[]
            {
                firstRect.Left + 40d,
                firstRect.Left + 0.25d,
                firstRect.Left - 0.25d,
                dragRect.Center.X,
                plusRect.Center.X,
                laneRect.Left + 0.25d,
                laneRect.Center.X,
            };
            foreach (var x in xs)
            {
                MoveMouse(window, view, new Point(x, y));
                Assert.True(view.IsGutterVisible, $"Lane hid at x={x:0.##}.");
                Assert.Same(first, view.GutterBlock);
            }

            var outsideLeft = new Point(laneRect.Left - 4d, y);
            Assert.False(firstRect.Contains(outsideLeft));
            MoveMouse(window, view, outsideLeft);
            Assert.False(view.IsGutterVisible);
            Assert.Null(view.GutterBlock);

            var secondRect = BlockRectInView(view, second);
            var secondRowBefore = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(second));
            var secondLaneBefore = ControlRectInView(view, secondRowBefore.Lane);
            double secondY = secondRect.Top + secondRect.Height / 2d;
            MoveMouse(window, view, new Point(secondLaneBefore.Left + 2d, secondY));
            Assert.True(view.IsGutterVisible);
            Assert.Same(second, view.GutterBlock);

            var secondLaneRect = ControlRectInView(view, view.GutterPanel);
            foreach (var x in new[]
            {
                secondRect.Left - 0.25d,
                secondLaneRect.Left + 0.25d,
                secondLaneRect.Center.X,
                secondRect.Left + 40d,
            })
            {
                MoveMouse(window, view, new Point(x, secondY));
                Assert.True(view.IsGutterVisible, $"Lane hid at x={x:0.##}.");
                Assert.Same(second, view.GutterBlock);
            }

            var rightPoint = new Point(view.Bounds.Width - 4d, secondY);
            Assert.False(secondRect.Contains(rightPoint));
            MoveMouse(window, view, rightPoint);
            Assert.False(view.IsGutterVisible);
            Assert.Null(view.GutterBlock);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MovingVerticallyInLeftGutterSwitchesToAlignedBlocks()
    {
        var (window, view, editor) = ShowView(["alpha", "bravo", "charlie", "delta"]);
        try
        {
            var blocks = editor.Blocks.OfType<ParagraphBlockViewModel>().ToArray();
            Assert.Equal(4, blocks.Length);
            var firstRect = BlockRectInView(view, blocks[0]);
            var firstRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(blocks[0]));
            var firstLane = ControlRectInView(view, firstRow.Lane);
            double gutterX = firstLane.Left + 2d;
            var order = new[] { 0, 2, 3, 1 };
            foreach (var index in order)
            {
                var block = blocks[index];
                var rect = BlockRectInView(view, block);
                var point = new Point(gutterX, rect.Top + rect.Height / 2d);
                Assert.False(rect.Contains(point));
                MoveMouse(window, view, point);
                Assert.True(view.IsGutterVisible, $"Gutter hid for block {index}.");
                Assert.Same(block, view.GutterBlock);
                Assert.Equal(FirstLineRectInView(view, block).Top, ControlRectInView(view, view.GutterPlusButton).Top, precision: 1);
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LeftGutterHoverShowsContentEditableButtonForNonEditableBlock()
    {
        var (window, view, editor) = ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            Assert.True(editor.SetBlockContentEditable(new NodePath(1), false));
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var rect = BlockRectInView(view, block);
            var blockRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(block));
            var blockLane = ControlRectInView(view, blockRow.Lane);
            var gutterX = blockLane.Left + 2d;
            MoveMouse(window, view, new Point(gutterX, rect.Top + rect.Height / 2d));

            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);
            Assert.False(view.GutterPlusButton.IsVisible);
            Assert.True(view.GutterContentEditableButton.IsVisible);
            Assert.Contains("contenteditable-off", view.GutterPanel.Classes);
            var buttonIcon = Assert.Single(
                view.GutterContentEditableButton.GetVisualDescendants().OfType<Icon>());
            Assert.Equal("pencil-off", buttonIcon.IconKey);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LeftGutterHoverTracksVisibleBlocksAfterScrollAndHidesWhenNarrow()
    {
        var lines = new string[40];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i}";
        }

        var (window, view, editor) = ShowView(lines, width: 920, height: 320);
        try
        {
            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            scrollViewer.Offset = new Vector(0, 300);
            window.UpdateLayout();

            var visibleBlocks = editor.Blocks
                .OfType<ParagraphBlockViewModel>()
                .Select(block => (Block: block, Rect: BlockRectInView(view, block)))
                .Where(pair => pair.Rect.Top >= 0d && pair.Rect.Bottom <= view.Bounds.Height)
                .ToList();
            Assert.NotEmpty(visibleBlocks);
            var target = visibleBlocks[0];
            var targetRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(target.Block));
            var targetLane = ControlRectInView(view, targetRow.Lane);
            var gutterX = targetLane.Left + 2d;
            MoveMouse(window, view, new Point(gutterX, target.Rect.Top + target.Rect.Height / 2d));
            Assert.True(view.IsGutterVisible);
            Assert.Same(target.Block, view.GutterBlock);
            Assert.Equal(FirstLineRectInView(view, target.Block).Top, ControlRectInView(view, view.GutterPlusButton).Top, precision: 1);

            var nextVisible = visibleBlocks[^1];
            MoveMouse(window, view, new Point(gutterX, nextVisible.Rect.Top + nextVisible.Rect.Height / 2d));
            Assert.True(view.IsGutterVisible);
            Assert.Same(nextVisible.Block, view.GutterBlock);

            scrollViewer.Offset = new Vector(0, 1200);
            window.UpdateLayout();
            var scrolledBlocks = editor.Blocks
                .OfType<ParagraphBlockViewModel>()
                .Select(block => (Block: block, Rect: BlockRectInView(view, block)))
                .Where(pair => pair.Rect.Top >= 0d && pair.Rect.Bottom <= view.Bounds.Height)
                .ToList();
            Assert.NotEmpty(scrolledBlocks);
            var afterScroll = scrolledBlocks[0];
            MoveMouse(window, view, new Point(gutterX, afterScroll.Rect.Top + afterScroll.Rect.Height / 2d));
            Assert.True(view.IsGutterVisible);
            Assert.Same(afterScroll.Block, view.GutterBlock);

            var partiallyClipped = editor.Blocks
                .OfType<ParagraphBlockViewModel>()
                .Select(block => (Block: block, Rect: BlockRectInView(view, block)))
                .FirstOrDefault(pair => pair.Rect.Top < 0d && pair.Rect.Bottom > 4d);
            if (partiallyClipped.Block is not null)
            {
                double clippedY = partiallyClipped.Rect.Bottom - 2d;
                Assert.True(clippedY > 0d && clippedY < view.Bounds.Height);
                MoveMouse(window, view, new Point(gutterX, clippedY));
                Assert.False(view.IsGutterVisible);
            }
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
            var rect = BlockRectInView(narrowView, block);
            var gutterX = Math.Max(2d, rect.Left / 2d);
            MoveMouse(narrowWindow, narrowView, new Point(gutterX, rect.Top + rect.Height / 2d));
            Assert.False(narrowView.IsGutterVisible);
            Assert.Null(narrowView.ActiveRow);
        }
        finally
        {
            narrowWindow.Close();
            narrowEditor.Dispose();
        }
    }

    [AvaloniaFact]
    public void GutterHandlesAlignToBlockTopAcrossBlockTypesFullWidthAndScroll()
    {
        var table = new Node(
            BlockTypes.Table,
            BlockTestSupport.Attrs(
                (AttributeKeys.ColsLen, 1),
                (AttributeKeys.RowsLen, 1),
                (AttributeKeys.HeaderRow, true)),
            children:
            [
                new Node(
                    BlockTypes.TableCell,
                    BlockTestSupport.Attrs(
                        (AttributeKeys.RowPosition, 0),
                        (AttributeKeys.ColPosition, 0)),
                    children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "cell")]),
            ]);
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.Heading,
                "Heading two",
                BlockTestSupport.Attrs((AttributeKeys.Level, 2))),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body paragraph"),
            BlockTestSupport.TextBlock(BlockTypes.Callout, "callout note"),
            BlockTestSupport.TextBlock(
                BlockTypes.Code,
                "var answer = 42;",
                BlockTestSupport.Attrs((AttributeKeys.Language, "csharp"))),
            BlockTestSupport.TextBlock(BlockTypes.BulletedList, "bullet item"),
            BlockTestSupport.TextBlock(
                BlockTypes.TodoList,
                "todo item",
                BlockTestSupport.Attrs((AttributeKeys.Checked, false))),
            table);
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, 1440, 1100);
        try
        {
            window.UpdateLayout();
            InputTestSupport.FocusSurface(view.Surface);
            for (var index = 0; index < editor.Blocks.Count; index++)
            {
                var block = editor.Blocks[index];
                var blockRect = BlockRectInView(view, block);
                MoveMouse(window, view, BlockCenterInView(view, block));
                Assert.True(view.IsGutterVisible, $"lane hidden for block {index} ({block.Type})");
                Assert.Same(block, view.GutterBlock);
                var activeRow = Assert.IsType<BlockRow>(view.ActiveRow);
                var laneRect = ControlRectInView(view, activeRow.Lane);
                var plusRect = ControlRectInView(view, view.GutterPlusButton);
                var dragRect = ControlRectInView(view, view.GutterDragHandle);
                Assert.Equal(blockRect.Left, laneRect.Right, precision: 1);
                Assert.Equal(laneRect.Left, plusRect.Left, precision: 1);
                Assert.Equal(plusRect.Right, dragRect.Left, precision: 1);
                Assert.True(dragRect.Right <= laneRect.Right + 0.5d);
                Assert.Equal(activeRow.EffectiveLaneWidth, laneRect.Width, precision: 1);
                var lineTop = FirstLineRectInView(view, block).Top;
                Assert.Equal(lineTop, plusRect.Top, precision: 1);
                Assert.Equal(lineTop, dragRect.Top, precision: 1);
            }

            Assert.True(editor.SetFullWidth(true));
            window.UpdateLayout();
            var heading = editor.Blocks[0];
            var wideRect = BlockRectInView(view, heading);
            MoveMouse(window, view, BlockCenterInView(view, heading));
            Assert.True(view.IsGutterVisible);
            Assert.Equal(
                FirstLineRectInView(view, heading).Top,
                ControlRectInView(view, view.GutterPlusButton).Top,
                precision: 1);
            var wideRow = Assert.IsType<BlockRow>(view.ActiveRow);
            var wideLane = ControlRectInView(view, wideRow.Lane);
            Assert.Equal(wideRect.Left, wideLane.Right, precision: 1);
            Assert.Equal(wideLane.Left, ControlRectInView(view, view.GutterPlusButton).Left, precision: 1);

            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            scrollViewer.Offset = new Vector(0, 120);
            window.UpdateLayout();
            InputTestSupport.FocusSurface(view.Surface);
            var scrolled = editor.Blocks
                .Select(block => (block, rect: BlockRectInView(view, block)))
                .First(pair => pair.rect.Top >= 0d && pair.rect.Bottom <= view.Bounds.Height);
            var scrolledRect = scrolled.rect;
            MoveMouse(window, view, new Point(scrolledRect.Left + 80d, scrolledRect.Top + scrolledRect.Height / 2d));
            Assert.True(view.IsGutterVisible);
            Assert.Equal(scrolled.block, view.GutterBlock);
            var scrolledLineTop = FirstLineRectInView(view, scrolled.block).Top;
            Assert.Equal(scrolledLineTop, ControlRectInView(view, view.GutterPlusButton).Top, precision: 1);
            Assert.Equal(scrolledLineTop, ControlRectInView(view, view.GutterDragHandle).Top, precision: 1);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SelectionToolbarHoverDoesNotShowGutterBehindIt()
    {
        var (window, view, editor) = ShowView(
            ["alpha bravo", "charlie delta", "echo foxtrot", "golf hotel"]);
        try
        {
            editor.SetSelection(DocumentSelection.Create(new NodePath(2), 0, 5));
            window.UpdateLayout();
            Assert.True(view.ToolbarView.IsVisible);
            Assert.True(view.ToolbarOverlay.IsVisible);
            var toolbarRect = ControlRectInView(view, view.ToolbarView);
            var toolbarPoint = toolbarRect.Center;
            Assert.True(toolbarRect.Contains(toolbarPoint));

            var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var firstRect = BlockRectInView(view, first);
            var firstRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(first));
            var firstLane = ControlRectInView(view, firstRow.Lane);
            var gutterX = firstLane.Left + 2d;
            MoveMouse(window, view, new Point(gutterX, firstRect.Top + firstRect.Height / 2d));
            Assert.True(view.IsGutterVisible);

            MoveMouse(window, view, toolbarPoint);
            Assert.False(view.IsGutterVisible);
            Assert.Null(view.GutterBlock);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void RowLaneOwnsControlsWithoutSharedGutterOverlayAndHoverSpansRow()
    {
        var (window, view, editor) = ShowView();
        try
        {
            Assert.DoesNotContain(
                view.GetVisualDescendants().OfType<Canvas>(),
                canvas => canvas.Classes.Contains("gutter-overlay") ||
                    canvas.Classes.Contains("drop-overlay") ||
                    canvas.Classes.Contains("placement-overlay") ||
                    canvas.Name is "PART_GutterOverlay" or "PART_DropOverlay" or "PART_PlacementOverlay");
            Assert.DoesNotContain(
                view.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_GutterPanel");

            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            MoveMouse(window, view, BlockCenterInView(view, block));
            var row = Assert.IsType<BlockRow>(view.ActiveRow);
            Assert.Contains("row-active", row.Classes);
            Assert.Contains("row-hover", row.Classes);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);
            Assert.Same(row, view.ActiveRow);
            Assert.True(row.Lane.IsVisible);
            Assert.Equal(1d, row.Lane.Opacity, precision: 2);
            Assert.True(row.Lane.IsHitTestVisible);
            Assert.Same(row.PlusButton, view.GutterPlusButton);
            Assert.Same(row.DragHandle, view.GutterDragHandle);
            Assert.Contains(row.PlusButton, row.Lane.GetVisualDescendants());
            Assert.Contains(row.DragHandle, row.Lane.GetVisualDescendants());

            var blockRect = BlockRectInView(view, block);
            var laneRect = ControlRectInView(view, row.Lane);
            var plusRect = ControlRectInView(view, row.PlusButton);
            var dragRect = ControlRectInView(view, row.DragHandle);
            Assert.Equal(blockRect.Left, laneRect.Right, precision: 1);
            Assert.Equal(row.EffectiveLaneWidth, laneRect.Width, precision: 1);
            var samples = new[]
            {
                new Point(blockRect.Left + 40d, blockRect.Center.Y),
                new Point(blockRect.Left + 0.25d, plusRect.Center.Y),
                new Point(blockRect.Left - 0.25d, plusRect.Center.Y),
                new Point(dragRect.Center.X, dragRect.Center.Y),
                new Point(plusRect.Center.X, plusRect.Center.Y),
                new Point(laneRect.Left + 0.25d, laneRect.Center.Y),
            };
            foreach (var point in samples)
            {
                MoveMouse(window, view, point);
                Assert.True(view.IsGutterVisible, $"Lane hid at {point}.");
                Assert.Same(row, view.ActiveRow);
                Assert.Same(block, view.GutterBlock);
            }

            MoveMouse(window, view, new Point(laneRect.Left - 4d, plusRect.Center.Y));
            Assert.False(view.IsGutterVisible);
            Assert.Null(view.ActiveRow);
            Assert.DoesNotContain("row-active", row.Classes);
            Assert.DoesNotContain("row-hover", row.Classes);
            Assert.Equal(0d, row.Lane.Opacity, precision: 2);
            Assert.False(row.Lane.IsHitTestVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NestedChildHoverActivatesChildOwnedLaneAndLeavesParentLaneHidden()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.Paragraph,
                "parent",
                children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "child")]));
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(
            document,
            new NodePath(0),
            0,
            height: 600);
        try
        {
            var parent = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var child = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(parent.Children));
            var parentRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(parent));
            var childRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(child));
            var parentContent = BlockRectInView(view, parent);
            var childContent = BlockRectInView(view, child);
            Assert.True(childContent.Left > parentContent.Left + 10d);

            MoveMouse(window, view, BlockCenterInView(view, child));
            Assert.True(view.IsGutterVisible);
            Assert.Same(child, view.GutterBlock);
            Assert.Same(childRow, view.ActiveRow);
            Assert.Contains("row-active", childRow.Classes);
            Assert.DoesNotContain("row-active", parentRow.Classes);
            Assert.Equal(1d, childRow.Lane.Opacity, precision: 2);
            Assert.Equal(0d, parentRow.Lane.Opacity, precision: 2);
            var childLane = ControlRectInView(view, childRow.Lane);
            var parentLane = ControlRectInView(view, parentRow.Lane);
            Assert.Equal(childContent.Left, childLane.Right, precision: 1);
            Assert.Equal(parentContent.Left, parentLane.Right, precision: 1);
            Assert.Equal(childRow.EffectiveLaneWidth, childLane.Width, precision: 1);
            Assert.Equal(parentRow.EffectiveLaneWidth, parentLane.Width, precision: 1);
            Assert.True(childLane.Left > parentLane.Left + 10d);
            Assert.Equal(FirstLineRectInView(view, child).Top, childLane.Top, precision: 1);

            MoveMouse(window, view, new Point(parentContent.Left + 40d, parentContent.Top + 8d));
            Assert.Same(parent, view.GutterBlock);
            Assert.Same(parentRow, view.ActiveRow);
            Assert.DoesNotContain("row-active", childRow.Classes);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ParentRowHoverDoesNotRevealNestedChildLanes()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.BulletedList,
                "parent bullet",
                children:
                [
                    BlockTestSupport.TextBlock(
                        BlockTypes.BulletedList,
                        "child bullet",
                        children: [BlockTestSupport.TextBlock(BlockTypes.BulletedList, "deep bullet")]),
                ]));
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(
            document,
            new NodePath(0),
            0,
            height: 600);
        try
        {
            var blocks = editor.EnumerateBlocks().OfType<BulletedListBlockViewModel>().ToList();
            var parent = blocks[0];
            var child = blocks[1];
            var deep = blocks[2];
            var parentRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(parent));
            var childRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(child));
            var deepRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(deep));
            Assert.True(view.Surface.TryGetBlockFirstLineBounds(parent, out var lineBounds));
            var linePoint = view.Surface.TranslatePoint(
                new Point(lineBounds.Left + 40d, lineBounds.Top + Math.Min(lineBounds.Height / 2d, 10d)),
                view);
            Assert.NotNull(linePoint);

            MoveMouse(window, view, linePoint!.Value);
            Assert.Same(parent, view.GutterBlock);
            Assert.Same(parentRow, view.ActiveRow);
            Assert.Equal(1d, parentRow.Lane.Opacity, precision: 2);
            Assert.True(parentRow.Lane.IsHitTestVisible);
            Assert.Equal(0d, childRow.Lane.Opacity, precision: 2);
            Assert.False(childRow.Lane.IsHitTestVisible);
            Assert.Equal(0d, deepRow.Lane.Opacity, precision: 2);
            Assert.False(deepRow.Lane.IsHitTestVisible);

            Assert.True(view.Surface.TryGetBlockFirstLineBounds(child, out var childLineBounds));
            var childPoint = view.Surface.TranslatePoint(
                new Point(childLineBounds.Left + 40d, childLineBounds.Top + Math.Min(childLineBounds.Height / 2d, 10d)),
                view);
            Assert.NotNull(childPoint);
            MoveMouse(window, view, childPoint!.Value);
            Assert.Same(child, view.GutterBlock);
            Assert.Same(childRow, view.ActiveRow);
            Assert.Equal(0d, parentRow.Lane.Opacity, precision: 2);
            Assert.Equal(1d, childRow.Lane.Opacity, precision: 2);
            Assert.Equal(0d, deepRow.Lane.Opacity, precision: 2);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}

