using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class EditingEditorStatePendingMarksTests
{
    private static Attributes BoldMarks()
    {
        return Attributes.From([new KeyValuePair<string, JsonNode?>(InlineKeys.Bold, true)]);
    }

    private static Attributes MarksWithSuppression()
    {
        return Attributes.From(
            [
                new KeyValuePair<string, JsonNode?>(InlineKeys.Bold, true),
                new KeyValuePair<string, JsonNode?>(InlineKeys.Italic, null),
            ],
            includeNulls: true);
    }

    [Fact]
    public void PendingMarksDefaultToEmptyAndExplicitTransactionValueWins()
    {
        var state = EditorState.Blank();
        Assert.True(state.PendingMarks.IsEmpty);
        Assert.Equal(Attributes.Empty, state.PendingMarks);
        var marks = BoldMarks();
        var transaction = state.CreateTransaction();
        transaction.SetPendingMarks(marks);
        EditorStateChangedEventArgs? captured = null;
        state.Changed += (_, args) => captured = args;

        Assert.True(state.Apply(transaction));

        Assert.Equal(marks, state.PendingMarks);
        Assert.NotNull(captured);
        Assert.Equal(Attributes.Empty, captured!.OldPendingMarks);
        Assert.Equal(marks, captured.NewPendingMarks);
        Assert.False(captured.DocumentChanged);
        Assert.True(captured.SelectionChanged);
        Assert.Equal(EditorChangeSource.UserEdit, captured.Source);
        Assert.Same(transaction, captured.Transaction);

        var clear = state.CreateTransaction();
        clear.HistoryKind = HistoryKind.Typing;
        clear.SetPendingMarks(Attributes.Empty);

        Assert.True(state.Apply(clear));

        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.Equal(Attributes.Empty, captured.NewPendingMarks);
    }

    [Fact]
    public void PendingMarksPreserveSuppressionEntriesUntilCleared()
    {
        var state = EditorState.Blank();
        var marks = MarksWithSuppression();
        var transaction = state.CreateTransaction();
        transaction.SetPendingMarks(marks);
        Assert.True(state.Apply(transaction));

        Assert.True(state.PendingMarks.ContainsKey(InlineKeys.Italic));
        Assert.Null(state.PendingMarks.Get(InlineKeys.Italic));
        Assert.True(state.PendingMarks.GetBool(InlineKeys.Bold));
        Assert.Equal(marks, state.PendingMarks);

        var typing = EditingTestHelpers.TypingInsert(state, new NodePath(0), 0, "a");
        Assert.True(state.Apply(typing));

        Assert.True(state.PendingMarks.ContainsKey(InlineKeys.Italic));
        Assert.Null(state.PendingMarks.Get(InlineKeys.Italic));
        Assert.Equal(marks, state.PendingMarks);

        var structural = state.CreateTransaction();
        structural.SetDelta(new NodePath(0), TextDelta.FromPlainText("ab"));
        Assert.True(state.Apply(structural));

        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.False(state.PendingMarks.ContainsKey(InlineKeys.Italic));
    }

    [Fact]
    public void PendingMarksPersistAcrossTypingInSameBlock()
    {
        var marks = BoldMarks();
        var state = EditorState.Blank();
        var markTransaction = state.CreateTransaction();
        markTransaction.HistoryKind = HistoryKind.Typing;
        markTransaction.SetPendingMarks(marks);
        Assert.True(state.Apply(markTransaction));
        Assert.Equal(marks, state.PendingMarks);

        Assert.True(state.Apply(EditingTestHelpers.TypingInsert(state, new NodePath(0), 0, "a")));
        Assert.Equal(marks, state.PendingMarks);
        Assert.Equal("a", state.Document.GetNode(new NodePath(0)).Delta!.PlainText);

        Assert.True(state.Apply(EditingTestHelpers.TypingInsert(state, new NodePath(0), 1, "b")));
        Assert.Equal(marks, state.PendingMarks);
        Assert.Equal("ab", state.Document.GetNode(new NodePath(0)).Delta!.PlainText);
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void PendingMarksClearWhenTypingMovesToAnotherBlock()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var pathZero = new NodePath(0);
        var pathOne = new NodePath(1);
        var state = new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(pathZero, 1)));
        var marks = BoldMarks();
        var markTransaction = state.CreateTransaction();
        markTransaction.HistoryKind = HistoryKind.Typing;
        markTransaction.SetPendingMarks(marks);
        Assert.True(state.Apply(markTransaction));
        Assert.Equal(marks, state.PendingMarks);

        var transaction = state.CreateTransaction();
        transaction.SetDelta(pathOne, TextDelta.FromPlainText("World!"));
        transaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(pathOne, 6)));
        transaction.HistoryKind = HistoryKind.Typing;
        EditorStateChangedEventArgs? captured = null;
        state.Changed += (_, args) => captured = args;

        Assert.True(state.Apply(transaction));

        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(pathOne, 6)), state.Selection);
        Assert.NotNull(captured);
        Assert.Equal(marks, captured!.OldPendingMarks);
        Assert.Equal(Attributes.Empty, captured.NewPendingMarks);
        Assert.True(captured.DocumentChanged);
        Assert.True(captured.SelectionChanged);
    }

    [Fact]
    public void PendingMarksClearWhenTypingCreatesOrStartsFromRangeSelection()
    {
        var document = EditingTestHelpers.SingleParagraphDocument("Hello");
        var path = new NodePath(0);
        var marks = BoldMarks();
        var state = new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, 0)));
        var markTransaction = state.CreateTransaction();
        markTransaction.HistoryKind = HistoryKind.Typing;
        markTransaction.SetPendingMarks(marks);
        Assert.True(state.Apply(markTransaction));

        var toRange = state.CreateTransaction();
        toRange.HistoryKind = HistoryKind.Typing;
        toRange.SetSelection(DocumentSelection.Create(path, 0, 2));

        Assert.True(state.Apply(toRange));
        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.Equal(DocumentSelection.Create(path, 0, 2), state.Selection);

        var rangedState = new EditorState(document, DocumentSelection.Create(path, 0, 3));
        var rangedMarks = rangedState.CreateTransaction();
        rangedMarks.SetPendingMarks(marks);
        Assert.True(rangedState.Apply(rangedMarks));
        Assert.Equal(marks, rangedState.PendingMarks);

        var rangedTyping = rangedState.CreateTransaction();
        rangedTyping.SetDelta(path, TextDelta.FromPlainText("Hello!"));
        rangedTyping.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 4)));
        rangedTyping.HistoryKind = HistoryKind.Typing;

        Assert.True(rangedState.Apply(rangedTyping));
        Assert.Equal(Attributes.Empty, rangedState.PendingMarks);
    }

    [Fact]
    public void PendingMarksClearOnStructuralAndNoneTransactions()
    {
        var path = new NodePath(0);
        var marks = BoldMarks();
        var state = EditorState.Blank();
        var markTransaction = state.CreateTransaction();
        markTransaction.HistoryKind = HistoryKind.Typing;
        markTransaction.SetPendingMarks(marks);
        Assert.True(state.Apply(markTransaction));

        var structural = state.CreateTransaction();
        structural.SetDelta(path, TextDelta.FromPlainText("x"));
        structural.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 1)));
        structural.HistoryKind = HistoryKind.Structural;
        EditorStateChangedEventArgs? captured = null;
        state.Changed += (_, args) => captured = args;

        Assert.True(state.Apply(structural));

        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.NotNull(captured);
        Assert.Equal(marks, captured!.OldPendingMarks);
        Assert.Equal(Attributes.Empty, captured.NewPendingMarks);

        var remark = state.CreateTransaction();
        remark.HistoryKind = HistoryKind.Typing;
        remark.SetPendingMarks(marks);
        Assert.True(state.Apply(remark));
        Assert.Equal(marks, state.PendingMarks);
        var undoCount = state.History.UndoCount;

        var noneTransaction = state.CreateTransaction();
        noneTransaction.HistoryKind = HistoryKind.None;
        noneTransaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 0)));

        Assert.True(state.Apply(noneTransaction));

        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 0)), state.Selection);
        Assert.Equal(undoCount, state.History.UndoCount);
    }

    [Fact]
    public void PendingMarksPersistAcrossCompositionInSameBlockAndClearAcrossBlocks()
    {
        var marks = BoldMarks();
        var state = EditorState.Blank();
        var markTransaction = state.CreateTransaction();
        markTransaction.HistoryKind = HistoryKind.Typing;
        markTransaction.SetPendingMarks(marks);
        Assert.True(state.Apply(markTransaction));
        var path = new NodePath(0);

        var firstPreedit = state.CreateTransaction();
        firstPreedit.SetDelta(path, TextDelta.FromPlainText("n"));
        firstPreedit.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 1)));
        firstPreedit.HistoryKind = HistoryKind.Composition;
        Assert.True(state.Apply(firstPreedit));
        Assert.Equal(marks, state.PendingMarks);

        var secondPreedit = state.CreateTransaction();
        secondPreedit.SetDelta(path, TextDelta.FromPlainText("ni"));
        secondPreedit.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 2)));
        secondPreedit.HistoryKind = HistoryKind.Composition;
        Assert.True(state.Apply(secondPreedit));
        Assert.Equal(marks, state.PendingMarks);
        Assert.Equal(2, state.History.UndoCount);

        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var twoBlockState = new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)));
        var twoBlockMarks = twoBlockState.CreateTransaction();
        twoBlockMarks.HistoryKind = HistoryKind.Typing;
        twoBlockMarks.SetPendingMarks(marks);
        Assert.True(twoBlockState.Apply(twoBlockMarks));

        var otherBlockPreedit = twoBlockState.CreateTransaction();
        otherBlockPreedit.SetDelta(new NodePath(1), TextDelta.FromPlainText("World!"));
        otherBlockPreedit.SetSelection(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 6)));
        otherBlockPreedit.HistoryKind = HistoryKind.Composition;

        Assert.True(twoBlockState.Apply(otherBlockPreedit));
        Assert.Equal(Attributes.Empty, twoBlockState.PendingMarks);
    }

    [Fact]
    public void PendingMarksOnlyChangeIsUndoable()
    {
        var state = EditorState.Blank();
        var marks = BoldMarks();
        var transaction = state.CreateTransaction();
        transaction.SetPendingMarks(marks);
        EditorStateChangedEventArgs? captured = null;
        state.Changed += (_, args) => captured = args;

        Assert.True(state.Apply(transaction));
        Assert.Equal(marks, state.PendingMarks);
        Assert.Equal(1, state.History.UndoCount);

        captured = null;
        Assert.True(state.Undo());

        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.NotNull(captured);
        Assert.Equal(marks, captured!.OldPendingMarks);
        Assert.Equal(Attributes.Empty, captured.NewPendingMarks);
        Assert.False(captured.DocumentChanged);
        Assert.True(captured.SelectionChanged);
        Assert.Equal(EditorChangeSource.Undo, captured.Source);

        captured = null;
        Assert.True(state.Redo());

        Assert.Equal(marks, state.PendingMarks);
        Assert.NotNull(captured);
        Assert.Equal(marks, captured!.NewPendingMarks);
        Assert.Equal(EditorChangeSource.Redo, captured.Source);
    }
}
