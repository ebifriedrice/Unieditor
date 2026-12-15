using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class EditingEditorStateCompositionTests
{
    [Fact]
    public void SetCompositionUpdatesStateRaisesChangeWithoutHistory()
    {
        var document = EditingTestHelpers.SingleParagraphDocument("Hello");
        var path = new NodePath(0);
        var state = new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, 0)));
        var composition = new CompositionRange(path, 1, 2);
        EditorStateChangedEventArgs? captured = null;
        var eventCount = 0;
        state.Changed += (_, args) =>
        {
            eventCount++;
            captured = args;
        };

        state.SetComposition(composition);

        Assert.Equal(composition, state.Composition);
        Assert.Equal(0, state.History.UndoCount);
        Assert.False(state.CanUndo);
        Assert.Same(document, state.Document);
        Assert.Equal(1, eventCount);
        Assert.NotNull(captured);
        Assert.False(captured!.DocumentChanged);
        Assert.True(captured.SelectionChanged);
        Assert.Null(captured.OldComposition);
        Assert.Equal(composition, captured.NewComposition);
        Assert.Null(captured.Transaction);
        Assert.Equal(EditorChangeSource.Programmatic, captured.Source);

        state.SetComposition(null);

        Assert.Null(state.Composition);
        Assert.Equal(2, eventCount);
        Assert.NotNull(captured);
        Assert.Equal(composition, captured!.OldComposition);
        Assert.Null(captured.NewComposition);
        Assert.True(captured.SelectionChanged);
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void SetCompositionClampsRangesAndRejectsNonTextPaths()
    {
        var document = new Document(
            new Node(
                BlockTypes.Page,
                children:
                [
                    EditingTestHelpers.Paragraph("Hello"),
                    EditingTestHelpers.Divider(),
                ]));
        var path = new NodePath(0);
        var state = new EditorState(document);

        state.SetComposition(new CompositionRange(path, 3, 10));
        Assert.Equal(new CompositionRange(path, 3, 2), state.Composition);

        state.SetComposition(new CompositionRange(path, 10, 2));
        Assert.Equal(new CompositionRange(path, 5, 0), state.Composition);

        state.SetComposition(new CompositionRange(path, 4, 0));
        Assert.Equal(new CompositionRange(path, 4, 0), state.Composition);

        state.SetComposition(new CompositionRange(new NodePath(1), 0, 1));
        Assert.Null(state.Composition);

        state.SetComposition(new CompositionRange(NodePath.Root, 0, 1));
        Assert.Null(state.Composition);

        state.SetComposition(new CompositionRange(new NodePath(9), 0, 1));
        Assert.Null(state.Composition);

        state.SetComposition(new CompositionRange(path, -2, 99));
        Assert.Equal(new CompositionRange(path, 0, 5), state.Composition);

        state.SetComposition(new CompositionRange(path, 2, -5));
        Assert.Equal(new CompositionRange(path, 2, 0), state.Composition);
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void SetCompositionDoesNotSealTypingGroupOrRecordHistory()
    {
        var state = EditorState.Blank();
        Assert.True(state.Apply(EditingTestHelpers.TypingInsert(state, new NodePath(0), 0, "a")));
        Assert.Equal(1, state.History.UndoCount);
        Assert.True(state.History.IsGroupOpen);

        state.SetComposition(new CompositionRange(new NodePath(0), 0, 1));

        Assert.Equal(1, state.History.UndoCount);
        Assert.True(state.History.IsGroupOpen);

        Assert.True(state.Apply(EditingTestHelpers.TypingInsert(state, new NodePath(0), 1, "b")));

        Assert.Equal(1, state.History.UndoCount);
        Assert.True(state.History.IsGroupOpen);
        Assert.Equal("ab", state.Document.GetNode(new NodePath(0)).Delta!.PlainText);
    }

    [Fact]
    public void ManualSelectionOperationsClearComposition()
    {
        var document = EditingTestHelpers.SingleParagraphDocument("Hello");
        var path = new NodePath(0);
        var state = new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, 0)));
        var composition = new CompositionRange(path, 1, 2);

        state.SetComposition(composition);
        state.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 2)));
        Assert.Null(state.Composition);

        state.SetComposition(composition);
        state.SetCaret(new DocumentPosition(path, 3));
        Assert.Null(state.Composition);

        state.SetComposition(composition);
        state.ExtendSelection(new DocumentPosition(path, 4));
        Assert.Null(state.Composition);

        state.SetComposition(composition);
        state.SelectAll();
        Assert.Null(state.Composition);

        state.SetComposition(composition);
        state.SetSelection(null);
        Assert.Null(state.Composition);
    }

    [Fact]
    public void UndoAndRedoClearCompositionState()
    {
        var path = new NodePath(0);
        var state = EditorState.Blank();
        Assert.True(state.Apply(EditingTestHelpers.TypingInsert(state, path, 0, "a")));
        var composition = new CompositionRange(path, 0, 1);
        state.SetComposition(composition);
        EditorStateChangedEventArgs? captured = null;
        state.Changed += (_, args) => captured = args;

        Assert.True(state.Undo());

        Assert.Null(state.Composition);
        Assert.Equal("", state.Document.GetNode(path).Delta!.PlainText);
        Assert.NotNull(captured);
        Assert.Equal(composition, captured!.OldComposition);
        Assert.Null(captured.NewComposition);
        Assert.Equal(EditorChangeSource.Undo, captured.Source);
        Assert.True(captured.DocumentChanged);
        Assert.True(captured.SelectionChanged);

        var emptyComposition = new CompositionRange(path, 0, 0);
        state.SetComposition(emptyComposition);
        captured = null;

        Assert.True(state.Redo());

        Assert.Null(state.Composition);
        Assert.Equal("a", state.Document.GetNode(path).Delta!.PlainText);
        Assert.NotNull(captured);
        Assert.Equal(emptyComposition, captured!.OldComposition);
        Assert.Null(captured.NewComposition);
        Assert.Equal(EditorChangeSource.Redo, captured.Source);
    }
}
