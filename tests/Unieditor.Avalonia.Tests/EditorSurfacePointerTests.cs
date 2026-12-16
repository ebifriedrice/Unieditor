using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfacePointerTests
{
    private static EditorViewModel TextEditor(string text, int offset = 0)
    {
        return BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, text)),
            new NodePath(0),
            offset);
    }

    private static Point ToWindow(Window window, Visual source, Point point)
    {
        var translated = source.TranslatePoint(point, window);
        Assert.True(translated.HasValue);
        return translated!.Value;
    }

    private static Point CharLocalPoint(RichTextLine line, int offset)
    {
        var bounds = line.GetRangeBounds(offset, 1);
        return new Point(bounds.Left + bounds.Width * 0.25, bounds.Top + bounds.Height * 0.5);
    }

    private static EditorViewModel LongEditor(int blockCount = 60)
    {
        var nodes = new Node[blockCount];
        for (int i = 0; i < blockCount; i++)
        {
            nodes[i] = BlockTestSupport.TextBlock(BlockTypes.Paragraph, $"line {i}");
        }

        return BlockTestSupport.EditorAt(BlockTestSupport.Page(nodes), new NodePath(0), 0);
    }

    private static void TouchTap(Window window, Point point)
    {
        using var touch = window.TouchBegin(point, RawInputModifiers.None);
        window.TouchEnd(touch, point, RawInputModifiers.None);
    }

    private static void TouchDrag(Window window, Point start, Point end)
    {
        using var touch = window.TouchBegin(start, RawInputModifiers.None);
        window.TouchMove(touch, end, RawInputModifiers.None);
        window.TouchEnd(touch, end, RawInputModifiers.None);
    }

    private static Point VisibleTextPoint(EditorSurface surface)
    {
        surface.UpdateLayout();
        var bounds = new Rect(0, 0, surface.Bounds.Width, surface.Bounds.Height);
        foreach (var (line, _) in surface.EnumerateRealizedLines())
        {
            var local = new Point(line.Bounds.Width * 0.25, line.Bounds.Height * 0.5);
            var point = InputTestSupport.SurfacePoint(surface, line, local);
            if (bounds.Contains(point))
            {
                return point;
            }
        }

        throw new InvalidOperationException("No visible text line found.");
    }

    [AvaloniaFact]
    public void ClickMapsToCaretOffsetAndFocusesSurface()
    {
        var editor = TextEditor("hello world", 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            surface.UpdateLayout();
            var line = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var local = CharLocalPoint(line, 7);
            int expected = line.GetOffsetFromPoint(local);
            var point = InputTestSupport.SurfacePoint(surface, line, local);

            InputTestSupport.Click(window, ToWindow(window, surface, point));

            Assert.True(surface.IsFocused);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), expected)),
                editor.Selection);
            var block = InputTestSupport.BlockAt(editor, 0);
            Assert.True(block.HasCaret);
            Assert.Equal(expected, block.CaretOffset);
            Assert.Equal(expected, block.SelectionStart);
            Assert.Equal(expected, block.SelectionEnd);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ShiftClickExtendsSelectionFromAnchor()
    {
        var editor = TextEditor("hello world", 1);
        editor.SetCaret(new DocumentPosition(new NodePath(0), 1));
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            surface.UpdateLayout();
            var line = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var local = CharLocalPoint(line, 8);
            int expected = line.GetOffsetFromPoint(local);
            var point = InputTestSupport.SurfacePoint(surface, line, local);

            InputTestSupport.Click(window, ToWindow(window, surface, point), RawInputModifiers.Shift);

            Assert.NotNull(editor.Selection);
            Assert.Equal(new DocumentPosition(new NodePath(0), 1), editor.Selection!.Start);
            Assert.Equal(new DocumentPosition(new NodePath(0), expected), editor.Selection.End);
            Assert.Equal(new DocumentPosition(new NodePath(0), 1), editor.State.SelectionAnchor);
            var block = InputTestSupport.BlockAt(editor, 0);
            Assert.Equal(1, block.SelectionStart);
            Assert.Equal(expected, block.SelectionEnd);
            Assert.False(block.HasCaret);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DragAcrossBlocksSelectsRangeAndUpdatesOverlays()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "beta"));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            surface.UpdateLayout();
            var firstLine = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var secondLine = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 1)));
            var firstLocal = CharLocalPoint(firstLine, 0);
            var secondLocal = CharLocalPoint(secondLine, 2);
            int startOffset = firstLine.GetOffsetFromPoint(firstLocal);
            int endOffset = secondLine.GetOffsetFromPoint(secondLocal);
            var startPoint = ToWindow(
                window,
                surface,
                InputTestSupport.SurfacePoint(surface, firstLine, firstLocal));
            var endPoint = ToWindow(
                window,
                surface,
                InputTestSupport.SurfacePoint(surface, secondLine, secondLocal));

            window.MouseDown(startPoint, MouseButton.Left, RawInputModifiers.None);
            window.MouseMove(endPoint, RawInputModifiers.LeftMouseButton);
            window.MouseUp(endPoint, MouseButton.Left, RawInputModifiers.None);
            surface.UpdateLayout();

            Assert.NotNull(editor.Selection);
            Assert.Equal(new DocumentPosition(new NodePath(0), startOffset), editor.Selection!.Start);
            Assert.Equal(new DocumentPosition(new NodePath(1), endOffset), editor.Selection.End);
            Assert.False(editor.Selection.IsCollapsed);

            var firstBlock = InputTestSupport.BlockAt(editor, 0);
            var secondBlock = InputTestSupport.BlockAt(editor, 1);
            Assert.Equal(startOffset, firstBlock.SelectionStart);
            Assert.Equal(5, firstBlock.SelectionEnd);
            Assert.False(firstBlock.HasCaret);
            Assert.Equal(0, secondBlock.SelectionStart);
            Assert.Equal(endOffset, secondBlock.SelectionEnd);
            Assert.False(secondBlock.HasCaret);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DoubleAndTripleClickSelectWordThenBlock()
    {
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var editor = TextEditor("hello world", 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor, () => now);
        try
        {
            surface.UpdateLayout();
            var line = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var local = CharLocalPoint(line, 7);
            int expected = line.GetOffsetFromPoint(local);
            var point = ToWindow(
                window,
                surface,
                InputTestSupport.SurfacePoint(surface, line, local));

            InputTestSupport.Click(window, point);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), expected)),
                editor.Selection);

            InputTestSupport.Click(window, point);
            Assert.Equal(new DocumentSelection(new NodePath(0), 6, 11), editor.Selection);
            var block = InputTestSupport.BlockAt(editor, 0);
            Assert.Equal(6, block.SelectionStart);
            Assert.Equal(11, block.SelectionEnd);
            Assert.False(block.HasCaret);

            InputTestSupport.Click(window, point);
            Assert.Equal(new DocumentSelection(new NodePath(0), 0, 11), editor.Selection);
            Assert.Equal(0, block.SelectionStart);
            Assert.Equal(11, block.SelectionEnd);
            Assert.False(block.HasCaret);

            now = now.AddSeconds(2);
            InputTestSupport.Click(window, point);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), expected)),
                editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClickingPaddingPlacesCaretAtNearestOrDocumentBoundary()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "beta"));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            surface.UpdateLayout();
            var firstLine = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var secondLine = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 1)));
            var secondBottom = secondLine.TranslatePoint(
                new Point(0, secondLine.Bounds.Height),
                surface);
            Assert.True(secondBottom.HasValue);
            Assert.True(secondBottom.Value.Y < surface.Bounds.Height - 20);

            var below = new Point(surface.Bounds.Width * 0.5, surface.Bounds.Height - 10);
            InputTestSupport.Click(window, ToWindow(window, surface, below));
            Assert.Equal(
                new DocumentSelection(new NodePath(1), 4, 4),
                editor.Selection);

            var firstOrigin = firstLine.TranslatePoint(default, surface);
            Assert.True(firstOrigin.HasValue);
            var leftPadding = new Point(5, firstOrigin.Value.Y + firstLine.Bounds.Height * 0.5);
            InputTestSupport.Click(window, ToWindow(window, surface, leftPadding));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
                editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchTapPlacesCaret()
    {
        var editor = TextEditor("hello world", 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            surface.UpdateLayout();
            var line = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var local = CharLocalPoint(line, 4);
            int expected = line.GetOffsetFromPoint(local);
            var point = ToWindow(
                window,
                surface,
                InputTestSupport.SurfacePoint(surface, line, local));

            using var touch = window.TouchBegin(point, RawInputModifiers.None);
            window.TouchEnd(touch, point, RawInputModifiers.None);

            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), expected)),
                editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchVerticalDragScrollsWithoutChangingSelection()
    {
        var editor = LongEditor();
        Assert.NotNull(editor.Selection);
        var initialSelection = editor.Selection!;
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 500, height: 220);
        try
        {
            surface.UpdateLayout();
            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            Assert.True(scrollViewer.Extent.Height > scrollViewer.Viewport.Height);
            var startSurface = VisibleTextPoint(surface);
            var start = ToWindow(window, surface, startSurface);

            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            var jitterSurface = new Point(startSurface.X + 3, startSurface.Y + 2);
            window.TouchMove(
                touch,
                ToWindow(window, surface, jitterSurface),
                RawInputModifiers.None);
            Assert.Equal(0, scrollViewer.Offset.Y);
            Assert.Equal(initialSelection, editor.Selection);

            var midSurface = new Point(startSurface.X + 5, startSurface.Y - 40);
            window.TouchMove(
                touch,
                ToWindow(window, surface, midSurface),
                RawInputModifiers.None);
            Assert.InRange(scrollViewer.Offset.Y, 39d, 41d);
            Assert.Equal(0, scrollViewer.Offset.X);
            Assert.Equal(initialSelection, editor.Selection);

            var endSurface = new Point(startSurface.X + 6, startSurface.Y - 120);
            var end = ToWindow(window, surface, endSurface);
            window.TouchMove(touch, end, RawInputModifiers.None);
            window.TouchEnd(touch, end, RawInputModifiers.None);
            surface.UpdateLayout();

            Assert.InRange(scrollViewer.Offset.Y, 119d, 121d);
            Assert.Equal(0, scrollViewer.Offset.X);
            Assert.Equal(initialSelection, editor.Selection);
            Assert.True(editor.Selection!.IsCollapsed);
            Assert.False(editor.Toolbar.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchSmallJitterReleasesAsTap()
    {
        var editor = TextEditor("hello world", 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            surface.UpdateLayout();
            var line = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var startSurface = InputTestSupport.SurfacePoint(
                surface,
                line,
                CharLocalPoint(line, 4));
            var endSurface = new Point(startSurface.X + 3, startSurface.Y + 2);
            Assert.True(surface.TryHitTest(endSurface, out var expected));
            Assert.NotEqual(0, expected.Offset);

            using var touch = window.TouchBegin(
                ToWindow(window, surface, startSurface),
                RawInputModifiers.None);
            window.TouchMove(
                touch,
                ToWindow(window, surface, endSurface),
                RawInputModifiers.None);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
                editor.Selection);

            window.TouchEnd(
                touch,
                ToWindow(window, surface, endSurface),
                RawInputModifiers.None);
            Assert.Equal(DocumentSelection.Collapsed(expected), editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchHorizontalDragIsIgnored()
    {
        var editor = LongEditor();
        Assert.NotNull(editor.Selection);
        var initialSelection = editor.Selection!;
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 500, height: 220);
        try
        {
            surface.UpdateLayout();
            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            var startSurface = VisibleTextPoint(surface);
            var endSurface = new Point(startSurface.X + 120, startSurface.Y);

            TouchDrag(
                window,
                ToWindow(window, surface, startSurface),
                ToWindow(window, surface, endSurface));

            Assert.Equal(0, scrollViewer.Offset.Y);
            Assert.Equal(0, scrollViewer.Offset.X);
            Assert.Equal(initialSelection, editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchDragClampsScrollOffsetAtBoundaries()
    {
        var editor = LongEditor();
        Assert.NotNull(editor.Selection);
        var initialSelection = editor.Selection!;
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 500, height: 220);
        try
        {
            surface.UpdateLayout();
            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            double maxOffset = scrollViewer.Extent.Height - scrollViewer.Viewport.Height;
            Assert.True(maxOffset > 100d);

            var startSurface = VisibleTextPoint(surface);
            TouchDrag(
                window,
                ToWindow(window, surface, startSurface),
                ToWindow(window, surface, new Point(startSurface.X, startSurface.Y + 80)));
            Assert.Equal(0, scrollViewer.Offset.Y);

            startSurface = VisibleTextPoint(surface);
            TouchDrag(
                window,
                ToWindow(window, surface, startSurface),
                ToWindow(window, surface, new Point(startSurface.X, startSurface.Y - 5000)));
            surface.UpdateLayout();
            Assert.InRange(scrollViewer.Offset.Y, maxOffset - 0.5d, maxOffset + 0.5d);

            startSurface = VisibleTextPoint(surface);
            TouchDrag(
                window,
                ToWindow(window, surface, startSurface),
                ToWindow(window, surface, new Point(startSurface.X, startSurface.Y + 5000)));
            surface.UpdateLayout();
            Assert.Equal(0, scrollViewer.Offset.Y);
            Assert.Equal(initialSelection, editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchDoubleAndTripleTapSelectWordThenBlock()
    {
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var editor = TextEditor("hello world", 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor, () => now);
        try
        {
            surface.UpdateLayout();
            var line = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var local = CharLocalPoint(line, 7);
            int expected = line.GetOffsetFromPoint(local);
            var point = ToWindow(
                window,
                surface,
                InputTestSupport.SurfacePoint(surface, line, local));

            TouchTap(window, point);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), expected)),
                editor.Selection);

            TouchTap(window, point);
            Assert.Equal(new DocumentSelection(new NodePath(0), 6, 11), editor.Selection);
            var block = InputTestSupport.BlockAt(editor, 0);
            Assert.Equal(6, block.SelectionStart);
            Assert.Equal(11, block.SelectionEnd);
            Assert.False(block.HasCaret);

            TouchTap(window, point);
            Assert.Equal(new DocumentSelection(new NodePath(0), 0, 11), editor.Selection);
            Assert.Equal(0, block.SelectionStart);
            Assert.Equal(11, block.SelectionEnd);
            Assert.False(block.HasCaret);

            now = now.AddSeconds(2);
            TouchTap(window, point);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), expected)),
                editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchCancelResetsPointerStateForNextInput()
    {
        var editor = TextEditor("hello world", 0);
        Assert.NotNull(editor.Selection);
        var initialSelection = editor.Selection!;
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            surface.UpdateLayout();
            var line = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var startLocal = CharLocalPoint(line, 7);
            var startSurface = InputTestSupport.SurfacePoint(surface, line, startLocal);
            var movedSurface = new Point(startSurface.X, startSurface.Y - 40);
            bool captureLost = false;
            surface.PointerCaptureLost += (_, _) => captureLost = true;

            var touch = window.TouchBegin(
                ToWindow(window, surface, startSurface),
                RawInputModifiers.None);
            try
            {
                window.TouchMove(
                    touch,
                    ToWindow(window, surface, movedSurface),
                    RawInputModifiers.None);
                Assert.Equal(initialSelection, editor.Selection);
            }
            finally
            {
                touch.Dispose();
            }

            Assert.True(captureLost);
            Assert.Equal(initialSelection, editor.Selection);

            var mouseLocal = CharLocalPoint(line, 3);
            int mouseExpected = line.GetOffsetFromPoint(mouseLocal);
            InputTestSupport.Click(
                window,
                ToWindow(window, surface, InputTestSupport.SurfacePoint(surface, line, mouseLocal)));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), mouseExpected)),
                editor.Selection);

            var touchLocal = CharLocalPoint(line, 9);
            int touchExpected = line.GetOffsetFromPoint(touchLocal);
            TouchTap(
                window,
                ToWindow(window, surface, InputTestSupport.SurfacePoint(surface, line, touchLocal)));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), touchExpected)),
                editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MouseVerticalDragSelectsWithoutScrolling()
    {
        var editor = LongEditor();
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 500, height: 220);
        try
        {
            surface.UpdateLayout();
            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            var firstLine = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var secondLine = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 1)));
            var firstLocal = CharLocalPoint(firstLine, 0);
            var secondLocal = CharLocalPoint(secondLine, 3);
            int startOffset = firstLine.GetOffsetFromPoint(firstLocal);
            int endOffset = secondLine.GetOffsetFromPoint(secondLocal);
            var start = ToWindow(
                window,
                surface,
                InputTestSupport.SurfacePoint(surface, firstLine, firstLocal));
            var end = ToWindow(
                window,
                surface,
                InputTestSupport.SurfacePoint(surface, secondLine, secondLocal));

            window.MouseDown(start, MouseButton.Left, RawInputModifiers.None);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            window.MouseUp(end, MouseButton.Left, RawInputModifiers.None);
            surface.UpdateLayout();

            Assert.NotNull(editor.Selection);
            Assert.Equal(new DocumentPosition(new NodePath(0), startOffset), editor.Selection!.Start);
            Assert.Equal(new DocumentPosition(new NodePath(1), endOffset), editor.Selection.End);
            Assert.Equal(0, scrollViewer.Offset.Y);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClickingTodoCheckboxTogglesWithoutChangingTextSelection()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "hello"),
            BlockTestSupport.TextBlock(
                BlockTypes.TodoList,
                "task",
                BlockTestSupport.Attrs((AttributeKeys.Checked, false))));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 2);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            surface.UpdateLayout();
            var checkBox = Assert.Single(surface.GetVisualDescendants().OfType<CheckBox>());
            Assert.True(checkBox.Bounds.Width > 0);
            var center = new Point(checkBox.Bounds.Width / 2, checkBox.Bounds.Height / 2);
            var point = checkBox.TranslatePoint(center, window);
            Assert.True(point.HasValue);

            InputTestSupport.Click(window, point!.Value);
            surface.UpdateLayout();

            var todo = Assert.IsType<TodoBlockViewModel>(editor.Blocks[1]);
            Assert.True(todo.IsChecked);
            Assert.True(editor.State.Document.Root.Children[1].Attributes.GetBool(AttributeKeys.Checked));
            Assert.Equal(new DocumentSelection(new NodePath(0), 2, 2), editor.Selection);

            var paragraph = InputTestSupport.BlockAt(editor, 0);
            Assert.True(paragraph.HasCaret);
            Assert.Equal(2, paragraph.CaretOffset);
            var todoBlock = InputTestSupport.BlockAt(editor, 1);
            Assert.False(todoBlock.HasCaret);
            Assert.Equal(-1, todoBlock.SelectionStart);
            Assert.Equal(-1, todoBlock.SelectionEnd);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
