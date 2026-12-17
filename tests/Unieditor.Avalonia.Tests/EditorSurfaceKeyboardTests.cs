using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfaceKeyboardTests
{
    private static EditorViewModel BlankEditor()
    {
        return new EditorViewModel(new EditorState(Document.Blank()));
    }

    private static EditorViewModel TextEditor(string text, int offset = 0)
    {
        return BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, text)),
            new NodePath(0),
            offset);
    }

    private static Node TableCell(int row, int column, string text)
    {
        return BlockTestSupport.NonTextBlock(
            BlockTypes.TableCell,
            BlockTestSupport.Attrs(
                (AttributeKeys.RowPosition, row),
                (AttributeKeys.ColPosition, column)),
            children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, text)]);
    }

    private static Node Table(int rows, int columns, params Node[] cells)
    {
        return BlockTestSupport.NonTextBlock(
            BlockTypes.Table,
            BlockTestSupport.Attrs(
                (AttributeKeys.ColsLen, columns),
                (AttributeKeys.RowsLen, rows)),
            children: cells);
    }

    [AvaloniaFact]
    public void TypingTextAndEmojiInsertsAtCaret()
    {
        var editor = TextEditor("ab", 1);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.TypeText(window, "XY");
            Assert.Equal("aXYb", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(3, editor.Selection!.Start.Offset);

            InputTestSupport.TypeText(window, "\U0001F600");
            Assert.Equal("aXY\U0001F600b", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(5, editor.Selection!.Start.Offset);
            Assert.Equal(5, InputTestSupport.BlockAt(editor, 0).CaretOffset);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EnterSplitsParagraphAndShiftEnterInsertsSoftBreak()
    {
        var editor = TextEditor("ab", 2);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.PressKey(window, Key.Enter);
            Assert.Equal(2, editor.Blocks.Count);
            Assert.Equal("ab", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(string.Empty, InputTestSupport.TextOf(editor, 1));
            Assert.Equal(new NodePath(1), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);

            InputTestSupport.TypeText(window, "cd");
            InputTestSupport.PressKey(window, Key.Enter, RawInputModifiers.Shift);
            Assert.Equal(2, editor.Blocks.Count);
            Assert.Equal("cd\n", InputTestSupport.TextOf(editor, 1));
            Assert.Equal(3, editor.Selection!.Start.Offset);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TextInputNewlineCreatesNewBlock()
    {
        var editor = TextEditor("ab", 2);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.TypeText(window, "\n");

            Assert.Equal(2, editor.Blocks.Count);
            Assert.Equal("ab", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(string.Empty, InputTestSupport.TextOf(editor, 1));
            Assert.Equal(new NodePath(1), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);

            InputTestSupport.TypeText(window, "c");
            Assert.Equal("c", InputTestSupport.TextOf(editor, 1));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void BackspaceDeletesCharactersAndMergesBlocks()
    {
        var editor = TextEditor("abc", 3);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.PressKey(window, Key.Back);
            Assert.Equal("ab", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(2, editor.Selection!.Start.Offset);

            InputTestSupport.PressKey(window, Key.Enter);
            Assert.Equal(2, editor.Blocks.Count);
            Assert.Equal(new NodePath(1), editor.Selection!.Start.Path);

            InputTestSupport.TypeText(window, "c");
            InputTestSupport.PressKey(window, Key.Back);
            Assert.Equal(string.Empty, InputTestSupport.TextOf(editor, 1));
            InputTestSupport.PressKey(window, Key.Back);
            Assert.Single(editor.Blocks);
            Assert.Equal("ab", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(2, editor.Selection!.Start.Offset);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ControlCharactersAreIgnoredButPlainTextIsInserted()
    {
        var editor = TextEditor("", 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.TypeText(window, "");
            InputTestSupport.TypeText(window, "\t");
            InputTestSupport.TypeText(window, "\u0001");
            Assert.Equal(string.Empty, InputTestSupport.TextOf(editor, 0));
            Assert.Equal(0, editor.Selection!.Start.Offset);

            InputTestSupport.TypeText(window, "ok");
            Assert.Equal("ok", InputTestSupport.TextOf(editor, 0));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TypingMarkdownPrefixConvertsParagraphToHeading()
    {
        var editor = TextEditor("", 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.TypeText(window, "#");
            Assert.Equal("#", InputTestSupport.TextOf(editor, 0));
            InputTestSupport.TypeText(window, " ");

            var heading = Assert.IsType<HeadingBlockViewModel>(editor.Blocks[0]);
            Assert.Equal(BlockTypes.Heading, heading.Type);
            Assert.Equal(string.Empty, heading.Content.Text);
            Assert.Equal(0, editor.Selection!.Start.Offset);

            InputTestSupport.TypeText(window, "Title");
            Assert.Equal("Title", InputTestSupport.TextOf(editor, 0));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CtrlBTogglesPendingBoldAndTypingUsesBoldRun()
    {
        var editor = TextEditor("", 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.PressKey(window, Key.B, RawInputModifiers.Control);
            Assert.True(editor.IsBoldActive);

            InputTestSupport.TypeText(window, "bold");
            var block = InputTestSupport.BlockAt(editor, 0);
            Assert.Equal("bold", block.Content.Text);
            Assert.Contains(block.Content.Runs, run => run.Text == "bold" && run.Bold);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CtrlZAndCtrlShiftZUndoAndRedo()
    {
        var editor = TextEditor("", 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.TypeText(window, "abc");
            Assert.Equal("abc", InputTestSupport.TextOf(editor, 0));

            InputTestSupport.PressKey(window, Key.Z, RawInputModifiers.Control);
            Assert.Equal(string.Empty, InputTestSupport.TextOf(editor, 0));

            InputTestSupport.PressKey(window, Key.Z, RawInputModifiers.Control | RawInputModifiers.Shift);
            Assert.Equal("abc", InputTestSupport.TextOf(editor, 0));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CtrlASelectsAllAndEscapeClearsSelection()
    {
        var editor = TextEditor("hello", 2);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.PressKey(window, Key.A, RawInputModifiers.Control);
            Assert.Equal(0, editor.Selection!.Start.Offset);
            Assert.Equal(5, editor.Selection.End.Offset);
            var block = InputTestSupport.BlockAt(editor, 0);
            Assert.Equal(0, block.SelectionStart);
            Assert.Equal(5, block.SelectionEnd);
            Assert.False(block.HasCaret);

            InputTestSupport.PressKey(window, Key.Escape);
            Assert.Null(editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CtrlAInsideTableCellSelectsCellThenTableThenDocument()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "before"),
            Table(
                2,
                2,
                TableCell(0, 0, "A1"),
                TableCell(0, 1, "B1"),
                TableCell(1, 0, "C1"),
                TableCell(1, 1, "D1")),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "after"));
        var cellParagraph = new NodePath(1, 1, 0);
        var editor = BlockTestSupport.EditorAt(document, cellParagraph, 1);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.PressKey(window, Key.A, RawInputModifiers.Control);
            Assert.Equal(
                new DocumentSelection(
                    new DocumentPosition(cellParagraph, 0),
                    new DocumentPosition(cellParagraph, 2)),
                editor.Selection);
            Assert.Equal(cellParagraph, editor.Selection!.Start.Path);
            Assert.Equal(cellParagraph, editor.Selection.End.Path);

            InputTestSupport.PressKey(window, Key.A, RawInputModifiers.Control);
            Assert.Equal(
                new DocumentSelection(
                    new DocumentPosition(new NodePath(1, 0, 0), 0),
                    new DocumentPosition(new NodePath(1, 3, 0), 2)),
                editor.Selection);

            InputTestSupport.PressKey(window, Key.A, RawInputModifiers.Control);
            Assert.Equal(
                new DocumentSelection(
                    new DocumentPosition(new NodePath(0), 0),
                    new DocumentPosition(new NodePath(2), 5)),
                editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CtrlAInsideCodeBlockSelectsCodeThenDocument()
    {
        var codePath = new NodePath(1);
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "before"),
            BlockTestSupport.TextBlock(BlockTypes.Code, "let x = 1;"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "after"));
        var editor = BlockTestSupport.EditorAt(document, codePath, 3);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.PressKey(window, Key.A, RawInputModifiers.Control);
            Assert.Equal(
                new DocumentSelection(
                    new DocumentPosition(codePath, 0),
                    new DocumentPosition(codePath, 10)),
                editor.Selection);
            Assert.Equal(codePath, editor.Selection!.Start.Path);
            Assert.Equal(codePath, editor.Selection.End.Path);

            InputTestSupport.PressKey(window, Key.A, RawInputModifiers.Control);
            Assert.Equal(
                new DocumentSelection(
                    new DocumentPosition(new NodePath(0), 0),
                    new DocumentPosition(new NodePath(2), 5)),
                editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ArrowHomeEndAndControlNavigationMoveCaret()
    {
        var editor = TextEditor("hello world", 2);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.PressKey(window, Key.Left);
            Assert.Equal(1, editor.Selection!.Start.Offset);
            InputTestSupport.PressKey(window, Key.Right);
            Assert.Equal(2, editor.Selection.Start.Offset);
            InputTestSupport.PressKey(window, Key.End);
            Assert.Equal(11, editor.Selection.Start.Offset);
            InputTestSupport.PressKey(window, Key.Home);
            Assert.Equal(0, editor.Selection.Start.Offset);
            InputTestSupport.PressKey(window, Key.Right, RawInputModifiers.Control);
            Assert.Equal(6, editor.Selection.Start.Offset);
            InputTestSupport.PressKey(window, Key.Left, RawInputModifiers.Control);
            Assert.Equal(0, editor.Selection.Start.Offset);
            InputTestSupport.PressKey(window, Key.End, RawInputModifiers.Control);
            Assert.Equal(11, editor.Selection.Start.Offset);
            InputTestSupport.PressKey(window, Key.Home, RawInputModifiers.Control);
            Assert.Equal(0, editor.Selection.Start.Offset);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ShiftArrowsExtendSelectionAndKeepAnchor()
    {
        var editor = TextEditor("hello", 1);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.PressKey(window, Key.Right, RawInputModifiers.Shift);
            InputTestSupport.PressKey(window, Key.Right, RawInputModifiers.Shift);
            Assert.Equal(new DocumentSelection(new NodePath(0), 1, 3), editor.Selection);
            Assert.Equal(new DocumentPosition(new NodePath(0), 1), editor.State.SelectionAnchor);

            InputTestSupport.PressKey(window, Key.Left, RawInputModifiers.Shift);
            Assert.Equal(new DocumentSelection(new NodePath(0), 1, 2), editor.Selection);
            Assert.Equal(new DocumentPosition(new NodePath(0), 1), editor.State.SelectionAnchor);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TabAndShiftTabIndentAndOutdent()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "a"),
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "b")),
            new NodePath(1),
            0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.PressKey(window, Key.Tab);
            Assert.Single(editor.Blocks);
            Assert.True(editor.Blocks[0].HasChildren);
            Assert.Equal(new NodePath(0, 0), editor.Blocks[0].Children[0].Path);

            InputTestSupport.PressKey(window, Key.Tab, RawInputModifiers.Shift);
            Assert.Equal(2, editor.Blocks.Count);
            Assert.Equal(new NodePath(1), editor.Blocks[1].Path);
            Assert.Empty(editor.Blocks[0].Children);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void IsEditableFalseIgnoresTypingAndPointerButNavigationStillWorks()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "abc"),
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "def")),
            new NodePath(0),
            1);
        editor.IsEditable = false;
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            var second = InputTestSupport.BlockAt(editor, 1);
            var line = Assert.IsType<RichTextLine>(surface.FindLine(second));
            surface.UpdateLayout();
            var point = InputTestSupport.CharCenterSurfacePoint(surface, line, 1);

            InputTestSupport.Click(window, point);
            InputTestSupport.TypeText(window, "x");

            Assert.Equal("abc", InputTestSupport.TextOf(editor, 0));
            Assert.Equal("def", InputTestSupport.TextOf(editor, 1));
            Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)), editor.Selection);

            InputTestSupport.PressKey(window, Key.Right);
            Assert.Equal(new DocumentPosition(new NodePath(0), 2), editor.Selection!.Start);

            InputTestSupport.PressKey(window, Key.Down);
            Assert.Equal(new NodePath(1), editor.Selection.Start.Path);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void VerticalKeysAtBoundariesAreHandled()
    {
        var editor = TextEditor("abc", 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            int unhandledCount = 0;
            window.AddHandler(
                InputElement.KeyDownEvent,
                (_, e) =>
                {
                    if (!e.Handled)
                    {
                        unhandledCount++;
                    }
                },
                RoutingStrategies.Bubble);

            InputTestSupport.PressKey(window, Key.Up);
            InputTestSupport.PressKey(window, Key.PageUp);
            InputTestSupport.PressKey(window, Key.Down);
            InputTestSupport.PressKey(window, Key.PageDown);
            Assert.Equal(0, unhandledCount);
            Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)), editor.Selection);

            InputTestSupport.PressKey(window, Key.Down);
            InputTestSupport.PressKey(window, Key.PageDown);
            Assert.Equal(0, unhandledCount);
            Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)), editor.Selection);

            editor.SetCaret(new DocumentPosition(new NodePath(0), 3));
            InputTestSupport.PressKey(window, Key.Down);
            InputTestSupport.PressKey(window, Key.PageDown);
            Assert.Equal(0, unhandledCount);
            Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 3)), editor.Selection);

            InputTestSupport.PressKey(window, Key.F5);
            Assert.Equal(1, unhandledCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
