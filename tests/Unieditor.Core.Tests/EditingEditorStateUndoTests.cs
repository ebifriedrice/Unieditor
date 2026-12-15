using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class EditingEditorStateUndoTests
{
    private static Attributes BoldMarks()
    {
        return Attributes.From([new KeyValuePair<string, JsonNode?>(InlineKeys.Bold, true)]);
    }

    [Fact]
    public void TypingTransactionsCoalesceAndUndoRedoRestoreDocumentAndSelection()
    {
        var state = EditorState.Blank();
        var path = new NodePath(0);
        var initialDocument = state.Document;
        Assert.True(state.Apply(EditingTestHelpers.TypingInsert(state, path, 0, "a")));
        Assert.True(state.Apply(EditingTestHelpers.TypingInsert(state, path, 1, "b")));

        Assert.Equal("ab", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 2)), state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.True(state.CanUndo);
        Assert.False(state.CanRedo);

        EditorStateChangedEventArgs? captured = null;
        var eventCount = 0;
        state.Changed += (_, args) =>
        {
            eventCount++;
            captured = args;
        };

        Assert.True(state.Undo());

        Assert.Equal(1, eventCount);
        Assert.Same(initialDocument, state.Document);
        Assert.Equal("", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 0)), state.Selection);
        Assert.Equal(new DocumentPosition(path, 0), state.SelectionAnchor);
        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.Null(state.Composition);
        Assert.False(state.CanUndo);
        Assert.True(state.CanRedo);
        Assert.NotNull(captured);
        Assert.True(captured!.DocumentChanged);
        Assert.True(captured.SelectionChanged);
        Assert.Equal(EditorChangeSource.Undo, captured.Source);
        Assert.Null(captured.Transaction);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 2)), captured.OldSelection);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 0)), captured.NewSelection);

        Assert.False(state.Undo());
        Assert.Equal(1, eventCount);

        captured = null;
        Assert.True(state.Redo());

        Assert.Equal(2, eventCount);
        Assert.Equal("ab", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 2)), state.Selection);
        Assert.Equal(new DocumentPosition(path, 2), state.SelectionAnchor);
        Assert.True(state.CanUndo);
        Assert.False(state.CanRedo);
        Assert.NotNull(captured);
        Assert.True(captured!.DocumentChanged);
        Assert.True(captured.SelectionChanged);
        Assert.Equal(EditorChangeSource.Redo, captured.Source);
        Assert.Null(captured.Transaction);

        Assert.False(state.Redo());
        Assert.Equal(2, eventCount);
    }

    [Fact]
    public void StructuralEditsSplitTypingGroupsAndUndoUnwindsInOrder()
    {
        var state = EditorState.Blank();
        var path = new NodePath(0);
        Assert.True(state.Apply(EditingTestHelpers.TypingInsert(state, path, 0, "a")));

        var structural = state.CreateTransaction();
        structural.SetDelta(path, TextDelta.FromPlainText("a!"));
        structural.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 2)));
        structural.HistoryKind = HistoryKind.Structural;
        Assert.True(state.Apply(structural));
        Assert.True(state.Apply(EditingTestHelpers.TypingInsert(state, path, 2, "b")));

        Assert.Equal(3, state.History.UndoCount);
        Assert.Equal("a!b", state.Document.GetNode(path).Delta!.PlainText);

        Assert.True(state.Undo());
        Assert.Equal("a!", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 2)), state.Selection);

        Assert.True(state.Undo());
        Assert.Equal("a", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 1)), state.Selection);

        Assert.True(state.Undo());
        Assert.Equal("", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 0)), state.Selection);
        Assert.False(state.CanUndo);

        Assert.True(state.Redo());
        Assert.Equal("a", state.Document.GetNode(path).Delta!.PlainText);
        Assert.True(state.Redo());
        Assert.Equal("a!", state.Document.GetNode(path).Delta!.PlainText);
        Assert.True(state.Redo());
        Assert.Equal("a!b", state.Document.GetNode(path).Delta!.PlainText);
    }

    [Fact]
    public void ManualSelectionChangeSealsOpenTypingGroupAndIsNotUndoable()
    {
        var state = EditorState.Blank();
        var path = new NodePath(0);
        Assert.True(state.Apply(EditingTestHelpers.TypingInsert(state, path, 0, "a")));
        Assert.True(state.History.IsGroupOpen);

        state.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 0)));

        Assert.Equal(1, state.History.UndoCount);
        Assert.False(state.History.IsGroupOpen);

        Assert.True(state.Apply(EditingTestHelpers.TypingInsert(state, path, 0, "b")));
        Assert.Equal(2, state.History.UndoCount);
        Assert.True(state.History.IsGroupOpen);
        Assert.Equal("ba", state.Document.GetNode(path).Delta!.PlainText);

        Assert.True(state.Undo());

        Assert.Equal("a", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 0)), state.Selection);
        Assert.Equal(new DocumentPosition(path, 0), state.SelectionAnchor);

        Assert.True(state.Undo());

        Assert.Equal("", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 0)), state.Selection);
    }

    [Fact]
    public void ExtendSelectionSealsOpenCompositionGroup()
    {
        var state = EditorState.Blank();
        var path = new NodePath(0);
        var preedit = state.CreateTransaction();
        preedit.SetDelta(path, TextDelta.FromPlainText("n"));
        preedit.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 1)));
        preedit.HistoryKind = HistoryKind.Composition;
        Assert.True(state.Apply(preedit));
        Assert.True(state.History.IsGroupOpen);
        Assert.Equal(1, state.History.UndoCount);

        state.ExtendSelection(new DocumentPosition(path, 0));

        Assert.False(state.History.IsGroupOpen);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(DocumentSelection.Create(path, 0, 1), state.Selection);
        Assert.Equal(new DocumentPosition(path, 1), state.SelectionAnchor);

        var secondPreedit = state.CreateTransaction();
        secondPreedit.SetDelta(path, TextDelta.FromPlainText("ni"));
        secondPreedit.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 2)));
        secondPreedit.HistoryKind = HistoryKind.Composition;
        Assert.True(state.Apply(secondPreedit));

        Assert.Equal(2, state.History.UndoCount);
        Assert.True(state.History.IsGroupOpen);

        Assert.True(state.Undo());
        Assert.Equal("n", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(DocumentSelection.Create(path, 0, 1), state.Selection);
        Assert.Equal(new DocumentPosition(path, 1), state.SelectionAnchor);

        Assert.True(state.Undo());
        Assert.Equal("", state.Document.GetNode(path).Delta!.PlainText);
    }

    [Fact]
    public void CompositionMergesUntilFinishCompositionWhenCalledThroughEditorState()
    {
        var state = EditorState.Blank();
        var path = new NodePath(0);

        void ApplyComposition(string text, int caret)
        {
            var transaction = state.CreateTransaction();
            transaction.SetDelta(path, TextDelta.FromPlainText(text));
            transaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, caret)));
            transaction.HistoryKind = HistoryKind.Composition;
            Assert.True(state.Apply(transaction));
        }

        ApplyComposition("n", 1);
        ApplyComposition("ni", 2);
        ApplyComposition("nic", 3);

        Assert.Equal(1, state.History.UndoCount);
        Assert.True(state.History.IsGroupOpen);

        state.History.FinishComposition();
        Assert.False(state.History.IsGroupOpen);

        ApplyComposition("nica", 4);

        Assert.Equal(2, state.History.UndoCount);
        Assert.True(state.History.IsGroupOpen);

        Assert.True(state.Undo());
        Assert.Equal("nic", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 3)), state.Selection);
        Assert.True(state.Undo());
        Assert.Equal("", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 0)), state.Selection);

        Assert.True(state.Redo());
        Assert.Equal("nic", state.Document.GetNode(path).Delta!.PlainText);
        Assert.True(state.Redo());
        Assert.Equal("nica", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 4)), state.Selection);
    }

    [Fact]
    public void UndoRedoRestoreAnchorAndPendingMarksExactly()
    {
        var document = EditingTestHelpers.SingleParagraphDocument("Hello");
        var path = new NodePath(0);
        var state = new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, 3)));
        state.ExtendSelection(new DocumentPosition(path, 1));
        Assert.Equal(DocumentSelection.Create(path, 1, 3), state.Selection);
        Assert.Equal(new DocumentPosition(path, 3), state.SelectionAnchor);

        var marks = BoldMarks();
        var markTransaction = state.CreateTransaction();
        markTransaction.SetPendingMarks(marks);
        markTransaction.HistoryKind = HistoryKind.Typing;
        Assert.True(state.Apply(markTransaction));
        Assert.Equal(marks, state.PendingMarks);
        Assert.Equal(DocumentSelection.Create(path, 1, 3), state.Selection);
        Assert.Equal(new DocumentPosition(path, 3), state.SelectionAnchor);

        var stepDocument = state.Document;
        var structural = state.CreateTransaction();
        structural.SetDelta(path, TextDelta.FromPlainText("Hi"));
        structural.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 2)));
        structural.HistoryKind = HistoryKind.Structural;
        Assert.True(state.Apply(structural));
        state.SetComposition(new CompositionRange(path, 0, 1));
        Assert.Equal(2, state.History.UndoCount);

        Assert.True(state.Undo());

        Assert.Same(stepDocument, state.Document);
        Assert.Equal("Hello", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(DocumentSelection.Create(path, 1, 3), state.Selection);
        Assert.Equal(new DocumentPosition(path, 3), state.SelectionAnchor);
        Assert.Equal(marks, state.PendingMarks);
        Assert.Null(state.Composition);

        Assert.True(state.Undo());

        Assert.Same(document, state.Document);
        Assert.Equal(DocumentSelection.Create(path, 1, 3), state.Selection);
        Assert.Equal(new DocumentPosition(path, 3), state.SelectionAnchor);
        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.Null(state.Composition);

        Assert.True(state.Redo());
        Assert.Equal(marks, state.PendingMarks);
        Assert.Equal(DocumentSelection.Create(path, 1, 3), state.Selection);
        Assert.Equal(new DocumentPosition(path, 3), state.SelectionAnchor);

        Assert.True(state.Redo());
        Assert.Equal("Hi", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 2)), state.Selection);
        Assert.Equal(new DocumentPosition(path, 2), state.SelectionAnchor);
        Assert.Equal(Attributes.Empty, state.PendingMarks);
    }

    [Fact]
    public void NewEditAfterUndoClearsRedoThroughEditorState()
    {
        var state = EditorState.Blank();
        var path = new NodePath(0);
        Assert.True(state.Apply(EditingTestHelpers.TypingInsert(state, path, 0, "a")));
        Assert.True(state.Undo());
        Assert.True(state.CanRedo);

        var structural = state.CreateTransaction();
        structural.SetDelta(path, TextDelta.FromPlainText("b"));
        structural.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 1)));
        structural.HistoryKind = HistoryKind.Structural;
        Assert.True(state.Apply(structural));

        Assert.False(state.CanRedo);
        Assert.False(state.Redo());
        Assert.Equal("b", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal("", state.Document.GetNode(path).Delta!.PlainText);
        Assert.False(state.CanUndo);
    }

    [Fact]
    public void UndoAndRedoWithEmptyHistoryReturnFalseWithoutEvents()
    {
        var state = EditorState.Blank();
        var eventCount = 0;
        state.Changed += (_, _) => eventCount++;
        var document = state.Document;
        var selection = state.Selection;

        Assert.False(state.Undo());
        Assert.False(state.Redo());

        Assert.Equal(0, eventCount);
        Assert.Same(document, state.Document);
        Assert.Equal(selection, state.Selection);
        Assert.False(state.CanUndo);
        Assert.False(state.CanRedo);
    }

    [Fact]
    public void HistoryClearRemovesTransitionsButKeepsCurrentState()
    {
        var state = EditorState.Blank();
        var path = new NodePath(0);
        Assert.True(state.Apply(EditingTestHelpers.TypingInsert(state, path, 0, "a")));
        var document = state.Document;
        var selection = state.Selection;

        state.History.Clear();

        Assert.False(state.CanUndo);
        Assert.False(state.CanRedo);
        Assert.False(state.Undo());
        Assert.Same(document, state.Document);
        Assert.Equal(selection, state.Selection);

        var next = EditingTestHelpers.TypingInsert(state, path, 1, "b");
        Assert.True(state.Apply(next));

        Assert.Equal("ab", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal(1, state.History.UndoCount);
    }
}
