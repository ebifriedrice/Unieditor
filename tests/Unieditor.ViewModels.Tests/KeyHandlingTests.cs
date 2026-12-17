using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class KeyHandlingTests
{
    private static EditorViewModel EditorAt(string text, int offset)
    {
        return new EditorViewModel(TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph(text)),
            new NodePath(0),
            offset));
    }

    private static string TextOf(EditorViewModel editor)
    {
        return Assert.IsAssignableFrom<TextBlockViewModel>(editor.Blocks[0]).Content.Text;
    }

    private static Node TableCell(int row, int column, string text)
    {
        return TestHelpers.NonTextBlock(
            BlockTypes.TableCell,
            TestHelpers.Attrs(
                (AttributeKeys.RowPosition, row),
                (AttributeKeys.ColPosition, column)),
            children: [TestHelpers.Paragraph(text)]);
    }

    [Fact]
    public void UnmappedAndVerticalGesturesReturnFalseWithoutChangingSelection()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("abc")),
            new NodePath(0),
            1);
        var editor = new EditorViewModel(state);

        Assert.False(editor.HandleKey(new KeyGesture(EditorKey.Q)));
        Assert.False(editor.HandleKey(new KeyGesture(EditorKey.Q, KeyModifiers.Control)));

        KeyGesture[] verticalGestures =
        [
            new(EditorKey.Up),
            new(EditorKey.Down),
            new(EditorKey.PageUp),
            new(EditorKey.PageDown),
            new(EditorKey.Up, KeyModifiers.Shift),
            new(EditorKey.Down, KeyModifiers.Shift),
            new(EditorKey.PageUp, KeyModifiers.Shift),
            new(EditorKey.PageDown, KeyModifiers.Shift),
        ];
        foreach (var gesture in verticalGestures)
        {
            Assert.False(editor.HandleKey(gesture));
        }

        Assert.Equal(1, state.Selection!.Start.Offset);
        Assert.True(state.Selection.IsCollapsed);
    }

    [Fact]
    public void UndoRedoSelectAllAndClearSelectionGesturesDispatch()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("abc"), TestHelpers.Paragraph("de")),
            new NodePath(0),
            3);
        var editor = new EditorViewModel(state);
        editor.InsertText("!");

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Z, KeyModifiers.Control)));
        Assert.Equal("abc", TextOf(editor));

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Z, KeyModifiers.Control | KeyModifiers.Shift)));
        Assert.Equal("abc!", TextOf(editor));

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.A, KeyModifiers.Control)));
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), state.Selection!.Start);
        Assert.Equal(new DocumentPosition(new NodePath(1), 2), state.Selection.End);

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Escape)));
        Assert.Null(state.Selection);
        var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        Assert.Equal(-1, first.SelectionStart);
        Assert.False(first.HasCaret);
    }

    [Fact]
    public void CtrlAExpandsFromTableCellToTableToDocument()
    {
        var table = TestHelpers.NonTextBlock(
            BlockTypes.Table,
            TestHelpers.Attrs(
                (AttributeKeys.ColsLen, 2),
                (AttributeKeys.RowsLen, 2)),
            children:
            [
                TableCell(0, 0, "A"),
                TableCell(0, 1, "BC"),
                TableCell(1, 0, "D"),
                TableCell(1, 1, "E"),
            ]);
        var document = TestHelpers.Page(
            TestHelpers.Paragraph("before"),
            table,
            TestHelpers.Paragraph("after"));
        var cellPath = new NodePath(1, 1, 0);
        var state = TestHelpers.Collapsed(document, cellPath, 1);
        var editor = new EditorViewModel(state);
        try
        {
            Assert.True(editor.HandleKey(new KeyGesture(EditorKey.A, KeyModifiers.Control)));
            Assert.Equal(
                new DocumentSelection(
                    new DocumentPosition(cellPath, 0),
                    new DocumentPosition(cellPath, 2)),
                state.Selection);

            Assert.True(editor.HandleKey(new KeyGesture(EditorKey.A, KeyModifiers.Control)));
            Assert.Equal(
                new DocumentSelection(
                    new DocumentPosition(new NodePath(1, 0, 0), 0),
                    new DocumentPosition(new NodePath(1, 3, 0), 1)),
                state.Selection);

            Assert.True(editor.HandleKey(new KeyGesture(EditorKey.A, KeyModifiers.Control)));
            Assert.Equal(
                new DocumentSelection(
                    new DocumentPosition(new NodePath(0), 0),
                    new DocumentPosition(new NodePath(2), 5)),
                state.Selection);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void FormattingKeyGesturesSetPendingMarks()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("hi")),
            new NodePath(0),
            2);
        var editor = new EditorViewModel(state);

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.B, KeyModifiers.Control)));
        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.I, KeyModifiers.Control)));
        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.U, KeyModifiers.Control)));
        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.X, KeyModifiers.Control | KeyModifiers.Shift)));
        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.E, KeyModifiers.Control)));

        Assert.True(state.PendingMarks.GetBool(InlineKeys.Bold));
        Assert.True(state.PendingMarks.GetBool(InlineKeys.Italic));
        Assert.True(state.PendingMarks.GetBool(InlineKeys.Underline));
        Assert.True(state.PendingMarks.GetBool(InlineKeys.Strikethrough));
        Assert.True(state.PendingMarks.GetBool(InlineKeys.Code));
        Assert.True(editor.IsBoldActive);
        Assert.True(editor.IsItalicActive);
        Assert.True(editor.IsUnderlineActive);
        Assert.True(editor.IsStrikethroughActive);
        Assert.True(editor.IsInlineCodeActive);
    }

    [Fact]
    public void EnterKeysInsertNewlineAndSoftLineBreak()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("ab")),
            new NodePath(0),
            1);
        var editor = new EditorViewModel(state);

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Enter)));

        Assert.Equal(2, editor.Blocks.Count);
        Assert.Equal("a", TextOf(editor));
        Assert.Equal("b", Assert.IsAssignableFrom<TextBlockViewModel>(editor.Blocks[1]).Content.Text);
        Assert.Equal(new NodePath(1), state.Selection!.Start.Path);
        Assert.Equal(0, state.Selection.Start.Offset);

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Enter, KeyModifiers.Shift)));

        Assert.Equal(2, editor.Blocks.Count);
        Assert.Equal("\nb", Assert.IsAssignableFrom<TextBlockViewModel>(editor.Blocks[1]).Content.Text);
        Assert.Equal(1, state.Selection.Start.Offset);
    }

    [Fact]
    public void DeleteKeyGesturesDeleteCharactersAndWords()
    {
        var backspace = EditorAt("abc", 2);
        Assert.True(backspace.HandleKey(new KeyGesture(EditorKey.Backspace)));
        Assert.Equal("ac", TextOf(backspace));

        var delete = EditorAt("abc", 1);
        Assert.True(delete.HandleKey(new KeyGesture(EditorKey.Delete)));
        Assert.Equal("ac", TextOf(delete));

        var backwardWord = EditorAt("hello world", 11);
        Assert.True(backwardWord.HandleKey(new KeyGesture(EditorKey.Backspace, KeyModifiers.Control)));
        Assert.Equal("hello ", TextOf(backwardWord));

        var forwardWord = EditorAt("hello world", 0);
        Assert.True(forwardWord.HandleKey(new KeyGesture(EditorKey.Delete, KeyModifiers.Control)));
        Assert.Equal(" world", TextOf(forwardWord));
    }

    [Fact]
    public void TabGesturesIndentAndOutdentSelection()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("a"), TestHelpers.Paragraph("b")),
            new NodePath(1),
            0);
        var editor = new EditorViewModel(state);

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Tab)));
        Assert.Single(editor.Blocks);
        Assert.True(editor.Blocks[0].HasChildren);
        Assert.Equal(new NodePath(0, 0), editor.Blocks[0].Children[0].Path);

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Tab, KeyModifiers.Shift)));
        Assert.Equal(2, editor.Blocks.Count);
        Assert.Equal(new NodePath(1), editor.Blocks[1].Path);
        Assert.Empty(editor.Blocks[0].Children);
    }

    [Fact]
    public void HorizontalNavigationGesturesMoveCaretWithinAndAcrossBlocks()
    {
        var horizontal = EditorAt("ab cd", 5);
        Assert.True(horizontal.HandleKey(new KeyGesture(EditorKey.Left)));
        Assert.Equal(4, horizontal.State.Selection!.Start.Offset);
        Assert.True(horizontal.HandleKey(new KeyGesture(EditorKey.Right)));
        Assert.Equal(5, horizontal.State.Selection.Start.Offset);

        var line = EditorAt("ab\ncd", 5);
        Assert.True(line.HandleKey(new KeyGesture(EditorKey.Home)));
        Assert.Equal(3, line.State.Selection!.Start.Offset);
        Assert.True(line.HandleKey(new KeyGesture(EditorKey.End)));
        Assert.Equal(5, line.State.Selection.Start.Offset);
        line.SetCaret(new DocumentPosition(new NodePath(0), 0));
        Assert.True(line.HandleKey(new KeyGesture(EditorKey.End)));
        Assert.Equal(2, line.State.Selection!.Start.Offset);
        Assert.True(line.HandleKey(new KeyGesture(EditorKey.Home)));
        Assert.Equal(0, line.State.Selection.Start.Offset);

        var words = EditorAt("hello world", 0);
        Assert.True(words.HandleKey(new KeyGesture(EditorKey.Right, KeyModifiers.Control)));
        Assert.Equal(6, words.State.Selection!.Start.Offset);
        Assert.True(words.HandleKey(new KeyGesture(EditorKey.Left, KeyModifiers.Control)));
        Assert.Equal(0, words.State.Selection.Start.Offset);

        var documentState = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("abc"), TestHelpers.Paragraph("de")),
            new NodePath(1),
            1);
        var documentEditor = new EditorViewModel(documentState);
        Assert.True(documentEditor.HandleKey(new KeyGesture(EditorKey.Home, KeyModifiers.Control)));
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), documentState.Selection!.Start);
        Assert.True(documentEditor.HandleKey(new KeyGesture(EditorKey.End, KeyModifiers.Control)));
        Assert.Equal(new DocumentPosition(new NodePath(1), 2), documentState.Selection!.Start);
    }

    [Fact]
    public void ExtendNavigationGesturesKeepAnchorAndExtendSelection()
    {
        var right = EditorAt("abc", 1);
        Assert.True(right.HandleKey(new KeyGesture(EditorKey.Right, KeyModifiers.Shift)));
        Assert.Equal(new DocumentSelection(new NodePath(0), 1, 2), right.State.Selection);

        var left = EditorAt("abc", 2);
        Assert.True(left.HandleKey(new KeyGesture(EditorKey.Left, KeyModifiers.Shift)));
        Assert.Equal(new DocumentSelection(new NodePath(0), 1, 2), left.State.Selection);

        var wordRight = EditorAt("hello world", 0);
        Assert.True(wordRight.HandleKey(new KeyGesture(EditorKey.Right, KeyModifiers.Control | KeyModifiers.Shift)));
        Assert.Equal(new DocumentSelection(new NodePath(0), 0, 6), wordRight.State.Selection);

        var wordLeft = EditorAt("hello world", 11);
        Assert.True(wordLeft.HandleKey(new KeyGesture(EditorKey.Left, KeyModifiers.Control | KeyModifiers.Shift)));
        Assert.Equal(new DocumentSelection(new NodePath(0), 6, 11), wordLeft.State.Selection);

        var lineStart = EditorAt("ab\ncd", 5);
        Assert.True(lineStart.HandleKey(new KeyGesture(EditorKey.Home, KeyModifiers.Shift)));
        Assert.Equal(new DocumentSelection(new NodePath(0), 3, 5), lineStart.State.Selection);

        var lineEnd = EditorAt("ab\ncd", 0);
        Assert.True(lineEnd.HandleKey(new KeyGesture(EditorKey.End, KeyModifiers.Shift)));
        Assert.Equal(new DocumentSelection(new NodePath(0), 0, 2), lineEnd.State.Selection);

        var documentStartState = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("abc"), TestHelpers.Paragraph("de")),
            new NodePath(1),
            1);
        var documentStart = new EditorViewModel(documentStartState);
        Assert.True(documentStart.HandleKey(new KeyGesture(EditorKey.Home, KeyModifiers.Control | KeyModifiers.Shift)));
        Assert.Equal(
            new DocumentSelection(new DocumentPosition(new NodePath(0), 0), new DocumentPosition(new NodePath(1), 1)),
            documentStartState.Selection);

        var documentEndState = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("abc"), TestHelpers.Paragraph("de")),
            new NodePath(0),
            1);
        var documentEnd = new EditorViewModel(documentEndState);
        Assert.True(documentEnd.HandleKey(new KeyGesture(EditorKey.End, KeyModifiers.Control | KeyModifiers.Shift)));
        Assert.Equal(
            new DocumentSelection(new DocumentPosition(new NodePath(0), 1), new DocumentPosition(new NodePath(1), 2)),
            documentEndState.Selection);
    }

    [Fact]
    public void ReadOnlyEditorBlocksEditingKeysButAllowsNavigationAndCopy()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("ab"), TestHelpers.Paragraph("cd")),
            new NodePath(0),
            0,
            new NodePath(0),
            2);
        var fake = new FakeClipboard();
        var editor = new EditorViewModel(state) { Clipboard = fake, IsEditable = false };
        var before = state.Document;

        editor.InsertText("x");
        Assert.False(editor.HandleKey(new KeyGesture(EditorKey.Enter)));
        Assert.False(editor.HandleKey(new KeyGesture(EditorKey.Backspace)));
        Assert.False(editor.HandleKey(new KeyGesture(EditorKey.B, KeyModifiers.Control)));
        Assert.False(editor.HandleKey(new KeyGesture(EditorKey.Tab)));
        Assert.False(editor.HandleKey(new KeyGesture(EditorKey.X, KeyModifiers.Control)));
        Assert.False(editor.HandleKey(new KeyGesture(EditorKey.V, KeyModifiers.Control)));

        Assert.Same(before, state.Document);
        Assert.Equal(0, fake.SetCount);

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.C, KeyModifiers.Control)));
        Assert.Equal(1, fake.SetCount);
        Assert.Equal("ab", fake.Payload?.PlainText);

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Left)));
        Assert.Equal(new DocumentSelection(new NodePath(0), 0, 0), state.Selection);
        Assert.False(editor.CanUndo);
    }

    [Fact]
    public void HandleKeyUsesCustomKeymapPassedToConstructor()
    {
        var keymap = new StandardKeymap();
        var gesture = new KeyGesture(EditorKey.K, KeyModifiers.Control);
        keymap.Bind(gesture, EditorCommandIds.ToggleBold);
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("hi")),
            new NodePath(0),
            2);
        var editor = new EditorViewModel(state, keymap: keymap);

        Assert.True(editor.HandleKey(gesture));
        Assert.True(state.PendingMarks.GetBool(InlineKeys.Bold));
        Assert.False(editor.HandleKey(new KeyGesture(EditorKey.B, KeyModifiers.Control)));
    }

    [Fact]
    public void InsertTextRoutesThroughDefaultMarkdownShortcuts()
    {
        var headingState = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph()),
            new NodePath(0),
            0);
        var headingEditor = new EditorViewModel(headingState);

        headingEditor.InsertText("#");
        Assert.Equal("#", TextOf(headingEditor));
        headingEditor.InsertText(" ");

        var heading = Assert.IsType<HeadingBlockViewModel>(Assert.Single(headingEditor.Blocks));
        Assert.Equal(BlockTypes.Heading, headingState.Document.Root.Children[0].Type);
        Assert.Equal(1, heading.Level);
        Assert.True(heading.Content.IsEmpty);
        Assert.Equal(0, heading.CaretOffset);

        var inlineState = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("**bold*")),
            new NodePath(0),
            7);
        var inlineEditor = new EditorViewModel(inlineState);

        inlineEditor.InsertText("*");

        var block = Assert.IsType<ParagraphBlockViewModel>(inlineEditor.Blocks[0]);
        Assert.Equal("bold", block.Content.Text);
        var run = Assert.Single(block.Content.Runs);
        Assert.True(run.Bold);
        Assert.Equal(4, block.CaretOffset);

        var ruleState = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("---")),
            new NodePath(0),
            3);
        var ruleEditor = new EditorViewModel(ruleState);

        Assert.True(ruleEditor.InsertNewline());

        Assert.IsType<DividerBlockViewModel>(ruleEditor.Blocks[0]);
        Assert.IsType<ParagraphBlockViewModel>(ruleEditor.Blocks[1]);
        Assert.Equal(new NodePath(1), ruleState.Selection!.Start.Path);
    }

    [Fact]
    public void InsertTextIgnoresEmptyInputAndReadOnlyState()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("a")),
            new NodePath(0),
            1);
        var editor = new EditorViewModel(state);

        editor.InsertText(string.Empty);
        Assert.Equal("a", TextOf(editor));
        Assert.False(editor.CanUndo);

        editor.IsEditable = false;
        editor.InsertText("b");

        Assert.Equal("a", TextOf(editor));
        Assert.False(editor.CanUndo);
    }
}
