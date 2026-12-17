using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class TouchBlockDragTests
{
    private static string[] BlockTexts(EditorViewModel editor)
    {
        return editor.State.Document.Root.Children
            .Select(node => node.Delta?.PlainText ?? string.Empty)
            .ToArray();
    }

    private static Point WindowPoint(UnieditorView view, Window window, Point pointInView)
    {
        return BlockOverlayTestSupport.WindowPoint(view, window, pointInView);
    }

    private static void Pump(Window window)
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static void TouchMove(
        Window window,
        UnieditorView view,
        IHeadlessTouchPointer touch,
        Point pointInView)
    {
        window.TouchMove(touch, WindowPoint(view, window, pointInView), RawInputModifiers.None);
        window.UpdateLayout();
    }

    private static Point CharLocalPoint(RichTextLine line, int offset)
    {
        var bounds = line.GetRangeBounds(offset, 1);
        return new Point(bounds.Left + bounds.Width * 0.25, bounds.Top + bounds.Height * 0.5);
    }

    private static Rect RequireInsideView(UnieditorView view, Control control)
    {
        var rect = BlockOverlayTestSupport.ControlRectInView(view, control);
        Assert.True(rect.Left >= -0.01d, $"left {rect.Left}");
        Assert.True(rect.Top >= -0.01d, $"top {rect.Top}");
        Assert.True(rect.Right <= view.Bounds.Width + 0.5d, $"right {rect.Right} > {view.Bounds.Width}");
        Assert.True(rect.Bottom <= view.Bounds.Height + 0.5d, $"bottom {rect.Bottom} > {view.Bounds.Height}");
        return rect;
    }

    private static void RequireInsideSurface(UnieditorView view, Control control)
    {
        var rect = BlockOverlayTestSupport.ControlRectInView(view, control);
        var surfaceRect = BlockOverlayTestSupport.ControlRectInView(view, view.Surface);
        Assert.True(rect.Left >= surfaceRect.Left - 0.5d, $"left {rect.Left} < {surfaceRect.Left}");
        Assert.True(rect.Top >= surfaceRect.Top - 0.5d, $"top {rect.Top} < {surfaceRect.Top}");
        Assert.True(rect.Right <= surfaceRect.Right + 0.5d, $"right {rect.Right} > {surfaceRect.Right}");
        Assert.True(rect.Bottom <= surfaceRect.Bottom + 0.5d, $"bottom {rect.Bottom} > {surfaceRect.Bottom}");
    }

    private static void AssertDragStartedForSource(UnieditorView view, BlockViewModel source)
    {
        var sourceView = Assert.IsAssignableFrom<Control>(view.Surface.FindBlockView(source));
        Assert.Contains("drag-source", sourceView.Classes);
        Assert.InRange(sourceView.Opacity, 0.5d, 0.7d);
        Assert.True(view.IsBlockDragActive);
        Assert.True(view.IsDragGhostVisible);
        Assert.True(view.DragGhostOverlay.IsVisible);
        Assert.True(view.DragGhost.IsVisible);
        Assert.False(view.DragGhostOverlay.IsHitTestVisible);
        Assert.False(view.DragGhost.IsHitTestVisible);
        Assert.False(view.IsGutterVisible);
    }

    [AvaloniaFact]
    public void LongPressDragMovesBlockBeforeTargetWithGhostAndSingleUndo()
    {
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            width: 411,
            height: 740,
            longPressScheduler: scheduler);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var sourceView = Assert.IsAssignableFrom<Control>(view.Surface.FindBlockView(source));
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, source);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Top + 8d);
            var start = WindowPoint(view, window, startInView);
            var drop = WindowPoint(view, window, dropPoint);

            editor.SelectWordAt(new DocumentPosition(new NodePath(0), 2));
            window.UpdateLayout();
            Assert.False(editor.Selection!.IsCollapsed);
            Assert.True(editor.Toolbar.IsVisible);

            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            Assert.True(scheduler.HasPending);
            Assert.Equal(TimeSpan.FromMilliseconds(500), scheduler.LastDelay);
            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.IsBlockDragActive);

            scheduler.Fire();
            Assert.False(scheduler.HasPending);
            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.Surface.TryGetSelectionHandleCenters(out _, out _));
            Assert.Equal(["alpha", "bravo", "charlie"], BlockTexts(editor));

            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();

            AssertDragStartedForSource(view, source);
            Assert.False(editor.Toolbar.IsVisible);
            Assert.Equal("alpha", view.DragGhostText.Text);
            Assert.True(view.DragGhostLine.IsVisible);
            Assert.Equal("alpha", view.DragGhostLine.Content!.Text);
            var targetRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(target));
            Assert.Same(targetRow, view.DropTargetRow);
            Assert.True(view.IsDropIndicatorVisible);
            Assert.Contains("row-drop-target", targetRow.Classes);
            Assert.Contains(targetRow.DropIndicator, targetRow.GetVisualDescendants());
            var indicatorRect = BlockOverlayTestSupport.ControlRectInView(view, targetRow.DropIndicator);
            Assert.Equal(targetRect.Left, indicatorRect.Left, precision: 1);
            Assert.Equal(targetRect.Width, indicatorRect.Width, precision: 1);
            Assert.Equal(targetRect.Top, indicatorRect.Top, precision: 1);
            Assert.Equal(2d, indicatorRect.Height, precision: 1);
            RequireInsideView(view, view.DragGhost);
            RequireInsideSurface(view, view.DragGhost);
            Assert.Equal(["alpha", "bravo", "charlie"], BlockTexts(editor));
            Assert.Equal(0, editor.State.History.UndoCount);

            window.TouchEnd(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.DoesNotContain("drag-source", sourceView.Classes);
            Assert.Equal(1d, sourceView.Opacity, precision: 2);
            Assert.False(view.IsBlockDragActive);
            Assert.False(view.IsDragGhostVisible);
            Assert.Null(view.DropTargetRow);
            Assert.False(view.IsDropIndicatorVisible);
            Assert.True(view.Surface.IsFocused);
            Assert.True(view.IsDropHighlightVisible);
            var movedBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var movedRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(movedBlock));
            Assert.Same(movedRow, view.DropHighlightRow);
            Assert.Contains("row-drop-highlight", movedRow.Classes);
            var movedView = view.Surface.FindBlockView(movedBlock);
            Assert.NotNull(movedView);
            var highlightRect = BlockOverlayTestSupport.ControlRectInView(view, movedRow.DropHighlight);
            var movedRect = BlockOverlayTestSupport.ControlRectInView(view, movedView!);
            Assert.Equal(movedRect.Top, highlightRect.Top, precision: 1);
            Assert.Equal(movedRect.Width, highlightRect.Width, precision: 1);
            Assert.False(view.DropHighlightRow!.DropHighlight.IsHitTestVisible);
            Assert.Equal(["bravo", "alpha", "charlie"], BlockTexts(editor));
            Assert.NotNull(editor.Selection);
            Assert.Equal(new NodePath(1), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);
            Assert.Equal(1, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            window.UpdateLayout();
            Assert.Equal(["alpha", "bravo", "charlie"], BlockTexts(editor));

            editor.RedoCommand.Execute(null);
            window.UpdateLayout();
            Assert.Equal(["bravo", "alpha", "charlie"], BlockTexts(editor));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LongPressDragBelowMidpointDropsAfterTarget()
    {
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            width: 411,
            height: 740,
            longPressScheduler: scheduler);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, source);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Bottom - 6d);
            var start = WindowPoint(view, window, startInView);
            var drop = WindowPoint(view, window, dropPoint);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            scheduler.Fire();
            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.True(view.IsDropIndicatorVisible);
            Assert.Equal(
                targetRect.Bottom,
                BlockOverlayTestSupport.ControlRectInView(view, view.DropTargetRow!.DropIndicator).Top,
                precision: 1);

            window.TouchEnd(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.Equal(["bravo", "charlie", "alpha"], BlockTexts(editor));
            Assert.Equal(new NodePath(2), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);
            Assert.False(view.IsDragGhostVisible);
            Assert.Null(view.DropTargetRow);
            Assert.False(view.IsDropIndicatorVisible);
            Assert.Equal(1, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MovingBeforeLongPressScrollsAndDoesNotDragOrSelect()
    {
        var lines = new string[60];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i}";
        }

        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            lines,
            width: 411,
            height: 320,
            longPressScheduler: scheduler);
        try
        {
            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            Assert.True(scrollViewer.Extent.Height > scrollViewer.Viewport.Height);
            var selection = editor.Selection;
            Assert.NotNull(selection);
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, editor.Blocks[1]);
            var start = WindowPoint(view, window, startInView);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            Assert.True(scheduler.HasPending);

            var movedInView = new Point(startInView.X + 4d, startInView.Y - 70d);
            TouchMove(window, view, touch, movedInView);

            Assert.False(scheduler.HasPending);
            Assert.InRange(scrollViewer.Offset.Y, 69d, 71d);
            Assert.Equal(selection, editor.Selection);
            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.IsBlockDragActive);
            Assert.Null(view.DropTargetRow);
            Assert.False(view.Surface.TryGetSelectionHandleCenters(out _, out _));
            scheduler.Fire();
            Assert.Equal(selection, editor.Selection);
            Assert.False(view.IsDragGhostVisible);

            var end = WindowPoint(view, window, movedInView);
            window.TouchEnd(touch, end, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.InRange(scrollViewer.Offset.Y, 69d, 71d);
            Assert.Equal(selection, editor.Selection);
            Assert.False(view.IsDragGhostVisible);
            Assert.Equal("row 0", BlockTexts(editor)[0]);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LongPressReleaseWithoutMoveSelectsWordWithHandlesAndToolbar()
    {
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["hello world", "second line"],
            width: 411,
            height: 740,
            longPressScheduler: scheduler);
        try
        {
            view.Surface.UpdateLayout();
            var line = Assert.IsType<RichTextLine>(
                view.Surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var surfacePoint = InputTestSupport.SurfacePoint(view.Surface, line, CharLocalPoint(line, 7));
            var viewPoint = view.Surface.TranslatePoint(surfacePoint, view);
            Assert.NotNull(viewPoint);
            var windowPoint = WindowPoint(view, window, viewPoint!.Value);
            var initialSelection = editor.Selection;

            using var touch = window.TouchBegin(windowPoint, RawInputModifiers.None);
            Assert.True(scheduler.HasPending);
            scheduler.Fire();
            Assert.False(scheduler.HasPending);
            Assert.Equal(initialSelection, editor.Selection);
            Assert.False(view.Surface.TryGetSelectionHandleCenters(out _, out _));
            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.IsBlockDragActive);

            window.TouchEnd(touch, windowPoint, RawInputModifiers.None);
            Pump(window);

            Assert.Equal(new DocumentSelection(new NodePath(0), 6, 11), editor.Selection);
            Assert.True(view.Surface.TryGetSelectionHandleCenters(out _, out _));
            Assert.True(editor.Toolbar.IsVisible);
            Assert.True(view.ToolbarView.IsVisible);
            Assert.True(view.ToolbarOverlay.IsVisible);
            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.IsBlockDragActive);
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void GhostFollowsFingerAndStaysWithinSurfaceViewportWithoutInterceptingHitTesting()
    {
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie", "delta", "echo"],
            width: 411,
            height: 600,
            longPressScheduler: scheduler);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, source);
            var start = WindowPoint(view, window, startInView);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            scheduler.Fire();
            window.UpdateLayout();
            Assert.True(view.IsMobileToolbarVisible);

            TouchMove(window, view, touch, new Point(view.Bounds.Width - 2d, view.Bounds.Height - 2d));
            Assert.True(view.IsDragGhostVisible);
            var bottomRightGhost = RequireInsideView(view, view.DragGhost);
            RequireInsideSurface(view, view.DragGhost);
            Assert.False(view.DragGhostOverlay.IsHitTestVisible);
            Assert.False(view.DragGhost.IsHitTestVisible);

            TouchMove(window, view, touch, new Point(2d, 2d));
            Assert.True(view.IsDragGhostVisible);
            var topLeftGhost = RequireInsideView(view, view.DragGhost);
            RequireInsideSurface(view, view.DragGhost);
            Assert.True(topLeftGhost.Center.Y < bottomRightGhost.Center.Y - 10d);
            Assert.True(topLeftGhost.Center.X < bottomRightGhost.Center.X - 10d);
            Assert.Equal(["alpha", "bravo", "charlie", "delta", "echo"], BlockTexts(editor));

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            Assert.False(view.IsDragGhostVisible);
            Assert.Null(view.DropTargetRow);
            Assert.False(view.IsDropIndicatorVisible);
            Assert.False(view.IsBlockDragActive);
            window.TouchEnd(touch, WindowPoint(view, window, new Point(2d, 2d)), RawInputModifiers.None);
            window.UpdateLayout();
            Assert.Equal(["alpha", "bravo", "charlie", "delta", "echo"], BlockTexts(editor));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LongPressDragAutoScrollsNearViewportEdges()
    {
        var lines = new string[60];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i}";
        }

        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            lines,
            width: 411,
            height: 320,
            longPressScheduler: scheduler);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, source);
            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            Assert.Equal(0d, scrollViewer.Offset.Y);
            var start = WindowPoint(view, window, startInView);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            scheduler.Fire();
            window.UpdateLayout();

            var viewportTopInView = view.Surface.TranslatePoint(default, view)!.Value.Y;
            var viewportBottomInView = view.Surface.TranslatePoint(
                new Point(0d, view.Surface.Bounds.Height),
                view)!.Value.Y;
            TouchMove(window, view, touch, new Point(view.Bounds.Width / 2d, viewportBottomInView - 6d));
            Assert.True(scrollViewer.Offset.Y > 0d, $"offset {scrollViewer.Offset.Y}");
            Assert.True(view.IsDragGhostVisible);
            RequireInsideSurface(view, view.DragGhost);
            var afterDown = scrollViewer.Offset.Y;

            TouchMove(window, view, touch, new Point(view.Bounds.Width / 2d + 4d, viewportBottomInView - 10d));
            Assert.True(scrollViewer.Offset.Y > afterDown, $"{scrollViewer.Offset.Y} vs {afterDown}");
            var afterSecond = scrollViewer.Offset.Y;

            TouchMove(window, view, touch, new Point(view.Bounds.Width / 2d, viewportTopInView + 6d));
            Assert.True(scrollViewer.Offset.Y < afterSecond, $"{scrollViewer.Offset.Y} vs {afterSecond}");
            RequireInsideView(view, view.DragGhost);
            RequireInsideSurface(view, view.DragGhost);

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            Assert.False(view.IsDragGhostVisible);
            Assert.Null(view.DropTargetRow);
            Assert.False(view.IsDropIndicatorVisible);
            Assert.False(view.IsBlockDragActive);
            Assert.Equal("row 0", BlockTexts(editor)[0]);
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CaptureLossCancelsLongPressDragWithoutMutation()
    {
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            width: 411,
            height: 740,
            longPressScheduler: scheduler);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, source);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Top + 8d);
            var start = WindowPoint(view, window, startInView);
            var drop = WindowPoint(view, window, dropPoint);
            var sourceView = Assert.IsAssignableFrom<Control>(view.Surface.FindBlockView(source));
            var touch = window.TouchBegin(start, RawInputModifiers.None);
            scheduler.Fire();
            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.True(view.IsDragGhostVisible);
            Assert.True(view.IsDropIndicatorVisible);

            touch.Dispose();
            window.UpdateLayout();

            Assert.False(view.IsDragGhostVisible);
            Assert.Null(view.DropTargetRow);
            Assert.False(view.IsDropIndicatorVisible);
            Assert.False(view.IsBlockDragActive);
            Assert.DoesNotContain("drag-source", sourceView.Classes);
            Assert.Equal(1d, sourceView.Opacity, precision: 2);
            Assert.Equal(["alpha", "bravo", "charlie"], BlockTexts(editor));
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReadOnlyEditorDoesNotArmLongPressDrag()
    {
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            width: 411,
            height: 740,
            longPressScheduler: scheduler);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            editor.IsEditable = false;
            window.UpdateLayout();
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, source);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Top + 8d);
            using var touch = window.TouchBegin(
                WindowPoint(view, window, startInView),
                RawInputModifiers.None);
            Assert.Equal(0, scheduler.ScheduleCount);
            Assert.False(scheduler.HasPending);
            scheduler.Fire();
            window.TouchMove(
                touch,
                WindowPoint(view, window, dropPoint),
                RawInputModifiers.None);
            window.UpdateLayout();
            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.IsBlockDragActive);
            window.TouchEnd(
                touch,
                WindowPoint(view, window, dropPoint),
                RawInputModifiers.None);
            window.UpdateLayout();
            Assert.Equal(["alpha", "bravo", "charlie"], BlockTexts(editor));
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReadOnlyWhileDraggingCancelsLongPressDragWithoutMutation()
    {
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            width: 411,
            height: 740,
            longPressScheduler: scheduler);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, source);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Top + 8d);
            var start = WindowPoint(view, window, startInView);
            var drop = WindowPoint(view, window, dropPoint);
            var touch = window.TouchBegin(start, RawInputModifiers.None);
            scheduler.Fire();
            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.True(view.IsDragGhostVisible);

            editor.IsEditable = false;
            window.UpdateLayout();

            Assert.False(view.IsBlockDragActive);
            Assert.False(view.IsDragGhostVisible);
            Assert.Null(view.DropTargetRow);
            Assert.False(view.IsDropIndicatorVisible);
            Assert.Equal(["alpha", "bravo", "charlie"], BlockTexts(editor));
            Assert.Equal(0, editor.State.History.UndoCount);
            touch.Dispose();
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NonTextBlockGhostShowsSemanticIconAndLabel()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.NonTextBlock(BlockTypes.Divider),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "bravo"));
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(
            document,
            new NodePath(0),
            0,
            width: 411,
            height: 600,
            longPressScheduler: scheduler);
        try
        {
            var divider = Assert.IsType<DividerBlockViewModel>(editor.Blocks[1]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, divider);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Bottom - 6d);
            var start = WindowPoint(view, window, startInView);
            var drop = WindowPoint(view, window, dropPoint);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            scheduler.Fire();
            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.True(view.IsDragGhostVisible);
            Assert.Equal("Divider", view.DragGhostText.Text);
            var icon = view.DragGhost.GetVisualDescendants()
                .OfType<Icon>()
                .Single(candidate => candidate.Classes.Contains("drag-ghost-icon"));
            Assert.Equal("divider", icon.IconKey);

            window.TouchEnd(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.Equal([BlockTypes.Paragraph, BlockTypes.Paragraph, BlockTypes.Divider],
                editor.State.Document.Root.Children.Select(node => node.Type));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LongPressReleaseOnDividerFallsBackWithoutSelectionOrDrag()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.NonTextBlock(BlockTypes.Divider),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "bravo"));
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(
            document,
            new NodePath(0),
            0,
            width: 411,
            height: 600,
            longPressScheduler: scheduler);
        try
        {
            var divider = Assert.IsType<DividerBlockViewModel>(editor.Blocks[1]);
            var selection = editor.Selection;
            Assert.NotNull(selection);
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, divider);
            var start = WindowPoint(view, window, startInView);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            Assert.True(scheduler.HasPending);
            scheduler.Fire();
            window.TouchEnd(touch, start, RawInputModifiers.None);
            Pump(window);

            Assert.Equal(selection, editor.Selection);
            Assert.False(view.Surface.TryGetSelectionHandleCenters(out _, out _));
            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.IsBlockDragActive);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.Equal(BlockTypes.Divider, editor.State.Document.Root.Children[1].Type);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EmptyParagraphLongPressDragShowsEmptyBlockGhostAndMoves()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, string.Empty),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "bravo"));
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(
            document,
            new NodePath(0),
            0,
            width: 411,
            height: 600,
            longPressScheduler: scheduler);
        try
        {
            var empty = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, empty);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Bottom - 6d);
            var start = WindowPoint(view, window, startInView);
            var drop = WindowPoint(view, window, dropPoint);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            scheduler.Fire();
            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.True(view.IsDragGhostVisible);
            Assert.Equal("Empty block", view.DragGhostText.Text);

            window.TouchEnd(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.Equal(["alpha", "bravo", string.Empty], BlockTexts(editor));
            Assert.Equal(new NodePath(2), editor.Selection!.Start.Path);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EditorSwapMidLongPressDragCancelsDragWithoutMutation()
    {
        var scheduler = new FakeLongPressScheduler();
        var (window, view, firstEditor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            width: 411,
            height: 740,
            longPressScheduler: scheduler);
        var secondEditor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "other")),
            new NodePath(0),
            0);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(firstEditor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(firstEditor.Blocks[2]);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, source);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Top + 8d);
            var start = WindowPoint(view, window, startInView);
            var drop = WindowPoint(view, window, dropPoint);
            var touch = window.TouchBegin(start, RawInputModifiers.None);
            scheduler.Fire();
            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.True(view.IsDragGhostVisible);

            view.Editor = secondEditor;
            window.UpdateLayout();

            Assert.False(view.IsDragGhostVisible);
            Assert.Null(view.DropTargetRow);
            Assert.False(view.IsDropIndicatorVisible);
            Assert.False(view.IsBlockDragActive);
            Assert.Equal(["alpha", "bravo", "charlie"], BlockTexts(firstEditor));
            Assert.Equal(["other"], BlockTexts(secondEditor));
            Assert.Equal(0, firstEditor.State.History.UndoCount);
            touch.Dispose();
        }
        finally
        {
            window.Close();
            firstEditor.Dispose();
            secondEditor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DeletingSourceBlockMidLongPressDragCancelsDragAndHidesGhost()
    {
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            width: 411,
            height: 740,
            longPressScheduler: scheduler);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, source);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Top + 8d);
            var start = WindowPoint(view, window, startInView);
            var drop = WindowPoint(view, window, dropPoint);
            var touch = window.TouchBegin(start, RawInputModifiers.None);
            scheduler.Fire();
            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.True(view.IsDragGhostVisible);

            editor.DeleteBlock(source.Path);
            window.UpdateLayout();

            Assert.False(view.IsDragGhostVisible);
            Assert.Null(view.DropTargetRow);
            Assert.False(view.IsDropIndicatorVisible);
            Assert.False(view.IsBlockDragActive);
            Assert.Equal(["bravo", "charlie"], BlockTexts(editor));
            Assert.Equal(1, editor.State.History.UndoCount);
            touch.Dispose();
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NestedColumnChildLongPressDragMovesChildWithinColumn()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "before"),
            new Node(
                BlockTypes.ColumnList,
                children:
                [
                    new Node(
                        BlockTypes.Column,
                        children:
                        [
                            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "left one"),
                            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "left two"),
                        ]),
                    new Node(
                        BlockTypes.Column,
                        children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "right")]),
                ]));
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(
            document,
            new NodePath(1, 0, 0),
            0,
            width: 411,
            height: 800,
            longPressScheduler: scheduler);
        try
        {
            var columnList = Assert.IsType<ColumnListBlockViewModel>(editor.Blocks[1]);
            var leftColumn = Assert.IsType<ColumnBlockViewModel>(columnList.Children[0]);
            var first = Assert.IsType<ParagraphBlockViewModel>(leftColumn.Children[0]);
            var second = Assert.IsType<ParagraphBlockViewModel>(leftColumn.Children[1]);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, second);
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, first);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Bottom - 4d);
            var start = WindowPoint(view, window, startInView);
            var drop = WindowPoint(view, window, dropPoint);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            Assert.True(scheduler.HasPending);
            scheduler.Fire();
            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.True(view.IsDragGhostVisible);
            Assert.Equal("left one", view.DragGhostText.Text);
            Assert.True(view.IsDropIndicatorVisible);

            window.TouchEnd(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();

            var movedList = Assert.IsType<ColumnListBlockViewModel>(editor.Blocks[1]);
            var movedColumn = Assert.IsType<ColumnBlockViewModel>(movedList.Children[0]);
            Assert.Equal(
                ["left two", "left one"],
                movedColumn.Children.Select(block => Assert.IsAssignableFrom<TextBlockViewModel>(block).Content.Text));
            Assert.Equal(new NodePath(1, 0, 1), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);
            Assert.Equal(1, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LongPressOnColumnContainerGapDoesNothing()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "before"),
            new Node(
                BlockTypes.ColumnList,
                children:
                [
                    new Node(
                        BlockTypes.Column,
                        children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "left")]),
                    new Node(
                        BlockTypes.Column,
                        children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "right")]),
                ]));
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(
            document,
            new NodePath(1, 0, 0),
            0,
            width: 411,
            height: 800,
            longPressScheduler: scheduler);
        try
        {
            var panel = Assert.Single(view.Surface.GetVisualDescendants().OfType<ColumnListPanel>());
            var panelRect = BlockOverlayTestSupport.ControlRectInView(view, panel);
            var gapPointInView = new Point(panelRect.Center.X, panelRect.Top + panelRect.Height / 2d);
            Assert.Null(view.Surface.HitTestBlock(
                view.TranslatePoint(gapPointInView, view.Surface)!.Value));
            var selection = editor.Selection;
            Assert.NotNull(selection);
            int requests = 0;
            view.Surface.TouchBlockDragRequested += (_, _) => requests++;

            var gapWindow = WindowPoint(view, window, gapPointInView);
            using var touch = window.TouchBegin(gapWindow, RawInputModifiers.None);
            Assert.True(scheduler.HasPending);
            scheduler.Fire();
            window.TouchMove(
                touch,
                WindowPoint(view, window, new Point(gapPointInView.X, gapPointInView.Y - 60d)),
                RawInputModifiers.None);
            window.TouchEnd(
                touch,
                WindowPoint(view, window, new Point(gapPointInView.X, gapPointInView.Y - 60d)),
                RawInputModifiers.None);
            Pump(window);

            Assert.Equal(0, requests);
            Assert.Equal(selection, editor.Selection);
            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.IsBlockDragActive);
            Assert.False(view.Surface.TryGetSelectionHandleCenters(out _, out _));
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void InteractiveTodoCheckBoxStillWorksAndDoesNotLiftBlock()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "hello"),
            BlockTestSupport.TextBlock(
                BlockTypes.TodoList,
                "task",
                BlockTestSupport.Attrs((AttributeKeys.Checked, false))));
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(
            document,
            new NodePath(0),
            2,
            width: 411,
            height: 740,
            longPressScheduler: scheduler);
        try
        {
            var checkBox = Assert.Single(view.Surface.GetVisualDescendants().OfType<CheckBox>());
            var center = new Point(checkBox.Bounds.Width / 2d, checkBox.Bounds.Height / 2d);
            var checkInWindow = checkBox.TranslatePoint(center, window);
            Assert.NotNull(checkInWindow);
            var selection = editor.Selection;
            using var touch = window.TouchBegin(checkInWindow!.Value, RawInputModifiers.None);
            Assert.Equal(0, scheduler.ScheduleCount);
            Assert.False(scheduler.HasPending);
            scheduler.Fire();
            window.TouchEnd(touch, checkInWindow.Value, RawInputModifiers.None);
            Pump(window);

            var todo = Assert.IsType<TodoBlockViewModel>(editor.Blocks[1]);
            Assert.True(todo.IsChecked);
            Assert.Equal(selection, editor.Selection);
            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.IsBlockDragActive);
            Assert.False(view.Surface.TryGetSelectionHandleCenters(out _, out _));
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Equal(BlockTypes.TodoList, editor.State.Document.Root.Children[1].Type);
            Assert.Equal("task", editor.State.Document.Root.Children[1].Delta!.PlainText);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchTapDoesNotCreateAnyDragGrip()
    {
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo"],
            width: 411,
            height: 740,
            longPressScheduler: scheduler);
        try
        {
            var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var tapPoint = BlockCenterInView(view, first);
            var windowPoint = WindowPoint(view, window, tapPoint);
            using var touch = window.TouchBegin(windowPoint, RawInputModifiers.None);
            window.TouchEnd(touch, windowPoint, RawInputModifiers.None);
            Pump(window);

            Assert.False(scheduler.HasPending);
            Assert.False(view.IsGutterVisible);
            Assert.False(view.IsDragGhostVisible);
            Assert.DoesNotContain(
                view.GetVisualDescendants().OfType<Control>(),
                control => control.Classes.Contains("touch-drag-handle")
                    || control.Classes.Contains("touch-drag-overlay"));
            Assert.DoesNotContain(
                view.GetVisualDescendants().OfType<Button>(),
                button => AutomationProperties.GetName(button) == "Drag to move");
            Assert.NotNull(editor.Selection);
            Assert.True(editor.Selection!.IsCollapsed);
            Assert.False(view.Surface.TryGetSelectionHandleCenters(out _, out _));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NormalTouchScrollStillWorksWithoutDragGrip()
    {
        var lines = new string[60];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i}";
        }

        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            lines,
            width: 411,
            height: 300,
            longPressScheduler: scheduler);
        try
        {
            var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var tapInView = BlockCenterInView(view, first);
            var tapWindow = WindowPoint(view, window, tapInView);
            using (var tap = window.TouchBegin(tapWindow, RawInputModifiers.None))
            {
                window.TouchEnd(tap, tapWindow, RawInputModifiers.None);
            }

            Pump(window);
            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            var selection = editor.Selection;
            var startView = BlockOverlayTestSupport.BlockCenterInView(view, editor.Blocks[1]);
            var start = WindowPoint(view, window, startView);
            var endView = new Point(startView.X + 4d, startView.Y - 70d);
            var end = WindowPoint(view, window, endView);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            window.TouchMove(touch, end, RawInputModifiers.None);
            window.TouchEnd(touch, end, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.InRange(scrollViewer.Offset.Y, 69d, 71d);
            Assert.Equal(selection, editor.Selection);
            Assert.False(view.IsDragGhostVisible);
            Assert.Null(view.DropTargetRow);
            Assert.False(view.IsBlockDragActive);
            Assert.Equal(["row 0", "row 1", "row 2"], BlockTexts(editor).Take(3).ToArray());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LongPressDragRightNestsBlockIntoChildWithPlaceholderGuideAndUndo()
    {
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            width: 411,
            height: 740,
            longPressScheduler: scheduler);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var sourceRect = BlockOverlayTestSupport.BlockRectInView(view, source);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var targetRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(target));
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, source);
            var dropPoint = new Point(targetRect.Left + 60d, targetRect.Top + 8d);
            var start = WindowPoint(view, window, startInView);
            var drop = WindowPoint(view, window, dropPoint);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            Assert.True(scheduler.HasPending);
            scheduler.Fire();
            TouchMove(window, view, touch, dropPoint);

            AssertDragStartedForSource(view, source);
            Assert.Same(targetRow, view.DropTargetRow);
            Assert.Equal(BlockDropIntent.Into, view.DropIntent);
            Assert.True(view.IsDropIndicatorVisible);
            Assert.True(view.IsDropPlaceholderVisible);
            Assert.True(view.IsDropGuideVisible);
            Assert.Equal(targetRect.Left + 32d, view.DropIndentX, precision: 1);
            Assert.Equal(targetRect.Width - 32d, view.DropPlaceholderWidth, precision: 1);
            var indicatorRect = BlockOverlayTestSupport.ControlRectInView(view, targetRow.DropIndicator);
            Assert.Equal(targetRect.Left + 32d, indicatorRect.Left, precision: 1);
            Assert.Equal(targetRect.Width - 32d, indicatorRect.Width, precision: 1);
            Assert.Equal(targetRect.Bottom, indicatorRect.Top, precision: 1);
            var placeholderRect = BlockOverlayTestSupport.ControlRectInView(view, targetRow.DropPlaceholder);
            Assert.Equal(targetRect.Left + 32d, placeholderRect.Left, precision: 1);
            Assert.Equal(targetRect.Width - 32d, placeholderRect.Width, precision: 1);
            Assert.Equal(sourceRect.Height, placeholderRect.Height, precision: 1);
            var guideRect = BlockOverlayTestSupport.ControlRectInView(view, targetRow.DropGuide);
            Assert.Equal(targetRect.Left + 32d, guideRect.Left, precision: 1);

            window.TouchEnd(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.False(view.IsDropIndicatorVisible);
            Assert.Null(view.DropTargetRow);
            Assert.Equal(["bravo", "charlie"], BlockTexts(editor));
            var movedParent = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var moved = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(movedParent.Children));
            Assert.Equal("alpha", moved.Content.Text);
            Assert.Equal(new NodePath(1, 0), moved.Path);
            Assert.Equal(1, moved.Depth);
            Assert.Equal(new NodePath(1, 0), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.True(view.IsDropHighlightVisible);
            Assert.Same(view.Surface.FindBlockRow(moved), view.DropHighlightRow);

            editor.UndoCommand.Execute(null);
            window.UpdateLayout();
            Assert.Equal(["alpha", "bravo", "charlie"], BlockTexts(editor));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LongPressDragLeftOutdentsNestedChildAfterAncestor()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.Paragraph,
                "parent",
                children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "child")]),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "tail"));
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(
            document,
            new NodePath(0, 0),
            0,
            width: 411,
            height: 740,
            longPressScheduler: scheduler);
        try
        {
            var parentBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var childBlock = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(parentBlock.Children));
            var parentRect = BlockOverlayTestSupport.BlockRectInView(view, parentBlock);
            var childRect = BlockOverlayTestSupport.BlockRectInView(view, childBlock);
            var parentRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(parentBlock));
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, childBlock);
            var dropPoint = new Point(parentRect.Left + 4d, childRect.Center.Y);
            var start = WindowPoint(view, window, startInView);
            var drop = WindowPoint(view, window, dropPoint);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            Assert.True(scheduler.HasPending);
            scheduler.Fire();
            TouchMove(window, view, touch, dropPoint);

            AssertDragStartedForSource(view, childBlock);
            Assert.Same(parentRow, view.DropTargetRow);
            Assert.Same(parentBlock, view.DropTargetBlock);
            Assert.Equal(BlockDropIntent.After, view.DropIntent);
            Assert.True(view.IsDropIndicatorVisible);
            Assert.False(view.IsDropGuideVisible);
            Assert.Equal(parentRect.Left, view.DropIndentX, precision: 1);
            Assert.Equal(parentRect.Width, view.DropPlaceholderWidth, precision: 1);
            var indicatorRect = BlockOverlayTestSupport.ControlRectInView(view, parentRow.DropIndicator);
            Assert.Equal(parentRect.Left, indicatorRect.Left, precision: 1);
            Assert.Equal(parentRect.Width, indicatorRect.Width, precision: 1);
            Assert.Equal(parentRect.Bottom, indicatorRect.Top, precision: 1);
            Assert.True(indicatorRect.Left < childRect.Left - 10d);

            window.TouchEnd(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.Equal(["parent", "child", "tail"], BlockTexts(editor));
            Assert.Empty(Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]).Children);
            var moved = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            Assert.Equal("child", moved.Content.Text);
            Assert.Equal(new NodePath(1), moved.Path);
            Assert.Equal(0, moved.Depth);
            Assert.Equal(new NodePath(1), editor.Selection!.Start.Path);
            Assert.Equal(1, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    private static Point BlockCenterInView(UnieditorView view, BlockViewModel block)
    {
        return BlockOverlayTestSupport.BlockCenterInView(view, block);
    }
}
