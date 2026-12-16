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
