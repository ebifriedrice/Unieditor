using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ContentEditableCommandsTests
{
    private static Node Paragraph(string text, bool? contentEditable = null, string? id = null, Attributes? extra = null)
    {
        var attributes = extra ?? Attributes.Empty;
        if (contentEditable.HasValue)
        {
            attributes = attributes.Set(AttributeKeys.ContentEditable, contentEditable.Value);
        }
        else if (extra is null)
        {
            attributes = Attributes.Empty.Set(AttributeKeys.Align, "center");
        }

        return new Node(BlockTypes.Paragraph, attributes, TextDelta.FromPlainText(text), id: id);
    }

    private static Node WithContentEditable(Node node, bool contentEditable)
    {
        return node.WithAttributes(node.Attributes.Set(AttributeKeys.ContentEditable, contentEditable));
    }

    private static EditorState Collapsed(Document document, NodePath path, int offset)
    {
        return new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(path, offset)));
    }

    [Fact]
    public void SetBlockContentEditablePreservesNodeIdentityAttributesSelectionAndUndoesInOneStep()
    {
        var node = Paragraph("hello", id: "node-id");
        var document = new Document(new Node(BlockTypes.Page, children: [node, Paragraph("next")]));
        var selection = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2));
        var state = new EditorState(document, selection);
        var otherAttrsBefore = node.Attributes.Remove(AttributeKeys.ContentEditable);

        Assert.True(BlockCommands.SetBlockContentEditable(state, new NodePath(0), false));

        var nonEditable = state.Document.GetNode(new NodePath(0));
        Assert.Equal("node-id", nonEditable.Id);
        Assert.False(nonEditable.Attributes.GetBool(AttributeKeys.ContentEditable, defaultValue: true));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0)));
        Assert.Equal(otherAttrsBefore, nonEditable.Attributes.Remove(AttributeKeys.ContentEditable));
        Assert.Equal("hello", nonEditable.Delta!.PlainText);
        Assert.Equal(selection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(1)));

        Assert.False(BlockCommands.SetBlockContentEditable(state, new NodePath(0), false));
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(BlockCommands.ToggleBlockContentEditable(state, new NodePath(0)));
        var editable = state.Document.GetNode(new NodePath(0));
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0)));
        Assert.False(editable.Attributes.ContainsKey(AttributeKeys.ContentEditable));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(state.Undo());
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0)));
        Assert.True(state.Redo());
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0)));
    }

    [Fact]
    public void ExplicitTrueChildOverridesNonEditableAncestorAndFalseReDisables()
    {
        var leaf = Paragraph("leaf", id: "leaf");
        var column = new Node(BlockTypes.Column, children: [leaf], id: "column");
        var list = new Node(
            BlockTypes.ColumnList,
            Attributes.Empty.Set(AttributeKeys.ContentEditable, false),
            children: [column],
            id: "list");
        var document = new Document(new Node(BlockTypes.Page, children: [list]));
        var state = Collapsed(document, new NodePath(0, 0, 0), 1);

        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0)));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0, 0)));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0, 0, 0)));

        Assert.True(BlockCommands.SetBlockContentEditable(state, new NodePath(0, 0), true));
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0, 0)));
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0, 0, 0)));
        Assert.True(state.Document.GetNode(new NodePath(0, 0)).Attributes.GetBool(AttributeKeys.ContentEditable));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0)));

        Assert.True(BlockCommands.SetBlockContentEditable(state, new NodePath(0, 0, 0), false));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0, 0, 0)));
        Assert.False(state.Document.GetNode(new NodePath(0, 0, 0)).Attributes.GetBool(AttributeKeys.ContentEditable, true));
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0, 0)));

        Assert.True(BlockCommands.ToggleBlockContentEditable(state, new NodePath(0, 0, 0)));
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0, 0, 0)));
        Assert.False(state.Document.GetNode(new NodePath(0, 0, 0)).Attributes.ContainsKey(AttributeKeys.ContentEditable));

        Assert.True(BlockCommands.SetBlockContentEditable(state, new NodePath(0, 0), false));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0, 0, 0)));
    }

    [Fact]
    public void SetBlockContentEditableRejectsRootInvalidAndNoOpStates()
    {
        var document = new Document(new Node(BlockTypes.Page, children: [Paragraph("a"), Paragraph("b")]));
        var state = Collapsed(document, new NodePath(0), 0);

        Assert.False(BlockCommands.SetBlockContentEditable(state, NodePath.Root, false));
        Assert.False(BlockCommands.SetBlockContentEditable(state, new NodePath(9), false));
        Assert.False(BlockCommands.SetBlockContentEditable(state, new NodePath(0), true));
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void SetPageContentEditableDisablesPageAndAlwaysAllowsReEnabling()
    {
        var document = new Document(
            new Node(
                BlockTypes.Page,
                Attributes.Empty.Set(AttributeKeys.PageTitle, "Title"),
                children: [Paragraph("a"), Paragraph("island", contentEditable: true), Paragraph("b")]));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 0),
            new DocumentPosition(new NodePath(2), 1));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.SetPageContentEditable(state, false));
        Assert.False(ContentEditablePolicy.IsPageContentEditable(state.Document));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, NodePath.Root));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0)));
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(1)));
        Assert.False(ContentEditablePolicy.IsSelectionContentEditable(state.Document, selection));
        Assert.Equal("Title", state.Document.Root.Attributes.GetString(AttributeKeys.PageTitle));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
        Assert.False(BlockCommands.SetPageContentEditable(state, false));
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(BlockCommands.SetPageContentEditable(state, true));
        Assert.True(ContentEditablePolicy.IsPageContentEditable(state.Document));
        Assert.False(state.Document.Root.Attributes.ContainsKey(AttributeKeys.ContentEditable));
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0)));
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(1)));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(2, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.False(ContentEditablePolicy.IsPageContentEditable(state.Document));
        Assert.True(state.Undo());
        Assert.True(ContentEditablePolicy.IsPageContentEditable(state.Document));
        Assert.True(state.Redo());
        Assert.False(ContentEditablePolicy.IsPageContentEditable(state.Document));
    }

    [Fact]
    public void PersistentUpdatesPreserveContentEditableOnPageBlockAndContainer()
    {
        var nested = Paragraph("nested", contentEditable: false, id: "nested-id");
        var column = new Node(
            BlockTypes.Column,
            Attributes.Empty.Set(AttributeKeys.ContentEditable, true),
            children: [nested],
            id: "column-id");
        var document = new Document(
            new Node(
                BlockTypes.Page,
                Attributes.Empty.Set(AttributeKeys.ContentEditable, false),
                children:
                [
                    Paragraph("block", contentEditable: false, id: "block-id"),
                    new Node(BlockTypes.ColumnList, children: [column], id: "list-id"),
                ],
                id: "page-id"));

        var updated = document.UpdateNode(
            new NodePath(0),
            node => node.WithDelta(TextDelta.FromPlainText("changed")));

        Assert.False(updated.Root.Attributes.GetBool(AttributeKeys.ContentEditable, defaultValue: true));
        Assert.False(updated.Root.Children[0].Attributes.GetBool(AttributeKeys.ContentEditable, defaultValue: true));
        Assert.Equal("changed", updated.Root.Children[0].Delta!.PlainText);
        Assert.False(updated.Root.Children[1].Attributes.ContainsKey(AttributeKeys.ContentEditable));
        Assert.True(updated.Root.Children[1].Children[0].Attributes.GetBool(AttributeKeys.ContentEditable));
        Assert.False(updated.Root.Children[1].Children[0].Children[0].Attributes.GetBool(AttributeKeys.ContentEditable, defaultValue: true));
        Assert.True(ContentEditablePolicy.IsContentEditable(updated, new NodePath(1, 0)));
        Assert.False(ContentEditablePolicy.IsContentEditable(updated, new NodePath(1, 0, 0)));
        Assert.True(ContentEditablePolicy.IsContentEditable(document, new NodePath(1, 0)));
        Assert.False(ContentEditablePolicy.IsContentEditable(document, new NodePath(1, 0, 0)));
    }

    [Fact]
    public void UndoRejectsStaleEditIntoCurrentlyNonEditableBlockWithoutConsumingHistory()
    {
        var document = new Document(new Node(BlockTypes.Page, children: [Paragraph("a", id: "block")]));
        var state = Collapsed(document, new NodePath(0), 1);
        Assert.True(TextEditingCommands.InsertText(state, "b"));
        Assert.Equal("ab", state.Document.Root.Children[0].Delta!.PlainText);
        var undoCount = state.History.UndoCount;

        var nonEditableDocument = state.Document.UpdateNode(
            new NodePath(0),
            node => WithContentEditable(node, false));
        state.ResetDocument(nonEditableDocument, state.Selection, clearHistory: false);
        var nodeBefore = state.Document.GetNode(new NodePath(0));

        Assert.False(state.Undo());
        Assert.Same(nonEditableDocument, state.Document);
        Assert.Same(nodeBefore, state.Document.GetNode(new NodePath(0)));
        Assert.Equal("ab", state.Document.GetNode(new NodePath(0)).Delta!.PlainText);
        Assert.Equal(undoCount, state.History.UndoCount);
    }

    [Fact]
    public void UndoOfUnrelatedEditAndContentEditableOperationRemainAvailableAroundNonEditableBlock()
    {
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("a", id: "a"),
            Paragraph("b", id: "b"),
        ]));
        var state = Collapsed(document, new NodePath(0), 1);

        Assert.True(BlockCommands.SetBlockContentEditable(state, new NodePath(0), false));
        state.SetCaret(new DocumentPosition(new NodePath(1), 1));
        Assert.True(TextEditingCommands.InsertText(state, "!"));

        Assert.True(state.Undo());
        Assert.Equal("b", state.Document.GetNode(new NodePath(1)).Delta!.PlainText);
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0)));

        Assert.True(state.Undo());
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0)));
        Assert.Equal("b", state.Document.GetNode(new NodePath(1)).Delta!.PlainText);
    }

    [Fact]
    public void CommandPreservesPendingMarksAndSelection()
    {
        var document = new Document(new Node(BlockTypes.Page, children: [Paragraph("text")]));
        var state = Collapsed(document, new NodePath(0), 2);
        Assert.True(FormattingCommands.ToggleBold(state));
        var pending = state.PendingMarks;
        var selection = state.Selection;

        Assert.True(BlockCommands.SetBlockContentEditable(state, new NodePath(0), false));

        Assert.Equal(pending, state.PendingMarks);
        Assert.Equal(selection, state.Selection);
    }
}
