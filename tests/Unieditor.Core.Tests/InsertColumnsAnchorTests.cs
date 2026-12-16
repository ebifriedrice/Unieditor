using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class InsertColumnsAnchorTests
{
    private static Node Paragraph(string text = "", string? id = null)
    {
        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text), id: id);
    }

    private static Document Page(params Node[] children)
    {
        return new Document(new Node(BlockTypes.Page, children: children));
    }

    private static EditorState StateAt(Document document, NodePath path, int offset)
    {
        return new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, offset)));
    }

    [Fact]
    public void InsertColumnsAfterAnchorInsertsAfterItEvenForEmptyParagraph()
    {
        var anchor = new Node(BlockTypes.Paragraph, delta: TextDelta.Empty, id: "anchor-id");
        var tail = Paragraph("Tail", "tail-id");
        var state = StateAt(Page(anchor, tail), new NodePath(0), 0);

        var path = BlockCommands.InsertColumns(state, 2, new NodePath(0));

        Assert.Equal(new NodePath(1), path);
        var root = state.Document.Root;
        Assert.Equal(3, root.Children.Count);
        Assert.Same(anchor, root.Children[0]);
        var list = root.Children[1];
        Assert.Equal(BlockTypes.ColumnList, list.Type);
        Assert.Equal(2, list.Children.Count);
        Assert.All(list.Children, column =>
        {
            Assert.Equal(BlockTypes.Column, column.Type);
            Assert.Equal(BlockTypes.Paragraph, Assert.Single(column.Children).Type);
        });
        Assert.Same(tail, root.Children[2]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 0)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.True(state.Redo());
        Assert.Equal(3, state.Document.Root.Children.Count);
    }

    [Fact]
    public void InsertColumnsAfterUsesSuppliedCountAndSupportsNestedAnchor()
    {
        var cell = Paragraph("Cell", "cell-id");
        var column = new Node(BlockTypes.Column, children: [cell], id: "column-id");
        var list = new Node(BlockTypes.ColumnList, children: [column], id: "list-id");
        var tail = Paragraph("Tail", "tail-id");
        var state = StateAt(Page(list, tail), new NodePath(1), 0);

        var path = BlockCommands.InsertColumns(state, 3, new NodePath(0, 0, 0));

        Assert.Equal(new NodePath(0, 0, 1), path);
        var movedList = state.Document.Root.Children[0];
        Assert.Equal(2, movedList.Children[0].Children.Count);
        Assert.Same(cell, movedList.Children[0].Children[0]);
        var inserted = movedList.Children[0].Children[1];
        Assert.Equal(BlockTypes.ColumnList, inserted.Type);
        Assert.Equal(3, inserted.Children.Count);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 1, 0, 0), 0)),
            state.Selection);
    }

    [Fact]
    public void InsertColumnsAfterRejectsInvalidAnchorAndColumnCounts()
    {
        var document = Page(Paragraph("A", "a-id"));
        var state = StateAt(document, new NodePath(0), 0);

        Assert.Null(BlockCommands.InsertColumns(state, 2, NodePath.Root));
        Assert.Null(BlockCommands.InsertColumns(state, 2, new NodePath(5)));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => BlockCommands.InsertColumns(state, 1, new NodePath(0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => BlockCommands.InsertColumns(state, 6, new NodePath(0)));
    }
}
