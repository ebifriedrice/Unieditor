using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class SelectionCommandsTests
{
    private static EditorState StateAt(Document document, int offset, NodePath? path = null)
    {
        return new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path ?? new NodePath(0), offset)));
    }

    [Fact]
    public void SelectAllCoversFirstToLastTextBlockAndDoesNotCreateUndo()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Hello")),
                new Node(BlockTypes.Divider),
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("World")),
            ]));
        var state = StateAt(document, 2);

        Assert.True(SelectionCommands.SelectAll(state));

        Assert.Equal(
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 0),
                new DocumentPosition(new NodePath(2), 5)),
            state.Selection);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), state.SelectionAnchor);
        Assert.Equal(0, state.History.UndoCount);
        Assert.False(SelectionCommands.SelectAll(state));

        var emptyState = new EditorState(EditingTestHelpers.BlankPage());
        Assert.False(SelectionCommands.SelectAll(emptyState));
        Assert.Null(emptyState.Selection);
    }

    [Fact]
    public void MoveLeftAndRightFollowGraphemesAndCrossBlocksSkippingNonText()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("A😀e\u0301")),
                new Node(BlockTypes.Divider),
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("B")),
            ]));
        var state = StateAt(document, 0);
        var path = new NodePath(0);
        var other = new NodePath(2);

        Assert.False(SelectionCommands.MoveLeft(state));
        Assert.True(SelectionCommands.MoveRight(state));
        Assert.Equal(new DocumentPosition(path, 1), state.Selection!.Start);
        Assert.True(SelectionCommands.MoveRight(state));
        Assert.Equal(new DocumentPosition(path, 3), state.Selection!.Start);
        Assert.True(SelectionCommands.MoveRight(state));
        Assert.Equal(new DocumentPosition(path, 5), state.Selection!.Start);

        Assert.True(SelectionCommands.MoveRight(state));
        Assert.Equal(new DocumentPosition(other, 0), state.Selection!.Start);
        Assert.Equal(new DocumentPosition(other, 0), state.SelectionAnchor);
        Assert.True(SelectionCommands.MoveRight(state));
        Assert.Equal(new DocumentPosition(other, 1), state.Selection!.Start);
        Assert.False(SelectionCommands.MoveRight(state));

        Assert.True(SelectionCommands.MoveLeft(state));
        Assert.Equal(new DocumentPosition(other, 0), state.Selection!.Start);
        Assert.True(SelectionCommands.MoveLeft(state));
        Assert.Equal(new DocumentPosition(path, 5), state.Selection!.Start);
        Assert.True(SelectionCommands.MoveLeft(state));
        Assert.Equal(new DocumentPosition(path, 3), state.Selection!.Start);
        Assert.True(SelectionCommands.MoveLeft(state));
        Assert.Equal(new DocumentPosition(path, 1), state.Selection!.Start);
        Assert.True(SelectionCommands.MoveLeft(state));
        Assert.Equal(new DocumentPosition(path, 0), state.Selection!.Start);
        Assert.False(SelectionCommands.MoveLeft(state));

        Assert.Null(SelectionCommands.GetPositionLeft(state, new DocumentPosition(path, 0)));
        Assert.Null(SelectionCommands.GetPositionRight(state, new DocumentPosition(other, 1)));
        Assert.Equal(new DocumentPosition(other, 0), SelectionCommands.GetPositionRight(state, new DocumentPosition(path, 5)));
    }

    [Fact]
    public void MoveWithoutExtendCollapsesRangeToStartOrEnd()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var state = new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 1),
                new DocumentPosition(new NodePath(1), 3)));

        Assert.True(SelectionCommands.MoveLeft(state));
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)), state.Selection);
        Assert.Equal(new DocumentPosition(new NodePath(0), 1), state.SelectionAnchor);

        state.SetSelection(new DocumentSelection(
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(1), 3)));

        Assert.True(SelectionCommands.MoveRight(state));
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 3)), state.Selection);

        state.SetSelection(new DocumentSelection(
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(1), 3)));
        Assert.True(SelectionCommands.MoveWordLeft(state));
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)), state.Selection);

        state.SetSelection(new DocumentSelection(
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(1), 3)));
        Assert.True(SelectionCommands.MoveWordRight(state));
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 3)), state.Selection);
    }

    [Fact]
    public void ExtendSelectionKeepsAnchorAcrossDirectionChanges()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var documentState = StateAt(document, 4);
        var path = new NodePath(0);

        Assert.True(SelectionCommands.MoveLeft(documentState, extend: true));
        Assert.Equal(new DocumentSelection(new DocumentPosition(path, 3), new DocumentPosition(path, 4)), documentState.Selection);
        Assert.Equal(new DocumentPosition(path, 4), documentState.SelectionAnchor);

        Assert.True(SelectionCommands.MoveRight(documentState, extend: true));
        Assert.True(documentState.Selection!.IsCollapsed);
        Assert.Equal(new DocumentPosition(path, 4), documentState.Selection.Start);

        Assert.True(SelectionCommands.MoveRight(documentState, extend: true));
        Assert.Equal(new DocumentSelection(new DocumentPosition(path, 4), new DocumentPosition(path, 5)), documentState.Selection);
        Assert.Equal(new DocumentPosition(path, 4), documentState.SelectionAnchor);

        var reverseState = StateAt(document, 4);
        reverseState.ExtendSelection(new DocumentPosition(path, 1));
        Assert.Equal(new DocumentPosition(path, 4), reverseState.SelectionAnchor);

        Assert.True(SelectionCommands.MoveRight(reverseState, extend: true));
        Assert.Equal(new DocumentSelection(new DocumentPosition(path, 2), new DocumentPosition(path, 4)), reverseState.Selection);
        Assert.Equal(new DocumentPosition(path, 4), reverseState.SelectionAnchor);

        Assert.True(SelectionCommands.MoveLeft(reverseState, extend: true));
        Assert.Equal(new DocumentSelection(new DocumentPosition(path, 1), new DocumentPosition(path, 4)), reverseState.Selection);

        Assert.False(SelectionCommands.MoveLeft(StateAt(document, 0), extend: true));
    }

    [Fact]
    public void ExtendSelectionCrossesBlocksAndJumpsNonTextAtBoundaries()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Hi")),
                new Node(BlockTypes.Divider),
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Yo")),
            ]));
        var state = StateAt(document, 2);

        Assert.True(SelectionCommands.MoveRight(state, extend: true));
        Assert.Equal(
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 2),
                new DocumentPosition(new NodePath(2), 0)),
            state.Selection);
        Assert.Equal(new DocumentPosition(new NodePath(0), 2), state.SelectionAnchor);

        state.SetCaret(new DocumentPosition(new NodePath(2), 0));
        Assert.True(SelectionCommands.MoveLeft(state, extend: true));
        Assert.Equal(
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 2),
                new DocumentPosition(new NodePath(2), 0)),
            state.Selection);
        Assert.Equal(new DocumentPosition(new NodePath(2), 0), state.SelectionAnchor);
    }

    [Fact]
    public void WordMovementUsesBoundariesAndCrossesBlocks()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("hello world", "next");
        var state = StateAt(document, 0);
        var first = new NodePath(0);
        var second = new NodePath(1);

        Assert.True(SelectionCommands.MoveWordRight(state));
        Assert.Equal(new DocumentPosition(first, 6), state.Selection!.Start);
        Assert.True(SelectionCommands.MoveWordRight(state));
        Assert.Equal(new DocumentPosition(first, 11), state.Selection!.Start);
        Assert.True(SelectionCommands.MoveWordRight(state));
        Assert.Equal(new DocumentPosition(second, 0), state.Selection!.Start);
        Assert.True(SelectionCommands.MoveWordRight(state));
        Assert.Equal(new DocumentPosition(second, 4), state.Selection!.Start);
        Assert.False(SelectionCommands.MoveWordRight(state));

        Assert.True(SelectionCommands.MoveWordLeft(state));
        Assert.Equal(new DocumentPosition(second, 0), state.Selection!.Start);
        Assert.True(SelectionCommands.MoveWordLeft(state));
        Assert.Equal(new DocumentPosition(first, 11), state.Selection!.Start);
        Assert.True(SelectionCommands.MoveWordLeft(state));
        Assert.Equal(new DocumentPosition(first, 6), state.Selection!.Start);
        Assert.True(SelectionCommands.MoveWordLeft(state));
        Assert.Equal(new DocumentPosition(first, 0), state.Selection!.Start);
        Assert.False(SelectionCommands.MoveWordLeft(state));

        Assert.Equal(new DocumentPosition(first, 0), SelectionCommands.GetWordLeft(state, new DocumentPosition(first, 6)));
        Assert.Equal(new DocumentPosition(first, 6), SelectionCommands.GetWordRight(state, new DocumentPosition(first, 0)));
        Assert.Null(SelectionCommands.GetWordLeft(state, new DocumentPosition(first, 0)));
        Assert.Null(SelectionCommands.GetWordRight(state, new DocumentPosition(second, 4)));
    }

    [Fact]
    public void WordMovementHandlesPunctuationAndExtend()
    {
        var document = EditingTestHelpers.SingleParagraphDocument("foo,  bar!");
        var state = StateAt(document, 0);
        var path = new NodePath(0);

        Assert.True(SelectionCommands.MoveWordRight(state));
        Assert.Equal(new DocumentPosition(path, 6), state.Selection!.Start);
        Assert.True(SelectionCommands.MoveWordRight(state));
        Assert.Equal(new DocumentPosition(path, 10), state.Selection!.Start);
        Assert.False(SelectionCommands.MoveWordRight(state));
        Assert.True(SelectionCommands.MoveWordLeft(state));
        Assert.Equal(new DocumentPosition(path, 6), state.Selection!.Start);
        Assert.True(SelectionCommands.MoveWordLeft(state));
        Assert.Equal(new DocumentPosition(path, 0), state.Selection!.Start);
        Assert.False(SelectionCommands.MoveWordLeft(state));

        state.SetCaret(new DocumentPosition(path, 0));
        Assert.True(SelectionCommands.MoveWordRight(state, extend: true));
        Assert.Equal(new DocumentSelection(new DocumentPosition(path, 0), new DocumentPosition(path, 6)), state.Selection);
        Assert.Equal(new DocumentPosition(path, 0), state.SelectionAnchor);
    }

    [Fact]
    public void LineStartAndEndUseSoftNewlinesInsideBlock()
    {
        var document = EditingTestHelpers.ParagraphDocument("one\ntwo\nthree", "other");
        var state = StateAt(document, 5);
        var path = new NodePath(0);

        Assert.True(SelectionCommands.MoveLineStart(state));
        Assert.Equal(new DocumentPosition(path, 4), state.Selection!.Start);
        Assert.False(SelectionCommands.MoveLineStart(state));

        Assert.True(SelectionCommands.MoveLineEnd(state));
        Assert.Equal(new DocumentPosition(path, 7), state.Selection!.Start);
        Assert.False(SelectionCommands.MoveLineEnd(state));

        state.SetCaret(new DocumentPosition(path, 2));
        Assert.True(SelectionCommands.MoveLineStart(state));
        Assert.Equal(new DocumentPosition(path, 0), state.Selection!.Start);

        Assert.True(SelectionCommands.MoveLineEnd(state));
        Assert.Equal(new DocumentPosition(path, 3), state.Selection!.Start);

        state.SetCaret(new DocumentPosition(path, 13));
        Assert.False(SelectionCommands.MoveLineEnd(state));
        Assert.True(SelectionCommands.MoveLineStart(state));
        Assert.Equal(new DocumentPosition(path, 8), state.Selection!.Start);

        state.SetSelection(new DocumentSelection(
            new DocumentPosition(path, 9),
            new DocumentPosition(new NodePath(1), 3)));
        Assert.True(SelectionCommands.MoveLineStart(state));
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 8)), state.Selection);
        Assert.Equal(new DocumentPosition(path, 8), state.SelectionAnchor);

        state.SetSelection(new DocumentSelection(
            new DocumentPosition(path, 1),
            new DocumentPosition(new NodePath(1), 3)));
        Assert.True(SelectionCommands.MoveLineEnd(state));
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 5)), state.Selection);

        state.SetCaret(new DocumentPosition(path, 5));
        Assert.True(SelectionCommands.MoveLineStart(state, extend: true));
        Assert.Equal(new DocumentSelection(new DocumentPosition(path, 4), new DocumentPosition(path, 5)), state.Selection);
        Assert.Equal(new DocumentPosition(path, 5), state.SelectionAnchor);
    }

    [Fact]
    public void DocumentStartAndEndMoveAndExtend()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("One")),
                new Node(BlockTypes.Divider),
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Two")),
            ]));
        var state = StateAt(document, 1);
        var first = new NodePath(0);
        var last = new NodePath(2);

        Assert.True(SelectionCommands.MoveDocumentEnd(state));
        Assert.Equal(new DocumentPosition(last, 3), state.Selection!.Start);
        Assert.False(SelectionCommands.MoveDocumentEnd(state));
        Assert.True(SelectionCommands.MoveDocumentStart(state));
        Assert.Equal(new DocumentPosition(first, 0), state.Selection!.Start);
        Assert.False(SelectionCommands.MoveDocumentStart(state));

        Assert.True(SelectionCommands.MoveDocumentEnd(state, extend: true));
        Assert.Equal(
            new DocumentSelection(
                new DocumentPosition(first, 0),
                new DocumentPosition(last, 3)),
            state.Selection);
        Assert.Equal(new DocumentPosition(first, 0), state.SelectionAnchor);

        Assert.True(SelectionCommands.MoveDocumentStart(state, extend: true));
        Assert.True(state.Selection!.IsCollapsed);
        Assert.Equal(new DocumentPosition(first, 0), state.Selection.Start);
        Assert.Equal(new DocumentPosition(first, 0), state.SelectionAnchor);

        state.SetSelection(new DocumentSelection(
            new DocumentPosition(first, 1),
            new DocumentPosition(last, 2)));
        Assert.True(SelectionCommands.MoveDocumentEnd(state));
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(last, 3)), state.Selection);
    }

    [Fact]
    public void NavigationNeverCreatesUndoEntriesAndSealsTypingGroup()
    {
        var state = EditorState.Blank();
        var path = new NodePath(0);
        var typing = EditingTestHelpers.TypingInsert(state, path, 0, "ab");
        Assert.True(state.Apply(typing));
        Assert.Equal(1, state.History.UndoCount);
        Assert.True(state.History.IsGroupOpen);

        Assert.True(SelectionCommands.MoveLeft(state));
        Assert.False(state.History.IsGroupOpen);
        Assert.Equal(1, state.History.UndoCount);
        Assert.False(state.CanRedo);

        Assert.True(SelectionCommands.MoveLeft(state, extend: true));
        Assert.Equal(1, state.History.UndoCount);
        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(1, state.History.UndoCount);
        Assert.True(SelectionCommands.MoveDocumentStart(state));
        Assert.Equal(1, state.History.UndoCount);
        Assert.True(SelectionCommands.MoveWordRight(state));
        Assert.Equal(1, state.History.UndoCount);
        state.SetCaret(new DocumentPosition(path, 0));
        Assert.True(SelectionCommands.MoveLineEnd(state));
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void CommandsNoOpWithoutSelection()
    {
        var state = new EditorState(EditingTestHelpers.BlankPage());
        Assert.Null(state.Selection);

        Assert.False(SelectionCommands.MoveLeft(state));
        Assert.False(SelectionCommands.MoveRight(state));
        Assert.False(SelectionCommands.MoveWordLeft(state));
        Assert.False(SelectionCommands.MoveWordRight(state));
        Assert.False(SelectionCommands.MoveLineStart(state));
        Assert.False(SelectionCommands.MoveLineEnd(state));
        Assert.False(SelectionCommands.MoveDocumentStart(state));
        Assert.False(SelectionCommands.MoveDocumentEnd(state));
        Assert.Null(SelectionCommands.GetPositionLeft(state, new DocumentPosition(new NodePath(0), 0)));
    }
}
