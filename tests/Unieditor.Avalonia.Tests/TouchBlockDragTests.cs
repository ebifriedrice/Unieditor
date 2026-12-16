using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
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

    private static void TouchTap(Window window, UnieditorView view, Point pointInView)
    {
        var point = WindowPoint(view, window, pointInView);
        using var touch = window.TouchBegin(point, RawInputModifiers.None);
        window.TouchEnd(touch, point, RawInputModifiers.None);
        window.UpdateLayout();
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

    private static Point TapBlockWithTouch(Window window, UnieditorView view, BlockViewModel block)
    {
        TouchTap(window, view, BlockOverlayTestSupport.BlockCenterInView(view, block));
        Assert.True(view.IsTouchDragHandleVisible);
        Assert.Same(block, view.TouchDragHandleBlock);
        return BlockOverlayTestSupport.ControlRectInView(view, view.TouchDragHandle).Center;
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

    [AvaloniaFact]
    public void TouchDragHandleMovesBlockBeforeTargetWithGhostAndSingleUndo()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            width: 411,
            height: 740);
        try
        {
            Assert.False(view.IsTouchDragHandleVisible);
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var handleCenter = TapBlockWithTouch(window, view, source);

            var handleRect = BlockOverlayTestSupport.ControlRectInView(view, view.TouchDragHandle);
            Assert.InRange(handleRect.Width, 32d, 36d);
            Assert.Equal("Drag to move", AutomationProperties.GetName(view.TouchDragHandle));
            var sourceRect = BlockOverlayTestSupport.BlockRectInView(view, source);
            Assert.True(handleRect.Left < sourceRect.Left);
            Assert.True(view.TouchDragHandleOverlay.IsVisible);

            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 100d, targetRect.Top + 8d);
            var sourceView = Assert.IsAssignableFrom<Control>(view.Surface.FindBlockView(source));
            var start = WindowPoint(view, window, handleCenter);
            var drop = WindowPoint(view, window, dropPoint);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            Assert.False(view.IsDragGhostVisible);
            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.Contains("drag-source", sourceView.Classes);
            Assert.InRange(sourceView.Opacity, 0.5d, 0.7d);
            Assert.True(view.IsDragGhostVisible);
            Assert.True(view.DragGhostOverlay.IsVisible);
            Assert.True(view.DragGhost.IsVisible);
            Assert.Equal("alpha", view.DragGhostText.Text);
            Assert.True(view.DropOverlay.IsVisible);
            Assert.True(view.DropIndicator.IsVisible);
            Assert.False(view.IsTouchDragHandleVisible);
            Assert.False(view.IsGutterVisible);
            var indicatorRect = BlockOverlayTestSupport.ControlRectInView(view, view.DropIndicator);
            Assert.Equal(targetRect.Left, indicatorRect.Left, precision: 1);
            Assert.Equal(targetRect.Width, indicatorRect.Width, precision: 1);
            Assert.Equal(targetRect.Top, indicatorRect.Top, precision: 1);
            Assert.Equal(2d, indicatorRect.Height, precision: 1);
            RequireInsideView(view, view.DragGhost);
            Assert.Equal(["alpha", "bravo", "charlie"], BlockTexts(editor));
            Assert.Equal(0, editor.State.History.UndoCount);

            window.TouchEnd(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.DoesNotContain("drag-source", sourceView.Classes);
            Assert.Equal(1d, sourceView.Opacity, precision: 2);
            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.DropOverlay.IsVisible);
            Assert.False(view.DropIndicator.IsVisible);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(["bravo", "alpha", "charlie"], BlockTexts(editor));
            Assert.NotNull(editor.Selection);
            Assert.Equal(new NodePath(1), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.True(view.IsTouchDragHandleVisible);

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
    public void TouchDragBelowMidpointDropsAfterTarget()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            width: 411,
            height: 740);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var handleCenter = TapBlockWithTouch(window, view, source);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 100d, targetRect.Bottom - 6d);
            var start = WindowPoint(view, window, handleCenter);
            var drop = WindowPoint(view, window, dropPoint);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.True(view.DropIndicator.IsVisible);
            Assert.Equal(
                targetRect.Bottom,
                BlockOverlayTestSupport.ControlRectInView(view, view.DropIndicator).Top,
                precision: 1);

            window.TouchEnd(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.Equal(["bravo", "charlie", "alpha"], BlockTexts(editor));
            Assert.Equal(new NodePath(2), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);
            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.DropOverlay.IsVisible);
            Assert.False(view.DropIndicator.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void GhostFollowsFingerAndStaysWithinViewportWithoutInterceptingHitTesting()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie", "delta", "echo"],
            width: 411,
            height: 600);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var handleCenter = TapBlockWithTouch(window, view, source);
            var start = WindowPoint(view, window, handleCenter);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);

            TouchMove(window, view, touch, new Point(view.Bounds.Width - 2d, view.Bounds.Height - 2d));
            Assert.True(view.IsDragGhostVisible);
            var bottomRightGhost = RequireInsideView(view, view.DragGhost);
            Assert.False(view.DragGhostOverlay.IsHitTestVisible);
            Assert.False(view.DragGhost.IsHitTestVisible);

            TouchMove(window, view, touch, new Point(2d, 2d));
            Assert.True(view.IsDragGhostVisible);
            var topLeftGhost = RequireInsideView(view, view.DragGhost);
            Assert.True(topLeftGhost.Center.Y < bottomRightGhost.Center.Y - 10d);
            Assert.True(topLeftGhost.Center.X < bottomRightGhost.Center.X - 10d);
            Assert.Equal(["alpha", "bravo", "charlie", "delta", "echo"], BlockTexts(editor));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchDragAutoScrollsNearViewportEdges()
    {
        var lines = new string[60];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i}";
        }

        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            lines,
            width: 411,
            height: 320);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var handleCenter = TapBlockWithTouch(window, view, source);
            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            Assert.Equal(0d, scrollViewer.Offset.Y);
            var start = WindowPoint(view, window, handleCenter);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);

            var viewportTopInView = view.Surface.TranslatePoint(default, view)!.Value.Y;
            var viewportBottomInView = view.Surface.TranslatePoint(
                new Point(0d, view.Surface.Bounds.Height),
                view)!.Value.Y;
            TouchMove(window, view, touch, new Point(view.Bounds.Width / 2d, viewportBottomInView - 6d));
            Assert.True(scrollViewer.Offset.Y > 0d, $"offset {scrollViewer.Offset.Y}");
            Assert.True(view.IsDragGhostVisible);
            var afterDown = scrollViewer.Offset.Y;

            TouchMove(window, view, touch, new Point(view.Bounds.Width / 2d + 4d, viewportBottomInView - 10d));
            Assert.True(scrollViewer.Offset.Y > afterDown, $"{scrollViewer.Offset.Y} vs {afterDown}");
            var afterSecond = scrollViewer.Offset.Y;

            TouchMove(window, view, touch, new Point(view.Bounds.Width / 2d, viewportTopInView + 6d));
            Assert.True(scrollViewer.Offset.Y < afterSecond, $"{scrollViewer.Offset.Y} vs {afterSecond}");
            RequireInsideView(view, view.DragGhost);

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.DropOverlay.IsVisible);
            Assert.False(view.DropIndicator.IsVisible);
            Assert.Equal("row 0", BlockTexts(editor)[0]);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CaptureLossCancelsTouchDragWithoutMutation()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            width: 411,
            height: 740);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var handleCenter = TapBlockWithTouch(window, view, source);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 100d, targetRect.Top + 8d);
            var sourceView = Assert.IsAssignableFrom<Control>(view.Surface.FindBlockView(source));
            var start = WindowPoint(view, window, handleCenter);
            var drop = WindowPoint(view, window, dropPoint);
            var touch = window.TouchBegin(start, RawInputModifiers.None);
            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.True(view.IsDragGhostVisible);
            Assert.True(view.DropIndicator.IsVisible);

            touch.Dispose();
            window.UpdateLayout();

            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.DropOverlay.IsVisible);
            Assert.False(view.DropIndicator.IsVisible);
            Assert.DoesNotContain("drag-source", sourceView.Classes);
            Assert.Equal(["alpha", "bravo", "charlie"], BlockTexts(editor));
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.True(view.IsTouchDragHandleVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReadOnlyEditorHidesTouchDragHandleAndBlocksDrag()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            width: 411,
            height: 740);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var handleCenter = TapBlockWithTouch(window, view, source);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 100d, targetRect.Top + 8d);

            editor.IsEditable = false;
            window.UpdateLayout();

            Assert.False(view.IsTouchDragHandleVisible);
            Assert.False(view.TouchDragHandleOverlay.IsVisible);

            var start = WindowPoint(view, window, handleCenter);
            var drop = WindowPoint(view, window, dropPoint);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.TouchDragHandleOverlay.IsVisible);
            window.TouchEnd(touch, drop, RawInputModifiers.None);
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
    public void NonTextBlockGhostShowsSemanticIconAndLabel()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.NonTextBlock(BlockTypes.Divider),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "bravo"));
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(
            document,
            new NodePath(0),
            0,
            width: 411,
            height: 600);
        try
        {
            var divider = Assert.IsType<DividerBlockViewModel>(editor.Blocks[1]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var handleCenter = TapBlockWithTouch(window, view, divider);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 100d, targetRect.Bottom - 6d);
            var start = WindowPoint(view, window, handleCenter);
            var drop = WindowPoint(view, window, dropPoint);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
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
    public void EditorSwapMidDragCancelsDragWithoutMutation()
    {
        var (window, view, firstEditor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            width: 411,
            height: 740);
        var secondEditor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "other")),
            new NodePath(0),
            0);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(firstEditor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(firstEditor.Blocks[2]);
            var handleCenter = TapBlockWithTouch(window, view, source);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 100d, targetRect.Top + 8d);
            var start = WindowPoint(view, window, handleCenter);
            var drop = WindowPoint(view, window, dropPoint);
            var touch = window.TouchBegin(start, RawInputModifiers.None);
            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.True(view.IsDragGhostVisible);

            view.Editor = secondEditor;
            window.UpdateLayout();

            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.DropOverlay.IsVisible);
            Assert.False(view.IsTouchDragHandleVisible);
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
    public void DeletingSourceBlockMidDragCancelsDragAndHidesGhost()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            width: 411,
            height: 740);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var handleCenter = TapBlockWithTouch(window, view, source);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 100d, targetRect.Top + 8d);
            var start = WindowPoint(view, window, handleCenter);
            var drop = WindowPoint(view, window, dropPoint);
            var touch = window.TouchBegin(start, RawInputModifiers.None);
            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.True(view.IsDragGhostVisible);

            editor.DeleteBlock(source.Path);
            window.UpdateLayout();

            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.DropOverlay.IsVisible);
            Assert.False(view.DropIndicator.IsVisible);
            Assert.False(view.IsTouchDragHandleVisible);
            Assert.Equal(["bravo", "charlie"], BlockTexts(editor));
            touch.Dispose();
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchDragHandleIsTouchOnlyAndHidesDuringTextSelection()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["hello world", "second line", "third line"],
            width: 411,
            height: 740);
        try
        {
            var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            Assert.False(view.IsTouchDragHandleVisible);
            BlockOverlayTestSupport.MoveMouse(
                window,
                view,
                BlockOverlayTestSupport.BlockCenterInView(view, first));
            Assert.False(view.IsTouchDragHandleVisible);

            var tapPoint = BlockOverlayTestSupport.BlockCenterInView(view, first);
            TouchTap(window, view, tapPoint);
            Assert.True(view.IsTouchDragHandleVisible);
            Assert.Same(first, view.TouchDragHandleBlock);

            BlockOverlayTestSupport.MoveMouse(window, view, tapPoint);
            Assert.False(view.IsTouchDragHandleVisible);

            var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var secondTapPoint = BlockOverlayTestSupport.BlockCenterInView(view, second);
            TouchTap(window, view, secondTapPoint);
            Assert.True(view.IsTouchDragHandleVisible);
            Assert.Same(second, view.TouchDragHandleBlock);

            TouchTap(window, view, secondTapPoint);
            Assert.NotNull(editor.Selection);
            Assert.False(editor.Selection!.IsCollapsed);
            Assert.True(view.Surface.TryGetSelectionHandleCenters(out _, out _));
            Assert.False(view.IsTouchDragHandleVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void OpeningBlockInsertMenuHidesTouchDragHandleAndClosingRestoresIt()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo"],
            width: 411,
            height: 740);
        try
        {
            var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            TapBlockWithTouch(window, view, first);
            Assert.True(view.IsTouchDragHandleVisible);

            var menu = new Unieditor.ViewModels.Menus.BlockInsertMenuViewModel(
                Unieditor.ViewModels.Menus.BlockMenuCatalog.CreateDefault());
            Assert.True(view.ShowBlockInsertMenu(
                menu,
                new Rect(10d, 10d, 1d, 1d),
                _ => { }));
            window.UpdateLayout();
            Assert.True(view.IsBlockInsertMenuOpen);
            Assert.False(view.IsTouchDragHandleVisible);

            view.HideBlockInsertMenu();
            window.UpdateLayout();
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.True(view.IsTouchDragHandleVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NormalTouchScrollStillWorksAfterShowingTouchDragHandle()
    {
        var lines = new string[60];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i}";
        }

        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            lines,
            width: 411,
            height: 300);
        try
        {
            var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            TapBlockWithTouch(window, view, first);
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
            Assert.False(view.DropOverlay.IsVisible);
            Assert.Equal(["row 0", "row 1", "row 2"], BlockTexts(editor).Take(3).ToArray());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
