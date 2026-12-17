using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class CursorStateTests
{
    private static Document MixedDocument()
    {
        return BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.TextBlock(BlockTypes.Heading, "heading", BlockTestSupport.Attrs((AttributeKeys.Level, 1))),
            BlockTestSupport.TextBlock(BlockTypes.BulletedList, "bullet"),
            BlockTestSupport.TextBlock(BlockTypes.NumberedList, "numbered"),
            BlockTestSupport.TextBlock(BlockTypes.TodoList, "todo", BlockTestSupport.Attrs((AttributeKeys.Checked, false))),
            BlockTestSupport.TextBlock(BlockTypes.Quote, "quote"),
            BlockTestSupport.TextBlock(BlockTypes.Code, "code"),
            BlockTestSupport.TextBlock(BlockTypes.Callout, "callout"),
            BlockTestSupport.TextBlock(BlockTypes.Divider, ""));
    }

    private static (Window Window, UnieditorView View, EditorViewModel Editor) ShowMixed()
    {
        var document = MixedDocument();
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, 920, 800);
        window.UpdateLayout();
        InputTestSupport.FocusSurface(view.Surface);
        return (window, view, editor);
    }

    private static void MoveOverLine(Window window, UnieditorView view, TextBlockViewModel block)
    {
        var line = Assert.IsType<RichTextLine>(view.Surface.FindLine(block));
        var local = new Point(
            Math.Max(4d, line.Bounds.Width * 0.25),
            Math.Max(4d, line.Bounds.Height * 0.5));
        var inSurface = line.TranslatePoint(local, view.Surface);
        Assert.NotNull(inSurface);
        var inView = view.Surface.TranslatePoint(inSurface!.Value, view);
        Assert.NotNull(inView);
        BlockOverlayTestSupport.MoveMouse(window, view, inView!.Value);
    }

    private static void MoveOverBlock(Window window, UnieditorView view, BlockViewModel block)
    {
        var rect = BlockOverlayTestSupport.BlockRectInView(view, block);
        BlockOverlayTestSupport.MoveMouse(window, view, rect.Center);
    }

    private static void AssertCursorKind(UnieditorView view, EditorCursorKind kind)
    {
        Assert.Equal(kind, view.SurfaceCursorKind);
        Assert.Equal(kind, view.Surface.CurrentCursorKind);
        if (kind != EditorCursorKind.IBeam)
        {
            Assert.False(view.Surface.IsTextCursorActive);
        }
    }

    [AvaloniaFact]
    public void EditableTextBlocksShowIBeamWhileNonTextChromeShowsArrow()
    {
        var (window, view, editor) = ShowMixed();
        try
        {
            var textBlocks = editor.EnumerateBlocks().OfType<TextBlockViewModel>().ToList();
            Assert.Equal(8, textBlocks.Count);
            foreach (var block in textBlocks)
            {
                MoveOverLine(window, view, block);
                AssertCursorKind(view, EditorCursorKind.IBeam);
                Assert.True(view.Surface.IsTextCursorActive);
                Assert.Same(EditorCursors.IBeam, view.Surface.Cursor);
            }

            var divider = Assert.IsType<DividerBlockViewModel>(editor.EnumerateBlocks().Last());
            MoveOverBlock(window, view, divider);
            AssertCursorKind(view, EditorCursorKind.Arrow);
            Assert.Same(EditorCursors.Arrow, view.Surface.Cursor);

            // Blank chrome below the content is not text.
            BlockOverlayTestSupport.MoveMouse(
                window,
                view,
                new Point(view.Bounds.Width - 12d, view.Bounds.Height - 12d));
            AssertCursorKind(view, EditorCursorKind.Arrow);
            Assert.Same(EditorCursors.Arrow, view.Surface.Cursor);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReadOnlyEditorAndEditorReplacementResetSurfaceCursorToArrow()
    {
        var (window, view, editor) = ShowMixed();
        try
        {
            var paragraph = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            MoveOverLine(window, view, paragraph);
            AssertCursorKind(view, EditorCursorKind.IBeam);

            editor.IsEditable = false;
            window.UpdateLayout();
            AssertCursorKind(view, EditorCursorKind.Arrow);
            Assert.Same(EditorCursors.Arrow, view.Surface.Cursor);

            MoveOverLine(window, view, paragraph);
            AssertCursorKind(view, EditorCursorKind.Arrow);

            editor.IsEditable = true;
            window.UpdateLayout();
            AssertCursorKind(view, EditorCursorKind.IBeam);

            var replacement = BlockTestSupport.EditorAt(
                BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "replacement")),
                new NodePath(0),
                0);
            try
            {
                view.Editor = replacement;
                window.UpdateLayout();
                AssertCursorKind(view, EditorCursorKind.Arrow);
                Assert.Same(EditorCursors.Arrow, view.Surface.Cursor);
            }
            finally
            {
                replacement.Dispose();
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void InteractiveChildrenKeepOwnCursorsAndGutterButtonsUseHandAndGrab()
    {
        var (window, view, editor) = ShowMixed();
        try
        {
            var paragraph = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            MoveOverLine(window, view, paragraph);
            AssertCursorKind(view, EditorCursorKind.IBeam);

            var checkBox = Assert.Single(view.Surface.GetVisualDescendants().OfType<CheckBox>());
            var checkPoint = checkBox.TranslatePoint(
                new Point(checkBox.Bounds.Width / 2d, checkBox.Bounds.Height / 2d),
                view);
            Assert.NotNull(checkPoint);
            BlockOverlayTestSupport.MoveMouse(window, view, checkPoint!.Value);
            AssertCursorKind(view, EditorCursorKind.Arrow);
            Assert.Equal("Hand", checkBox.Cursor?.ToString());

            BlockOverlayTestSupport.HoverBlock(window, view, paragraph);
            Assert.Equal("Hand", view.GutterPlusButton.Cursor?.ToString());
            Assert.Same(EditorCursors.Grab, view.GutterDragHandle.Cursor);

            var plusRect = BlockOverlayTestSupport.ControlRectInView(view, view.GutterPlusButton);
            BlockOverlayTestSupport.MoveMouse(window, view, plusRect.Center);
            AssertCursorKind(view, EditorCursorKind.Arrow);
            Assert.Equal("Hand", view.GutterPlusButton.Cursor?.ToString());

            var dragRect = BlockOverlayTestSupport.ControlRectInView(view, view.GutterDragHandle);
            BlockOverlayTestSupport.MoveMouse(window, view, dragRect.Center);
            Assert.Same(EditorCursors.Grab, view.GutterDragHandle.Cursor);
            Assert.False(view.IsBlockDragActive);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SystemCursorModeUsesPlatformCursorsAndFallsBackSafely()
    {
        Assert.False(EditorCursors.UseCustomCursors);
        Assert.NotNull(EditorCursors.Arrow);
        Assert.NotNull(EditorCursors.IBeam);
        Assert.NotNull(EditorCursors.Hand);
        Assert.NotNull(EditorCursors.Pointer);
        Assert.NotNull(EditorCursors.Grab);
        Assert.NotNull(EditorCursors.Grabbing);
        Assert.NotNull(EditorCursors.ResizeHorizontal);
        Assert.Same(EditorCursors.Hand, EditorCursors.Pointer);
        Assert.Same(EditorCursors.Hand, EditorCursors.Grab);
        Assert.Same(EditorCursors.Hand, EditorCursors.Grabbing);
        Assert.Same(EditorCursors.Grab, EditorCursors.Grab);
        Assert.Same(EditorCursors.Grabbing, EditorCursors.Grabbing);
        Assert.False(EditorCursors.ArrowUsesCustomBitmap);
        Assert.False(EditorCursors.IBeamUsesCustomBitmap);
        Assert.False(EditorCursors.HandUsesCustomBitmap);
        Assert.False(EditorCursors.GrabUsesCustomBitmap);
        Assert.False(EditorCursors.GrabbingUsesCustomBitmap);
        Assert.False(EditorCursors.ResizeHorizontalUsesCustomBitmap);
        Assert.Equal("Arrow", EditorCursors.Arrow?.ToString());
        Assert.Equal("Ibeam", EditorCursors.IBeam?.ToString());
        Assert.Equal("Hand", EditorCursors.Hand?.ToString());
        Assert.Equal("Hand", EditorCursors.Grab?.ToString());
        Assert.Equal("Hand", EditorCursors.Grabbing?.ToString());
        Assert.Equal("SizeWestEast", EditorCursors.ResizeHorizontal?.ToString());
        Assert.NotSame(EditorCursors.IBeam, EditorCursors.Arrow);
        Assert.NotSame(EditorCursors.Hand, EditorCursors.Arrow);
        Assert.NotSame(EditorCursors.Hand, EditorCursors.ResizeHorizontal);
        Assert.NotEqual(EditorCursors.GrabHotspot, EditorCursors.GrabbingHotspot);

        var failed = EditorCursors.CreateCustomOrFallbackValue(
            () => throw new InvalidOperationException("bitmap failure"),
            EditorCursors.GrabHotspot,
            StandardCursorType.Hand);
        Assert.False(failed.IsCustom);
        Assert.NotNull(failed.Cursor);
    }

    [AvaloniaFact]
    public void DraggingBlockShowsGrabbingAcrossViewThenRestoresGrabAndHoverCursors()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 100d, targetRect.Top + 8d);
            var sourceView = Assert.IsAssignableFrom<Control>(view.Surface.FindBlockView(source));
            var sourceRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(source));

            BlockOverlayTestSupport.HoverBlock(window, view, source);
            Assert.Same(EditorCursors.Grab, sourceRow.DragHandle.Cursor);
            AssertCursorKind(view, EditorCursorKind.IBeam);
            Assert.False(view.IsBlockDragActive);

            var handleCenter = BlockOverlayTestSupport.ControlRectInView(view, sourceRow.DragHandle).Center;
            var handleWindow = BlockOverlayTestSupport.WindowPoint(view, window, handleCenter);
            window.MouseDown(handleWindow, MouseButton.Left, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.False(view.IsBlockDragActive);
            Assert.Same(EditorCursors.Grab, sourceRow.DragHandle.Cursor);
            Assert.False(view.Surface.CurrentCursorKind == EditorCursorKind.Grabbing);

            window.MouseMove(
                BlockOverlayTestSupport.WindowPoint(view, window, dropPoint),
                RawInputModifiers.LeftMouseButton);
            window.UpdateLayout();
            Assert.True(view.IsBlockDragActive);
            Assert.True(view.IsBlockActionsMenuOpen == false);
            AssertCursorKind(view, EditorCursorKind.Grabbing);
            Assert.Same(EditorCursors.Grabbing, view.Surface.Cursor);
            Assert.Same(EditorCursors.Grabbing, sourceRow.DragHandle.Cursor);
            Assert.Same(EditorCursors.Grabbing, view.Cursor);
            Assert.Contains("drag-source", sourceView.Classes);

            window.MouseUp(
                BlockOverlayTestSupport.WindowPoint(view, window, dropPoint),
                MouseButton.Left,
                RawInputModifiers.None);
            window.UpdateLayout();
            Assert.False(view.IsBlockDragActive);
            Assert.Same(EditorCursors.Grab, sourceRow.DragHandle.Cursor);
            Assert.NotEqual(EditorCursorKind.Grabbing, view.SurfaceCursorKind);
            Assert.NotSame(EditorCursors.Grabbing, view.Cursor);
            Assert.DoesNotContain("drag-source", sourceView.Classes);
            Assert.Equal(
                ["bravo", "alpha", "charlie"],
                editor.State.Document.Root.Children.Select(node => node.Delta!.PlainText));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EscapeCancelsDragAndRestoresCursorsWithoutMutation()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var sourceRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(source));
            BlockOverlayTestSupport.HoverBlock(window, view, source);
            var handleCenter = BlockOverlayTestSupport.ControlRectInView(view, sourceRow.DragHandle).Center;
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 100d, targetRect.Top + 8d);

            window.MouseDown(
                BlockOverlayTestSupport.WindowPoint(view, window, handleCenter),
                MouseButton.Left,
                RawInputModifiers.None);
            window.MouseMove(
                BlockOverlayTestSupport.WindowPoint(view, window, dropPoint),
                RawInputModifiers.LeftMouseButton);
            window.UpdateLayout();
            Assert.True(view.IsBlockDragActive);
            AssertCursorKind(view, EditorCursorKind.Grabbing);

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            Assert.False(view.IsBlockDragActive);
            Assert.Same(EditorCursors.Grab, sourceRow.DragHandle.Cursor);
            Assert.NotEqual(EditorCursorKind.Grabbing, view.SurfaceCursorKind);
            Assert.NotSame(EditorCursors.Grabbing, view.Cursor);
            Assert.Equal(
                ["alpha", "bravo", "charlie"],
                editor.State.Document.Root.Children.Select(node => node.Delta!.PlainText));

            window.MouseUp(
                BlockOverlayTestSupport.WindowPoint(view, window, dropPoint),
                MouseButton.Left,
                RawInputModifiers.None);
            window.UpdateLayout();
            Assert.False(view.IsBlockDragActive);
            Assert.NotEqual(EditorCursorKind.Grabbing, view.SurfaceCursorKind);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PointerLeavingViewResetsSurfaceCursorToArrow()
    {
        var (window, view, editor) = ShowMixed();
        try
        {
            var paragraph = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            MoveOverLine(window, view, paragraph);
            AssertCursorKind(view, EditorCursorKind.IBeam);

            window.MouseMove(new Point(-10d, -10d), RawInputModifiers.None);
            window.UpdateLayout();
            AssertCursorKind(view, EditorCursorKind.Arrow);
            Assert.Same(EditorCursors.Arrow, view.Surface.Cursor);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReplacingEditorDuringDragRestoresIdleCursorsAndDetachDoesNotThrow()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var sourceRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(source));
            BlockOverlayTestSupport.HoverBlock(window, view, source);
            var handleCenter = BlockOverlayTestSupport.ControlRectInView(view, sourceRow.DragHandle).Center;
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 100d, targetRect.Top + 8d);

            window.MouseDown(
                BlockOverlayTestSupport.WindowPoint(view, window, handleCenter),
                MouseButton.Left,
                RawInputModifiers.None);
            window.MouseMove(
                BlockOverlayTestSupport.WindowPoint(view, window, dropPoint),
                RawInputModifiers.LeftMouseButton);
            window.UpdateLayout();
            Assert.True(view.IsBlockDragActive);
            AssertCursorKind(view, EditorCursorKind.Grabbing);

            var replacement = BlockTestSupport.EditorAt(
                BlockTestSupport.Page(
                    BlockTestSupport.TextBlock(BlockTypes.Paragraph, "replacement"),
                    BlockTestSupport.TextBlock(BlockTypes.Paragraph, "second")),
                new NodePath(0),
                0);
            try
            {
                view.Editor = replacement;
                window.UpdateLayout();
                Assert.False(view.IsBlockDragActive);
                var replacementRow = Assert.IsType<BlockRow>(
                    view.Surface.FindBlockRow(replacement.Blocks[0]));
                Assert.Same(EditorCursors.Grab, replacementRow.DragHandle.Cursor);
                Assert.NotEqual(EditorCursorKind.Grabbing, view.SurfaceCursorKind);
                Assert.NotSame(EditorCursors.Grabbing, view.Cursor);
                Assert.False(view.IsBlockActionsMenuOpen);
                Assert.False(view.DropIndicator.IsVisible);

                window.Content = null;
                window.UpdateLayout();
                Assert.False(view.IsBlockDragActive);
                Assert.NotEqual(EditorCursorKind.Grabbing, view.SurfaceCursorKind);
                Assert.Same(EditorCursors.Grab, replacementRow.DragHandle.Cursor);
            }
            finally
            {
                replacement.Dispose();
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClickWithoutDraggingReturnsToIdleGrabCursorAndOpensActionsMenu()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo"]);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            BlockOverlayTestSupport.HoverBlock(window, view, source);
            var handleCenter = BlockOverlayTestSupport.ControlRectInView(view, view.GutterDragHandle).Center;
            var handleWindow = BlockOverlayTestSupport.WindowPoint(view, window, handleCenter);

            window.MouseDown(handleWindow, MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(handleWindow, MouseButton.Left, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.True(view.IsBlockActionsMenuOpen);
            Assert.False(view.IsBlockDragActive);
            Assert.Same(EditorCursors.Grab, view.GutterDragHandle.Cursor);
            Assert.NotEqual(EditorCursorKind.Grabbing, view.SurfaceCursorKind);
            Assert.NotSame(EditorCursors.Grabbing, view.Cursor);
            Assert.True(view.ActionsMenuView.SearchBox.IsFocused);

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.Same(EditorCursors.Grab, view.GutterDragHandle.Cursor);
            Assert.NotEqual(EditorCursorKind.Grabbing, view.SurfaceCursorKind);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
