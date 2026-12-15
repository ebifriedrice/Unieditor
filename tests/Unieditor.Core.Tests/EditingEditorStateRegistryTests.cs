using System.Text.Json.Nodes;
using Unieditor.Core.Blocks;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class EditingEditorStateRegistryTests
{
    [Fact]
    public void ConstructorAndBlankUseDefaultRegistryUnlessProvided()
    {
        var document = EditingTestHelpers.SingleParagraphDocument();
        var defaultState = new EditorState(document);
        Assert.NotNull(defaultState.BlockRegistry);
        Assert.Same(defaultState.BlockRegistry, defaultState.Blocks);
        Assert.True(defaultState.BlockRegistry.TryGet(BlockTypes.Paragraph, out _));

        var custom = BlockRegistry.CreateDefault();
        custom.Register(new BlockDefinition
        {
            Type = "code_block",
            IsTextBlock = true,
            EnterMode = EnterMode.SoftLineBreak,
        });

        var customState = new EditorState(document, null, custom);
        Assert.Same(custom, customState.BlockRegistry);
        Assert.Same(custom, customState.Blocks);

        var blank = EditorState.Blank();
        Assert.NotNull(blank.BlockRegistry);
        Assert.True(blank.BlockRegistry.TryGet(BlockTypes.Paragraph, out _));

        var customBlank = EditorState.Blank(blockRegistry: custom);
        Assert.Same(custom, customBlank.BlockRegistry);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), customBlank.Selection!.Start);
    }

    [Fact]
    public void ResetDocumentReplacesStateAndClearsHistoryByDefault()
    {
        var first = EditingTestHelpers.SingleParagraphDocument("Hello");
        var path = new NodePath(0);
        var state = new EditorState(first, DocumentSelection.Collapsed(new DocumentPosition(path, 2)));
        var bold = Attributes.Empty.Set(InlineKeys.Bold, true);
        var mark = state.CreateTransaction();
        mark.HistoryKind = HistoryKind.Typing;
        mark.SetPendingMarks(bold);
        Assert.True(state.Apply(mark));
        state.SetComposition(new CompositionRange(path, 1, 2));
        Assert.True(state.History.CanUndo);

        var second = EditingTestHelpers.TwoParagraphDocument("One", "Two");
        EditorStateChangedEventArgs? captured = null;
        var eventCount = 0;
        state.Changed += (_, args) =>
        {
            eventCount++;
            captured = args;
        };
        var selection = DocumentSelection.Create(new NodePath(1), 1, 8);

        state.ResetDocument(second, selection);

        Assert.Same(second, state.Document);
        Assert.Equal(DocumentSelection.Create(new NodePath(1), 1, 3), state.Selection);
        Assert.Equal(new DocumentPosition(new NodePath(1), 1), state.SelectionAnchor);
        Assert.Equal(Attributes.Empty, state.PendingMarks);
        Assert.Null(state.Composition);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal(0, state.History.RedoCount);
        Assert.False(state.History.CanUndo);
        Assert.False(state.History.CanRedo);
        Assert.Equal(1, eventCount);
        Assert.NotNull(captured);
        Assert.Same(first, captured!.OldDocument);
        Assert.Same(second, captured.NewDocument);
        Assert.True(captured.DocumentChanged);
        Assert.Equal(EditorChangeSource.Programmatic, captured.Source);
        Assert.Null(captured.Transaction);
        Assert.Equal(bold, captured.OldPendingMarks);
        Assert.Equal(Attributes.Empty, captured.NewPendingMarks);
        Assert.NotNull(captured.OldComposition);
        Assert.Null(captured.NewComposition);
    }

    [Fact]
    public void ResetDocumentCanKeepHistoryAndSealsOpenGroup()
    {
        var first = EditingTestHelpers.SingleParagraphDocument("Hello");
        var path = new NodePath(0);
        var state = new EditorState(first, DocumentSelection.Collapsed(new DocumentPosition(path, 0)));
        var typing = state.CreateTransaction();
        typing.SetDelta(path, TextDelta.FromPlainText("Hi"));
        typing.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 2)));
        typing.HistoryKind = HistoryKind.Typing;
        Assert.True(state.Apply(typing));
        Assert.True(state.History.IsGroupOpen);
        Assert.Equal(1, state.History.UndoCount);

        var second = EditingTestHelpers.SingleParagraphDocument("New");
        state.ResetDocument(second, new DocumentSelection(new NodePath(0), 0, 3), clearHistory: false);

        Assert.Equal(1, state.History.UndoCount);
        Assert.False(state.History.IsGroupOpen);
        Assert.Equal(DocumentSelection.Create(new NodePath(0), 0, 3), state.Selection);
    }

    [Fact]
    public void ResetDocumentWithoutSelectionClearsSelectionAndClampsBadSelection()
    {
        var state = EditorState.Blank();
        var next = EditingTestHelpers.BlankPage();
        state.ResetDocument(next);
        Assert.Same(next, state.Document);
        Assert.Null(state.Selection);
        Assert.Null(state.SelectionAnchor);

        var withText = EditingTestHelpers.SingleParagraphDocument("Hello");
        state.ResetDocument(withText, new DocumentSelection(new NodePath(0), 4, 99));
        Assert.Equal(DocumentSelection.Create(new NodePath(0), 4, 5), state.Selection);

        state.ResetDocument(withText, new DocumentSelection(new NodePath(5), 0, 1));
        Assert.NotNull(state.Selection);
        Assert.True(state.Selection!.IsCollapsed);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), state.Selection.Start);

        Assert.Throws<ArgumentNullException>(() => state.ResetDocument(null!));
    }
}
