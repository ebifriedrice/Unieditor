using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Point = Avalonia.Point;
using Avalonia.Input;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfaceVerticalTests
{
    private static EditorViewModel EditorAt(Document document, NodePath path, int offset)
    {
        return BlockTestSupport.EditorAt(document, path, offset);
    }

    private static Document TwoParagraphs(string first, string second)
    {
        return BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, first),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, second));
    }

    [AvaloniaFact]
    public void WrappedParagraphUpDownKeepsXColumn()
    {
        var text = string.Concat(Enumerable.Repeat("abcdefghij", 12));
        var editor = EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, text)),
            new NodePath(0),
            8);
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 300);
        try
        {
            InputTestSupport.FocusSurface(surface);
            surface.UpdateLayout();
            var block = InputTestSupport.BlockAt(editor, 0);
            var line = Assert.IsType<RichTextLine>(surface.FindLine(block));
            Assert.True(line.LineCount > 3, $"expected wrapping, got {line.LineCount} lines");
            double goalX = line.GetCaretX(8);
            var startRect = line.GetCaretRect(8);

            InputTestSupport.PressKey(window, Key.Down);

            int second = editor.Selection!.Start.Offset;
            Assert.NotEqual(8, second);
            Assert.Equal(new NodePath(0), editor.Selection.Start.Path);
            var secondRect = line.GetCaretRect(second);
            Assert.True(secondRect.Y > startRect.Y);
            Assert.InRange(line.GetCaretX(second), goalX - 2.0, goalX + 2.0);

            InputTestSupport.PressKey(window, Key.Down);
            int third = editor.Selection.Start.Offset;
            var thirdRect = line.GetCaretRect(third);
            Assert.True(thirdRect.Y > secondRect.Y);
            Assert.InRange(line.GetCaretX(third), goalX - 2.0, goalX + 2.0);

            InputTestSupport.PressKey(window, Key.Up);
            Assert.Equal(second, editor.Selection.Start.Offset);
            InputTestSupport.PressKey(window, Key.Up);
            Assert.Equal(8, editor.Selection.Start.Offset);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void VerticalMoveCrossesBlockBoundariesAndNestedPreOrder()
    {
        var editor = EditorAt(TwoParagraphs("abcd", "efgh"), new NodePath(0), 2);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            surface.UpdateLayout();
            var firstLine = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var secondLine = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 1)));
            double firstOriginX = firstLine.TranslatePoint(default, surface)!.Value.X;
            double secondOriginX = secondLine.TranslatePoint(default, surface)!.Value.X;
            double goalSurfaceX = firstOriginX + firstLine.GetCaretX(2);
            int expectedInSecond = secondLine.GetOffsetFromPoint(
                new Point(goalSurfaceX - secondOriginX, 0));

            InputTestSupport.PressKey(window, Key.Down);

            Assert.Equal(new DocumentPosition(new NodePath(1), expectedInSecond), editor.Selection!.Start);

            InputTestSupport.PressKey(window, Key.Up);

            Assert.Equal(new NodePath(0), editor.Selection!.Start.Path);
            int expectedBack = firstLine.GetOffsetFromPoint(
                new Point(goalSurfaceX - firstOriginX, firstLine.Bounds.Height - 0.5));
            Assert.Equal(expectedBack, editor.Selection.Start.Offset);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void VerticalMoveFollowsNestedBlocksInVisualPreOrder()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "top"),
            BlockTestSupport.TextBlock(
                BlockTypes.BulletedList,
                "parent",
                children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "child")]),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "after"));
        var editor = EditorAt(document, new NodePath(0), 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.PressKey(window, Key.Down);
            Assert.Equal(new NodePath(1), editor.Selection!.Start.Path);
            InputTestSupport.PressKey(window, Key.Down);
            Assert.Equal(new NodePath(1, 0), editor.Selection.Start.Path);
            InputTestSupport.PressKey(window, Key.Down);
            Assert.Equal(new NodePath(2), editor.Selection.Start.Path);
            InputTestSupport.PressKey(window, Key.Down);
            Assert.Equal(new NodePath(2), editor.Selection.Start.Path);

            InputTestSupport.PressKey(window, Key.Up);
            Assert.Equal(new NodePath(1, 0), editor.Selection.Start.Path);
            InputTestSupport.PressKey(window, Key.Up);
            Assert.Equal(new NodePath(1), editor.Selection.Start.Path);
            InputTestSupport.PressKey(window, Key.Up);
            Assert.Equal(new NodePath(0), editor.Selection.Start.Path);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PageDownMovesMultipleLinesAndPageUpReturns()
    {
        var text = new string('a', 300);
        var editor = EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, text)),
            new NodePath(0),
            0);
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 300);
        try
        {
            InputTestSupport.FocusSurface(surface);
            surface.UpdateLayout();
            var block = InputTestSupport.BlockAt(editor, 0);
            var line = Assert.IsType<RichTextLine>(surface.FindLine(block));
            Assert.True(line.LineCount > 10, $"expected many lines, got {line.LineCount}");
            var startRect = line.GetCaretRect(0);

            InputTestSupport.PressKey(window, Key.PageDown);

            int afterPageDown = editor.Selection!.Start.Offset;
            Assert.True(afterPageDown > 0);
            var afterRect = line.GetCaretRect(afterPageDown);
            Assert.True(
                afterRect.Y > startRect.Y + startRect.Height * 4,
                $"page down only moved to y={afterRect.Y}");

            InputTestSupport.PressKey(window, Key.PageUp);

            Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)), editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ShiftDownExtendsSelectionAndPlainVerticalMovesCollapseToEndpoints()
    {
        var editor = EditorAt(TwoParagraphs("abcd", "efgh"), new NodePath(0), 2);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            surface.UpdateLayout();
            var secondLine = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 1)));

            InputTestSupport.PressKey(window, Key.Down, RawInputModifiers.Shift);

            Assert.NotNull(editor.Selection);
            Assert.Equal(new DocumentPosition(new NodePath(0), 2), editor.Selection!.Start);
            Assert.Equal(new NodePath(1), editor.Selection.End.Path);
            Assert.Equal(new DocumentPosition(new NodePath(0), 2), editor.State.SelectionAnchor);
            Assert.False(editor.Selection.IsCollapsed);

            var firstBlock = InputTestSupport.BlockAt(editor, 0);
            var secondBlock = InputTestSupport.BlockAt(editor, 1);
            Assert.Equal(2, firstBlock.SelectionStart);
            Assert.Equal(4, firstBlock.SelectionEnd);
            Assert.False(firstBlock.HasCaret);
            Assert.Equal(0, secondBlock.SelectionStart);
            Assert.Equal(editor.Selection.End.Offset, secondBlock.SelectionEnd);
            Assert.False(secondBlock.HasCaret);

            var extendedEnd = editor.Selection!.End;
            InputTestSupport.PressKey(window, Key.Down);
            Assert.True(editor.Selection!.IsCollapsed);
            Assert.Equal(extendedEnd, editor.Selection.Start);

            editor.SetSelection(new DocumentSelection(
                new DocumentPosition(new NodePath(0), 1),
                new DocumentPosition(new NodePath(1), 2)));
            InputTestSupport.PressKey(window, Key.Up);
            Assert.True(editor.Selection!.IsCollapsed);
            Assert.Equal(new DocumentPosition(new NodePath(0), 1), editor.Selection.Start);

            editor.SetSelection(new DocumentSelection(
                new DocumentPosition(new NodePath(0), 1),
                new DocumentPosition(new NodePath(1), 2)));
            InputTestSupport.PressKey(window, Key.Down);
            Assert.True(editor.Selection!.IsCollapsed);
            Assert.Equal(new DocumentPosition(new NodePath(1), 2), editor.Selection.Start);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HorizontalMovementResetsVerticalGoalX()
    {
        var text = string.Concat(Enumerable.Repeat("abcdefghij", 10));
        var editor = EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, text)),
            new NodePath(0),
            12);
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 300);
        try
        {
            InputTestSupport.FocusSurface(surface);
            surface.UpdateLayout();
            var block = InputTestSupport.BlockAt(editor, 0);
            var line = Assert.IsType<RichTextLine>(surface.FindLine(block));
            double oldGoalX = line.GetCaretX(12);

            InputTestSupport.PressKey(window, Key.Down);
            Assert.NotEqual(12, editor.Selection!.Start.Offset);

            for (int i = 0; i < 5; i++)
            {
                InputTestSupport.PressKey(window, Key.Left);
            }

            int movedOffset = editor.Selection!.Start.Offset;
            double newGoalX = line.GetCaretX(movedOffset);
            Assert.True(Math.Abs(newGoalX - oldGoalX) > 20d);

            InputTestSupport.PressKey(window, Key.Down);
            int afterSecondDown = editor.Selection!.Start.Offset;
            double resultingX = line.GetCaretX(afterSecondDown);
            Assert.True(
                Math.Abs(resultingX - newGoalX) < Math.Abs(resultingX - oldGoalX),
                $"expected x near {newGoalX}, got {resultingX} (old goal {oldGoalX})");
            Assert.True(resultingX >= newGoalX - 6.0 && resultingX <= newGoalX + 6.0, $"old={oldGoalX} new={newGoalX} moved={movedOffset} after={afterSecondDown} result={resultingX} lines={line.LineCount} width={line.Bounds.Width}");
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
