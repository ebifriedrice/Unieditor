using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class EditingEditorStateApplyTests
{
    private static Attributes BoldMarks()
    {
        return Attributes.From([new KeyValuePair<string, JsonNode?>(InlineKeys.Bold, true)]);
    }

    [Fact]
    public void CreateTransactionCapturesCurrentDocumentAndSelection()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var selection = DocumentSelection.Create(new NodePath(0), 1, 3);
        var state = new EditorState(document, selection);

        var transaction = state.CreateTransaction();

        Assert.Same(state.Document, transaction.Document);
        Assert.Equal(state.Selection, transaction.BeforeSelection);
        Assert.Null(transaction.AfterSelection);
        Assert.False(transaction.HasAfterSelection);
        Assert.Empty(transaction.Operations);
        Assert.Equal(HistoryKind.Structural, transaction.HistoryKind);
    }

    [Fact]
    public void ApplyNoOpReturnsFalseWithoutHistoryOrEvent()
    {
        var state = EditorState.Blank();
        var eventCount = 0;
        state.Changed += (_, _) => eventCount++;
        var document = state.Document;
        var selection = state.Selection;

        var emptyTransaction = state.CreateTransaction();
        Assert.False(state.Apply(emptyTransaction));

        Assert.Same(document, state.Document);
        Assert.Equal(selection, state.Selection);
        Assert.Equal(0, eventCount);
        Assert.Equal(0, state.History.UndoCount);

        var sameSelection = state.CreateTransaction();
        sameSelection.SetSelection(selection);
        Assert.False(state.Apply(sameSelection));

        Assert.Equal(0, eventCount);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal(selection, state.Selection);
    }

    [Fact]
    public void ApplyAdoptsWorkingDocumentSelectionAndPublishesFullEvent()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var path = new NodePath(0);
        var marks = BoldMarks();
        var state = new EditorState(document, DocumentSelection.Create(path, 0, 2));
        var markTransaction = state.CreateTransaction();
        markTransaction.HistoryKind = HistoryKind.Typing;
        markTransaction.SetPendingMarks(marks);
        Assert.True(state.Apply(markTransaction));
        var composition = new CompositionRange(path, 0, 1);
        state.SetComposition(composition);

        var oldDocument = state.Document;
        var oldSelection = state.Selection;
        var oldAnchor = state.SelectionAnchor;
        var oldPending = state.PendingMarks;
        var oldComposition = state.Composition;

        var transaction = state.CreateTransaction();
        transaction.SetDelta(path, TextDelta.FromPlainText("Hi"));
        transaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 2)));
        EditorStateChangedEventArgs? captured = null;
        var eventCount = 0;
        state.Changed += (_, args) =>
        {
            eventCount++;
            captured = args;
        };

        Assert.True(state.Apply(transaction));

        Assert.Equal(1, eventCount);
        Assert.NotNull(captured);
        Assert.Same(oldDocument, captured!.OldDocument);
        Assert.Same(transaction.Document, captured.NewDocument);
        Assert.Equal(oldSelection, captured.OldSelection);
        Assert.Equal(transaction.AfterSelection, captured.NewSelection);
        Assert.Equal(oldAnchor, captured.OldSelectionAnchor);
        Assert.Equal(new DocumentPosition(path, 2), captured.NewSelectionAnchor);
        Assert.Equal(oldPending, captured.OldPendingMarks);
        Assert.Equal(Attributes.Empty, captured.NewPendingMarks);
        Assert.Equal(oldComposition, captured.OldComposition);
        Assert.Null(captured.NewComposition);
        Assert.Same(transaction, captured.Transaction);
        Assert.True(captured.DocumentChanged);
        Assert.True(captured.SelectionChanged);
        Assert.Equal(EditorChangeSource.UserEdit, captured.Source);

        Assert.Same(transaction.Document, state.Document);
        Assert.Equal("Hi", state.Document.GetNode(path).Delta!.PlainText);
        Assert.Equal("Hello", document.GetNode(path).Delta!.PlainText);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 2)), state.Selection);
        Assert.Equal(new DocumentPosition(path, 2), state.SelectionAnchor);
        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.Null(state.Composition);
        Assert.Equal(2, state.History.UndoCount);
        Assert.False(state.History.IsGroupOpen);
    }

    [Fact]
    public void ApplyFailureLeavesOldStateUntouched()
    {
        var document = EditingTestHelpers.SingleParagraphDocument("Hello");
        var path = new NodePath(0);
        var selection = DocumentSelection.Collapsed(new DocumentPosition(path, 1));
        var state = new EditorState(document, selection);
        var composition = new CompositionRange(path, 1, 2);
        state.SetComposition(composition);
        var eventCount = 0;
        state.Changed += (_, _) => eventCount++;
        var oldDocument = state.Document;
        var oldSelection = state.Selection;
        var oldAnchor = state.SelectionAnchor;
        var oldPending = state.PendingMarks;
        var oldComposition = state.Composition;

        var invalidTransaction = state.CreateTransaction();
        Assert.Throws<ArgumentOutOfRangeException>(
            () => invalidTransaction.InsertChildren(NodePath.Root, 99, [EditingTestHelpers.Divider()]));
        Assert.Same(oldDocument, state.Document);
        Assert.Equal(oldSelection, state.Selection);
        Assert.Equal(0, eventCount);
        Assert.Equal(0, state.History.UndoCount);

        Assert.Throws<ArgumentNullException>(() => state.Apply(null!));
        Assert.Same(oldDocument, state.Document);
        Assert.Equal(oldSelection, state.Selection);
        Assert.Equal(oldComposition, state.Composition);
        Assert.Equal(oldPending, state.PendingMarks);
        Assert.Equal(oldAnchor, state.SelectionAnchor);
        Assert.Equal(0, eventCount);

        var failingTransaction = state.CreateTransaction();
        failingTransaction.SetDelta(path, TextDelta.FromPlainText("Changed"));
        failingTransaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 7)));
        failingTransaction.SetPendingMarks(BoldMarks());
        failingTransaction.HistoryKind = (HistoryKind)999;

        Assert.Throws<ArgumentOutOfRangeException>(() => state.Apply(failingTransaction));

        Assert.Same(oldDocument, state.Document);
        Assert.Equal(oldSelection, state.Selection);
        Assert.Equal(oldAnchor, state.SelectionAnchor);
        Assert.Equal(oldPending, state.PendingMarks);
        Assert.Equal(oldComposition, state.Composition);
        Assert.Equal(0, eventCount);
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void ApplyClampsSelectionAndAnchorWhenTextShrinks()
    {
        var document = EditingTestHelpers.SingleParagraphDocument("Hello");
        var path = new NodePath(0);
        var state = new EditorState(document, DocumentSelection.Create(path, 1, 5));
        var transaction = state.CreateTransaction();
        transaction.SetDelta(path, TextDelta.FromPlainText("He"));

        Assert.True(state.Apply(transaction));

        Assert.Equal(DocumentSelection.Create(path, 1, 2), state.Selection);
        Assert.Equal(new DocumentPosition(path, 1), state.SelectionAnchor);

        state.SetSelection(DocumentSelection.Create(path, 2, 4));
        var shrinkToEmpty = state.CreateTransaction();
        shrinkToEmpty.SetDelta(path, TextDelta.FromPlainText("H"));

        Assert.True(state.Apply(shrinkToEmpty));

        Assert.True(state.Selection!.IsCollapsed);
        Assert.Equal(new DocumentPosition(path, 1), state.Selection.Start);
        Assert.Equal(new DocumentPosition(path, 1), state.SelectionAnchor);
    }

    [Fact]
    public void ApplyClampsCrossBlockSelectionAfterFirstBlockShrinks()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var state = new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 3),
                new DocumentPosition(new NodePath(1), 5)));
        var transaction = state.CreateTransaction();
        transaction.SetDelta(new NodePath(0), TextDelta.FromPlainText("Hi"));

        Assert.True(state.Apply(transaction));

        Assert.Equal(
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 2),
                new DocumentPosition(new NodePath(1), 5)),
            state.Selection);
        Assert.Equal(new DocumentPosition(new NodePath(0), 2), state.SelectionAnchor);
    }

    [Fact]
    public void ApplyFallsBackSelectionWhenSelectedBlockDisappears()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var selected = DocumentSelection.Create(new NodePath(1), 1, 3);
        var state = new EditorState(document, selected);
        var transaction = state.CreateTransaction();
        transaction.RemoveChildren(NodePath.Root, 1, 1);

        Assert.True(state.Apply(transaction));

        Assert.NotNull(state.Selection);
        Assert.True(state.Selection!.IsCollapsed);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), state.Selection.Start);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), state.SelectionAnchor);

        var single = EditingTestHelpers.SingleParagraphDocument("Hello");
        var singleState = new EditorState(single, DocumentSelection.Create(new NodePath(0), 0, 2));
        var removeAll = singleState.CreateTransaction();
        removeAll.RemoveChildren(NodePath.Root, 0, 1);

        Assert.True(singleState.Apply(removeAll));

        Assert.Null(singleState.Selection);
        Assert.Null(singleState.SelectionAnchor);
    }

    [Fact]
    public void ApplyPreservesNonStartAnchorWhenSelectionSurvivesUnchanged()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var state = new EditorState(document, DocumentSelection.Create(new NodePath(0), 3, 5));
        state.ExtendSelection(new DocumentPosition(new NodePath(0), 1));
        Assert.Equal(new DocumentPosition(new NodePath(0), 1), state.Selection!.Start);
        Assert.Equal(new DocumentPosition(new NodePath(0), 3), state.Selection.End);
        Assert.Equal(new DocumentPosition(new NodePath(0), 3), state.SelectionAnchor);

        var transaction = state.CreateTransaction();
        transaction.UpdateNode(
            new NodePath(1),
            node => node.WithAttributes(node.Attributes.Set("custom", true)));

        Assert.True(state.Apply(transaction));

        Assert.Equal(DocumentSelection.Create(new NodePath(0), 1, 3), state.Selection);
        Assert.Equal(new DocumentPosition(new NodePath(0), 3), state.SelectionAnchor);
    }

    [Fact]
    public void ApplySelectionOverrideNormalizesClampsAndSupportsClearing()
    {
        var document = EditingTestHelpers.SingleParagraphDocument("Hello");
        var path = new NodePath(0);
        var state = new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, 0)));
        var transaction = state.CreateTransaction();
        transaction.SetSelection(DocumentSelection.Create(path, 99, 2));

        Assert.True(state.Apply(transaction));

        Assert.Equal(DocumentSelection.Create(path, 2, 5), state.Selection);
        Assert.Equal(new DocumentPosition(path, 2), state.SelectionAnchor);

        var clear = state.CreateTransaction();
        clear.SetSelection(null);

        Assert.True(state.Apply(clear));

        Assert.Null(state.Selection);
        Assert.Null(state.SelectionAnchor);
    }

    [Fact]
    public void ApplyClearsCompositionOnNonCompositionEditAndKeepsItOnComposition()
    {
        var document = EditingTestHelpers.SingleParagraphDocument("Hello");
        var path = new NodePath(0);
        var state = new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, 0)));
        var composition = new CompositionRange(path, 1, 2);
        state.SetComposition(composition);

        EditorStateChangedEventArgs? captured = null;
        state.Changed += (_, args) => captured = args;

        var typing = state.CreateTransaction();
        typing.SetDelta(path, TextDelta.FromPlainText("Hello!"));
        typing.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 6)));
        typing.HistoryKind = HistoryKind.Typing;

        Assert.True(state.Apply(typing));

        Assert.Null(state.Composition);
        Assert.NotNull(captured);
        Assert.Equal(composition, captured!.OldComposition);
        Assert.Null(captured.NewComposition);

        var compositionTwo = new CompositionRange(path, 3, 2);
        state.SetComposition(compositionTwo);
        var preedit = state.CreateTransaction();
        preedit.SetDelta(path, TextDelta.FromPlainText("Hello!!"));
        preedit.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 7)));
        preedit.HistoryKind = HistoryKind.Composition;

        Assert.True(state.Apply(preedit));

        Assert.Equal(compositionTwo, state.Composition);

        var shrink = state.CreateTransaction();
        shrink.SetDelta(path, TextDelta.FromPlainText("Hi"));
        shrink.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 2)));
        shrink.HistoryKind = HistoryKind.Composition;

        Assert.True(state.Apply(shrink));

        Assert.Equal(new CompositionRange(path, 2, 0), state.Composition);

        var noOpComposition = state.CreateTransaction();
        state.SetComposition(new CompositionRange(path, 1, 1));
        Assert.False(state.Apply(noOpComposition));
        Assert.Equal(new CompositionRange(path, 1, 1), state.Composition);
    }
}
