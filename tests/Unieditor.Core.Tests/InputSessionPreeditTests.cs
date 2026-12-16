using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class InputSessionPreeditTests
{
    private static EditorState DocumentState(string text, int caretOffset)
    {
        return InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph(text)),
            caretOffset);
    }

    [Fact]
    public void PreeditSequenceCoalescesIntoOneUndoEntryAndCommitSealsIt()
    {
        var state = EditorState.Blank();
        var session = new InputSession(state);
        Assert.Equal(string.Empty, session.Text);
        Assert.False(session.IsComposing);
        Assert.Equal(-1, session.PreeditStart);
        Assert.Equal(0, session.PreeditLength);

        Assert.True(session.Preedit("n"));
        Assert.Equal("n", session.Text);
        Assert.True(session.IsComposing);
        Assert.Equal(0, session.PreeditStart);
        Assert.Equal(1, session.PreeditLength);
        Assert.Equal(new CompositionRange(new NodePath(0), 0, 1), state.Composition);
        Assert.Equal(new DocumentPosition(new NodePath(0), 1), state.Selection!.Start);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Composition, state.History.UndoEntries[^1].Kind);
        Assert.True(state.History.IsGroupOpen);

        Assert.False(session.Preedit("n"));
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(session.Preedit("ni"));
        Assert.Equal("ni", session.Text);
        Assert.Equal(2, session.PreeditLength);
        Assert.Equal(new CompositionRange(new NodePath(0), 0, 2), state.Composition);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(2, session.SelectionStart);
        Assert.Equal(2, session.SelectionEnd);

        Assert.True(session.Preedit("你"));
        Assert.Equal("你", session.Text);
        Assert.Equal(1, session.PreeditLength);
        Assert.Equal(new CompositionRange(new NodePath(0), 0, 1), state.Composition);
        Assert.Equal(1, state.History.UndoCount);

        Assert.False(session.Commit());
        Assert.Equal("你", session.Text);
        Assert.Equal("你", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.False(session.IsComposing);
        Assert.Equal(-1, session.PreeditStart);
        Assert.Equal(0, session.PreeditLength);
        Assert.Null(state.Composition);
        Assert.False(state.History.IsGroupOpen);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        session.Refresh();
        Assert.Equal(string.Empty, state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(string.Empty, session.Text);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), state.Selection!.Start);
        Assert.False(state.CanUndo);
        Assert.True(state.CanRedo);

        Assert.True(state.Redo());
        session.Refresh();
        Assert.Equal("你", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("你", session.Text);
        Assert.Equal(new DocumentPosition(new NodePath(0), 1), state.Selection!.Start);
    }

    [Fact]
    public void CommitWithDifferentTextReplacesPreeditInSameUndoStep()
    {
        var state = EditorState.Blank();
        var session = new InputSession(state);
        Assert.True(session.Preedit("n"));
        Assert.True(session.Preedit("ni"));

        Assert.True(session.Commit("你"));

        Assert.Equal("你", session.Text);
        Assert.Equal("你", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.False(session.IsComposing);
        Assert.Null(state.Composition);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Composition, state.History.UndoEntries[^1].Kind);
        Assert.False(state.History.IsGroupOpen);

        Assert.True(state.Undo());
        session.Refresh();
        Assert.Equal(string.Empty, state.Document.Root.Children[0].Delta!.PlainText);
        Assert.True(state.Redo());
        session.Refresh();
        Assert.Equal("你", state.Document.Root.Children[0].Delta!.PlainText);
    }

    [Fact]
    public void PreeditOverSelectionCancelsBackToOriginalDocumentAndSelectionWithoutHistory()
    {
        var originalSelection = new DocumentSelection(new NodePath(0), 1, 4);
        var state = new EditorState(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("Hello")),
            originalSelection);
        var session = new InputSession(state);

        Assert.True(session.Preedit("n"));
        Assert.Equal("Hno", session.Text);
        Assert.Equal(2, session.SelectionStart);
        Assert.Equal(2, session.SelectionEnd);
        Assert.Equal(new CompositionRange(new NodePath(0), 1, 1), state.Composition);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(session.Cancel());

        Assert.Equal("Hello", session.Text);
        Assert.Equal("Hello", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(originalSelection, state.Selection);
        Assert.Equal(1, session.SelectionStart);
        Assert.Equal(4, session.SelectionEnd);
        Assert.False(session.IsComposing);
        Assert.Equal(-1, session.PreeditStart);
        Assert.Equal(0, session.PreeditLength);
        Assert.Null(state.Composition);
        Assert.False(state.History.IsGroupOpen);
        Assert.Equal(0, state.History.UndoCount);
        Assert.False(state.CanUndo);
        Assert.False(state.CanRedo);
        Assert.False(session.Cancel());
    }

    [Fact]
    public void CancelRestoresCollapsedCaretAndLeavesNoUndoEntry()
    {
        var state = DocumentState("Hello", 2);
        var session = new InputSession(state);

        Assert.True(session.Preedit("你"));
        Assert.True(session.Preedit("你好"));
        Assert.Equal("He你好llo", session.Text);
        Assert.Equal(2, session.PreeditStart);
        Assert.Equal(2, session.PreeditLength);
        Assert.Equal(1, state.History.UndoCount);
        Assert.True(state.History.IsGroupOpen);

        Assert.True(session.Cancel());

        Assert.Equal("Hello", session.Text);
        Assert.Equal("Hello", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            state.Selection);
        Assert.Equal(2, session.SelectionStart);
        Assert.Equal(2, session.SelectionEnd);
        Assert.False(session.IsComposing);
        Assert.Null(state.Composition);
        Assert.False(state.History.IsGroupOpen);
        Assert.Equal(0, state.History.UndoCount);
        Assert.False(state.CanUndo);
    }

    [Fact]
    public void CancelPreservesHistorySuppliedBeforeComposition()
    {
        var state = EditorState.Blank();
        var session = new InputSession(state);
        Assert.True(TextEditingCommands.InsertText(state, "a"));
        Assert.Equal(1, state.History.UndoCount);
        session.Refresh();
        Assert.Equal(1, session.SelectionStart);

        Assert.True(session.Preedit("n"));
        Assert.Equal("an", session.Text);
        Assert.Equal(2, state.History.UndoCount);

        Assert.True(session.Cancel());

        Assert.Equal("a", session.Text);
        Assert.Equal("a", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(1, state.History.UndoCount);
        Assert.True(state.History.CanUndo);
        Assert.Equal(1, session.SelectionStart);

        Assert.True(state.Undo());
        session.Refresh();
        Assert.Equal(string.Empty, state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(string.Empty, session.Text);
    }

    [Fact]
    public void CancelOverSelectionWithExistingUndoRestoresSelectionContentAndHistory()
    {
        var state = new EditorState(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("Hello")),
            new DocumentSelection(new NodePath(0), 1, 4));
        var session = new InputSession(state);
        Assert.True(TextEditingCommands.InsertText(state, "X"));
        Assert.Equal("HXo", state.Document.Root.Children[0].Delta!.PlainText);
        session.Refresh();
        Assert.Equal(1, state.History.UndoCount);

        state.SetSelection(new DocumentSelection(new NodePath(0), 1, 2));
        var originalSelection = state.Selection;
        Assert.Equal(1, state.History.UndoCount);
        Assert.True(session.Preedit("n"));
        Assert.Equal("Hno", session.Text);
        Assert.Equal(2, state.History.UndoCount);
        Assert.True(session.Cancel());
        Assert.Equal("HXo", session.Text);
        Assert.Equal(originalSelection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal("Hello", state.Document.Root.Children[0].Delta!.PlainText);
    }

    [Fact]
    public void PreeditWithEmptyStringCancelsAndSameTextIsNoOp()
    {
        var state = DocumentState("Hello", 2);
        var session = new InputSession(state);
        Assert.False(session.Preedit(string.Empty));
        Assert.Equal("Hello", session.Text);

        Assert.True(session.Preedit("n"));
        Assert.True(session.IsComposing);
        Assert.True(session.Preedit(string.Empty));
        Assert.False(session.IsComposing);
        Assert.Equal("Hello", session.Text);
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void PreeditOverSelectionReplacesSelectionAndCommitKeepsResult()
    {
        var state = new EditorState(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("Hello")),
            new DocumentSelection(new NodePath(0), 1, 4));
        var session = new InputSession(state);

        Assert.True(session.Preedit("n"));
        Assert.True(session.Preedit("你"));
        Assert.Equal("H你o", session.Text);
        Assert.Equal(new CompositionRange(new NodePath(0), 1, 1), state.Composition);
        Assert.False(session.Commit());
        Assert.False(session.IsComposing);
        Assert.Null(state.Composition);
        Assert.Equal("H你o", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        session.Refresh();
        Assert.Equal("Hello", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(
            new DocumentSelection(new NodePath(0), 1, 4),
            state.Selection);
        Assert.True(state.Redo());
        session.Refresh();
        Assert.Equal("H你o", state.Document.Root.Children[0].Delta!.PlainText);
    }

    [Fact]
    public void PreeditCommitWithDifferentTextCanIncludeNewlines()
    {
        var state = EditorState.Blank();
        var session = new InputSession(state);
        Assert.True(session.Preedit("n"));
        Assert.True(session.Commit("A\nB"));

        Assert.Equal("A\nB", session.Text);
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal("A", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("B", state.Document.Root.Children[1].Delta!.PlainText);
        Assert.Null(state.Composition);
        Assert.False(session.IsComposing);
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void DirectCommitWithoutPreeditUsesTypingOrStructuralHistory()
    {
        var collapsed = DocumentState("Hello", 2);
        var collapsedSession = new InputSession(collapsed);
        Assert.False(collapsedSession.Commit());
        Assert.False(collapsedSession.Commit(string.Empty));
        Assert.Equal(0, collapsed.History.UndoCount);

        Assert.True(collapsedSession.Commit("X"));
        Assert.Equal("HeXllo", collapsedSession.Text);
        Assert.Equal(HistoryKind.Typing, collapsed.History.UndoEntries[^1].Kind);
        Assert.Equal(1, collapsed.History.UndoCount);
        Assert.Null(collapsed.Composition);

        var ranged = new EditorState(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("Hello")),
            new DocumentSelection(new NodePath(0), 1, 4));
        var rangedSession = new InputSession(ranged);
        Assert.True(rangedSession.Commit("X"));
        Assert.Equal("HXo", rangedSession.Text);
        Assert.Equal(HistoryKind.Structural, ranged.History.UndoEntries[^1].Kind);
        Assert.Equal(1, ranged.History.UndoCount);
        Assert.Null(ranged.Composition);
    }

    [Fact]
    public void TypingAfterCommitCreatesASeparateUndoStep()
    {
        var state = EditorState.Blank();
        var session = new InputSession(state);
        Assert.True(session.Preedit("n"));
        Assert.True(session.Preedit("ni"));
        Assert.True(session.Commit("你"));
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(TextEditingCommands.InsertText(state, "!"));
        session.Refresh();
        Assert.Equal("你!", session.Text);
        Assert.Equal(2, state.History.UndoCount);
        Assert.Equal(HistoryKind.Typing, state.History.UndoEntries[^1].Kind);

        Assert.True(state.Undo());
        session.Refresh();
        Assert.Equal("你", session.Text);
        Assert.True(state.Undo());
        session.Refresh();
        Assert.Equal(string.Empty, session.Text);
        Assert.True(state.Redo());
        session.Refresh();
        Assert.Equal("你", session.Text);
        Assert.True(state.Redo());
        session.Refresh();
        Assert.Equal("你!", session.Text);
    }

    [Fact]
    public void PreeditAfterPriorTypingUndoesInSeparateSteps()
    {
        var state = EditorState.Blank();
        var session = new InputSession(state);
        Assert.True(TextEditingCommands.InsertText(state, "a"));
        session.Refresh();
        Assert.True(session.Preedit("n"));
        Assert.True(session.Commit("你"));
        Assert.Equal("a你", session.Text);
        Assert.Equal(2, state.History.UndoCount);

        Assert.True(state.Undo());
        session.Refresh();
        Assert.Equal("a", session.Text);
        Assert.True(state.Undo());
        session.Refresh();
        Assert.Equal(string.Empty, session.Text);
    }

    [Fact]
    public void PreeditHandlesSurrogatePairsAndGraphemeOffsets()
    {
        var state = DocumentState("ab", 1);
        var session = new InputSession(state);

        Assert.True(session.Preedit("😀"));
        Assert.Equal("a😀b", session.Text);
        Assert.Equal(1, session.PreeditStart);
        Assert.Equal(2, session.PreeditLength);
        Assert.Equal(new CompositionRange(new NodePath(0), 1, 2), state.Composition);
        Assert.Equal(3, session.SelectionStart);

        Assert.True(session.Preedit("a😀"));
        Assert.Equal(5, session.Text.Length);
        Assert.Equal(1, session.PreeditStart);
        Assert.Equal(3, session.PreeditLength);
        Assert.False(session.Commit());
        Assert.Equal("aa😀b", session.Text);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        session.Refresh();
        Assert.Equal("ab", session.Text);
        Assert.Equal(1, session.SelectionStart);
        Assert.True(state.Redo());
        session.Refresh();
        Assert.Equal("aa😀b", session.Text);
        Assert.Equal(4, session.SelectionStart);
    }

    [Fact]
    public void CancelRestoresRedoStackThatExistedBeforeComposition()
    {
        var state = EditorState.Blank();
        var session = new InputSession(state);
        Assert.True(TextEditingCommands.InsertText(state, "a"));
        Assert.True(state.Undo());
        session.Refresh();
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal(1, state.History.RedoCount);

        Assert.True(session.Preedit("n"));
        Assert.Equal("n", session.Text);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(0, state.History.RedoCount);

        Assert.True(session.Cancel());
        Assert.Equal(string.Empty, session.Text);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal(1, state.History.RedoCount);
        Assert.True(state.CanRedo);

        Assert.True(state.Redo());
        session.Refresh();
        Assert.Equal("a", session.Text);
    }

    [Fact]
    public void PreeditOperationsAreSafeWithoutTextBlocks()
    {
        var document = new Document(new Node(BlockTypes.Page, children: [new Node(BlockTypes.Divider)]));
        var state = new EditorState(document);
        var session = new InputSession(state);

        Assert.False(session.Preedit("n"));
        Assert.False(session.Commit("x"));
        Assert.False(session.Cancel());
        Assert.False(session.IsComposing);
        Assert.Equal(-1, session.PreeditStart);
        Assert.Equal(0, session.PreeditLength);
        Assert.Equal(0, state.History.UndoCount);
    }
}
