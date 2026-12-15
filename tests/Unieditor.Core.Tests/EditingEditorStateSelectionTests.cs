using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class EditingEditorStateSelectionTests
{
    private static Attributes BoldMarks()
    {
        return Attributes.From([new KeyValuePair<string, JsonNode?>(InlineKeys.Bold, true)]);
    }

    [Fact]
    public void ConstructorRequiresDocumentAndClampsInitialSelection()
    {
        Assert.Throws<ArgumentNullException>(() => new EditorState(null!));

        var document = EditingTestHelpers.SingleParagraphDocument("Hello");
        var path = new NodePath(0);
        var state = new EditorState(document, DocumentSelection.Create(path, 10, 2));

        Assert.Same(document, state.Document);
        Assert.NotNull(state.Selection);
        Assert.Equal(new NodePath(0), state.Selection!.Start.Path);
        Assert.Equal(2, state.Selection.Start.Offset);
        Assert.Equal(5, state.Selection.End.Offset);
        Assert.Equal(new DocumentPosition(path, 2), state.SelectionAnchor);
        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.Null(state.Composition);
        Assert.False(state.CanUndo);
        Assert.False(state.CanRedo);
        Assert.NotNull(state.History);

        var unselected = new EditorState(document);
        Assert.Null(unselected.Selection);
        Assert.Null(unselected.SelectionAnchor);
    }

    [Fact]
    public void InvalidInitialSelectionFallsBackToFirstTextOrNull()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var invalid = new EditorState(document, DocumentSelection.Create(new NodePath(9), 0, 2));

        Assert.NotNull(invalid.Selection);
        Assert.True(invalid.Selection!.IsCollapsed);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), invalid.Selection.Start);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), invalid.SelectionAnchor);

        var blankPage = new EditorState(
            EditingTestHelpers.BlankPage(),
            DocumentSelection.Create(new NodePath(0), 0, 2));

        Assert.Null(blankPage.Selection);
        Assert.Null(blankPage.SelectionAnchor);
    }

    [Fact]
    public void BlankPlacesCaretAtFirstTextBlockWhenPresent()
    {
        var state = EditorState.Blank();

        Assert.Equal(BlockTypes.Page, state.Document.Root.Type);
        Assert.Single(state.Document.Root.Children);
        Assert.NotNull(state.Selection);
        Assert.True(state.Selection!.IsCollapsed);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), state.Selection.Start);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), state.SelectionAnchor);
        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.Null(state.Composition);
        Assert.False(state.CanUndo);
        Assert.False(state.CanRedo);

        var empty = EditorState.Blank(withInitialText: false);

        Assert.Empty(empty.Document.Root.Children);
        Assert.Null(empty.Selection);
        Assert.Null(empty.SelectionAnchor);
    }

    [Fact]
    public void TextHelpersFindTextBlocksAndClampPositions()
    {
        var document = new Document(
            new Node(
                BlockTypes.Page,
                children:
                [
                    new Node(
                        BlockTypes.BulletedList,
                        children: [EditingTestHelpers.Paragraph("A")]),
                    EditingTestHelpers.Divider(),
                    EditingTestHelpers.Paragraph("Hello"),
                ]));
        var state = new EditorState(document);

        Assert.True(state.TryGetNodeTextLength(new NodePath(0, 0), out var nestedLength));
        Assert.Equal(1, nestedLength);
        Assert.True(state.TryGetNodeTextLength(new NodePath(2), out var paragraphLength));
        Assert.Equal(5, paragraphLength);
        Assert.False(state.TryGetNodeTextLength(new NodePath(0), out _));
        Assert.False(state.TryGetNodeTextLength(new NodePath(1), out _));
        Assert.False(state.TryGetNodeTextLength(NodePath.Root, out _));
        Assert.False(state.TryGetNodeTextLength(new NodePath(9), out _));

        Assert.Equal(new DocumentPosition(new NodePath(0, 0), 0), state.FirstTextPosition());
        Assert.Equal(new DocumentPosition(new NodePath(2), 5), state.LastTextPosition());

        Assert.Equal(
            new DocumentPosition(new NodePath(2), 5),
            state.ClampPosition(new DocumentPosition(new NodePath(2), 50)));
        Assert.Equal(
            new DocumentPosition(new NodePath(2), 2),
            state.ClampPosition(new DocumentPosition(new NodePath(2), 2)));
        Assert.Equal(
            new DocumentPosition(new NodePath(0, 0), 0),
            state.ClampPosition(new DocumentPosition(new NodePath(0), 3)));
        Assert.Equal(
            new DocumentPosition(new NodePath(0, 0), 0),
            state.ClampPosition(new DocumentPosition(new NodePath(9), 3)));

        var crossBlock = state.ClampSelection(
            new DocumentSelection(
                new DocumentPosition(new NodePath(0, 0), 0),
                new DocumentPosition(new NodePath(2), 99)));
        Assert.NotNull(crossBlock);
        Assert.Equal(new DocumentPosition(new NodePath(0, 0), 0), crossBlock!.Start);
        Assert.Equal(new DocumentPosition(new NodePath(2), 5), crossBlock.End);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0), 0)),
            state.ClampSelection(DocumentSelection.Create(new NodePath(9), 0, 2)));
        Assert.Null(state.ClampSelection(null));
    }

    [Fact]
    public void TextHelpersHandleDocumentsWithoutTextBlocks()
    {
        var state = new EditorState(EditingTestHelpers.BlankPage());

        Assert.False(state.TryGetNodeTextLength(new NodePath(0), out _));
        Assert.Null(state.FirstTextPosition());
        Assert.Null(state.LastTextPosition());
        Assert.Null(state.ClampSelection(DocumentSelection.Create(new NodePath(0), 0, 2)));
        Assert.Throws<InvalidOperationException>(
            () => state.ClampPosition(new DocumentPosition(new NodePath(0), 0)));
    }

    [Fact]
    public void SelectionOperationsOnDocumentWithoutTextClearSelection()
    {
        var state = new EditorState(EditingTestHelpers.BlankPage());
        var eventCount = 0;
        state.Changed += (_, _) => eventCount++;

        state.SetCaret(new DocumentPosition(new NodePath(0), 0));

        Assert.Null(state.Selection);
        Assert.Null(state.SelectionAnchor);
        Assert.Equal(1, eventCount);

        state.ExtendSelection(new DocumentPosition(new NodePath(0), 2));

        Assert.Null(state.Selection);
        Assert.Null(state.SelectionAnchor);
        Assert.Equal(2, eventCount);
    }

    [Fact]
    public void SetSelectionClampsClearsMarksAndCompositionSealsGroupAndRaisesChanged()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var path = new NodePath(0);
        var state = new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, 0)));
        var marks = BoldMarks();

        var pendingTransaction = state.CreateTransaction();
        pendingTransaction.HistoryKind = HistoryKind.Typing;
        pendingTransaction.SetPendingMarks(marks);
        Assert.True(state.Apply(pendingTransaction));
        Assert.Equal(marks, state.PendingMarks);
        Assert.True(state.History.IsGroupOpen);
        Assert.Equal(1, state.History.UndoCount);

        var composition = new CompositionRange(path, 0, 2);
        state.SetComposition(composition);
        Assert.Equal(composition, state.Composition);

        EditorStateChangedEventArgs? captured = null;
        var eventCount = 0;
        state.Changed += (_, args) =>
        {
            eventCount++;
            captured = args;
        };

        state.SetSelection(DocumentSelection.Create(path, 5, 1));

        Assert.Equal(1, eventCount);
        Assert.NotNull(captured);
        Assert.False(captured!.DocumentChanged);
        Assert.True(captured.SelectionChanged);
        Assert.Same(document, captured.OldDocument);
        Assert.Same(document, captured.NewDocument);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 0)), captured.OldSelection);
        Assert.Equal(DocumentSelection.Create(path, 1, 5), captured.NewSelection);
        Assert.Equal(new DocumentPosition(path, 0), captured.OldSelectionAnchor);
        Assert.Equal(new DocumentPosition(path, 1), captured.NewSelectionAnchor);
        Assert.Equal(marks, captured.OldPendingMarks);
        Assert.Equal(Attributes.Empty, captured.NewPendingMarks);
        Assert.Equal(composition, captured.OldComposition);
        Assert.Null(captured.NewComposition);
        Assert.Null(captured.Transaction);
        Assert.Equal(EditorChangeSource.Programmatic, captured.Source);

        Assert.Equal(DocumentSelection.Create(path, 1, 5), state.Selection);
        Assert.Equal(new DocumentPosition(path, 1), state.SelectionAnchor);
        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.Null(state.Composition);
        Assert.False(state.History.IsGroupOpen);

        var typingTransaction = EditingTestHelpers.TypingInsert(state, new NodePath(1), 0, "!");
        Assert.True(state.Apply(typingTransaction));
        Assert.Equal(2, state.History.UndoCount);

        state.SetSelection(DocumentSelection.Create(path, 0, 999));

        Assert.Equal(DocumentSelection.Create(path, 0, 5), state.Selection);
        Assert.Equal(new DocumentPosition(path, 0), state.SelectionAnchor);

        state.SetSelection(null);

        Assert.Null(state.Selection);
        Assert.Null(state.SelectionAnchor);
        Assert.Empty(state.History.RedoEntries);
    }

    [Fact]
    public void SetCaretClampsPositionAndClearsTransientState()
    {
        var document = EditingTestHelpers.SingleParagraphDocument("Hello");
        var path = new NodePath(0);
        var state = new EditorState(document, DocumentSelection.Create(path, 1, 3));
        var pending = state.CreateTransaction();
        pending.SetPendingMarks(BoldMarks());
        Assert.True(state.Apply(pending));
        Assert.NotEmpty(state.PendingMarks);
        state.SetComposition(new CompositionRange(path, 1, 2));

        EditorStateChangedEventArgs? captured = null;
        state.Changed += (_, args) => captured = args;

        state.SetCaret(new DocumentPosition(path, 99));

        Assert.NotNull(state.Selection);
        Assert.True(state.Selection!.IsCollapsed);
        Assert.Equal(new DocumentPosition(path, 5), state.Selection.Start);
        Assert.Equal(new DocumentPosition(path, 5), state.SelectionAnchor);
        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.Null(state.Composition);
        Assert.NotNull(captured);
        Assert.False(captured!.DocumentChanged);
        Assert.True(captured.SelectionChanged);
        Assert.Equal(EditorChangeSource.Programmatic, captured.Source);

        state.SetCaret(new DocumentPosition(new NodePath(9), 0));

        Assert.Equal(new DocumentPosition(path, 0), state.Selection!.Start);
        Assert.Equal(new DocumentPosition(path, 0), state.SelectionAnchor);
    }

    [Fact]
    public void ExtendSelectionUsesAnchorNormalizesAndCollapsesAtAnchor()
    {
        var document = EditingTestHelpers.SingleParagraphDocument("HelloWorld");
        var path = new NodePath(0);
        var state = new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, 2)));
        EditorStateChangedEventArgs? captured = null;
        state.Changed += (_, args) => captured = args;

        state.ExtendSelection(new DocumentPosition(path, 5));

        Assert.Equal(DocumentSelection.Create(path, 2, 5), state.Selection);
        Assert.Equal(new DocumentPosition(path, 2), state.SelectionAnchor);
        Assert.NotNull(captured);
        Assert.False(captured!.DocumentChanged);
        Assert.True(captured.SelectionChanged);
        Assert.Null(captured.Transaction);
        Assert.Equal(EditorChangeSource.Programmatic, captured.Source);

        state.ExtendSelection(new DocumentPosition(path, 0));

        Assert.Equal(DocumentSelection.Create(path, 0, 2), state.Selection);
        Assert.Equal(new DocumentPosition(path, 2), state.SelectionAnchor);

        state.ExtendSelection(new DocumentPosition(path, 2));

        Assert.True(state.Selection!.IsCollapsed);
        Assert.Equal(new DocumentPosition(path, 2), state.Selection.Start);
        Assert.Equal(new DocumentPosition(path, 2), state.SelectionAnchor);

        state.SetCaret(new DocumentPosition(path, 3));
        state.ExtendSelection(new DocumentPosition(path, 1));

        Assert.Equal(DocumentSelection.Create(path, 1, 3), state.Selection);
        Assert.Equal(new DocumentPosition(path, 3), state.SelectionAnchor);

        state.ExtendSelection(new DocumentPosition(path, 4));

        Assert.Equal(DocumentSelection.Create(path, 3, 4), state.Selection);
        Assert.Equal(new DocumentPosition(path, 3), state.SelectionAnchor);
    }

    [Fact]
    public void ExtendSelectionWithoutSelectionAnchorsAtFocus()
    {
        var document = EditingTestHelpers.SingleParagraphDocument("Hello");
        var path = new NodePath(0);
        var state = new EditorState(document);

        state.ExtendSelection(new DocumentPosition(path, 4));

        Assert.NotNull(state.Selection);
        Assert.True(state.Selection!.IsCollapsed);
        Assert.Equal(new DocumentPosition(path, 4), state.Selection.Start);
        Assert.Equal(new DocumentPosition(path, 4), state.SelectionAnchor);
    }

    [Fact]
    public void ExtendSelectionClampsClearsStateAndSealsOpenGroup()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var state = new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)));
        var marks = BoldMarks();
        var typingTransaction = state.CreateTransaction();
        typingTransaction.HistoryKind = HistoryKind.Typing;
        typingTransaction.SetPendingMarks(marks);
        Assert.True(state.Apply(typingTransaction));
        Assert.True(state.History.IsGroupOpen);
        state.SetComposition(new CompositionRange(new NodePath(0), 0, 1));

        state.ExtendSelection(new DocumentPosition(new NodePath(9), 5));

        Assert.NotNull(state.Selection);
        Assert.True(state.Selection!.IsCollapsed);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), state.Selection.Start);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), state.SelectionAnchor);
        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.Null(state.Composition);
        Assert.False(state.History.IsGroupOpen);
        Assert.Same(document, state.Document);
    }

    [Fact]
    public void SelectAllSpansFirstToLastTextBlock()
    {
        var document = new Document(
            new Node(
                BlockTypes.Page,
                children:
                [
                    new Node(
                        BlockTypes.BulletedList,
                        children: [EditingTestHelpers.Paragraph("A")]),
                    EditingTestHelpers.Paragraph("Hello"),
                ]));
        var state = new EditorState(document);

        state.SelectAll();

        Assert.Equal(
            new DocumentSelection(
                new DocumentPosition(new NodePath(0, 0), 0),
                new DocumentPosition(new NodePath(1), 5)),
            state.Selection);
        Assert.Equal(new DocumentPosition(new NodePath(0, 0), 0), state.SelectionAnchor);

        var empty = new EditorState(EditingTestHelpers.BlankPage());
        empty.SelectAll();
        Assert.Null(empty.Selection);
    }
}
