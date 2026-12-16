using System.Text.Json.Nodes;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class DeleteBlockCommandsTests
{
    private static Attributes Attrs(params (string Key, object? Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, JsonNode?>>();
        foreach (var (key, value) in pairs)
        {
            JsonNode? node = value switch
            {
                null => null,
                string text => JsonValue.Create(text),
                int number => JsonValue.Create(number),
                bool boolean => JsonValue.Create(boolean),
                _ => throw new ArgumentException("Unsupported test attribute value."),
            };
            entries.Add(new KeyValuePair<string, JsonNode?>(key, node));
        }

        return Attributes.From(entries, includeNulls: true);
    }

    private static Node Paragraph(string text = "", string? id = null, Attributes? attributes = null, IEnumerable<Node>? children = null)
    {
        return new Node(BlockTypes.Paragraph, attributes: attributes, delta: TextDelta.FromPlainText(text), children: children, id: id);
    }

    private static Document Page(params Node[] children)
    {
        return new Document(new Node(BlockTypes.Page, children: children));
    }

    private static EditorState Collapsed(Document document, NodePath path, int offset)
    {
        return new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, offset)));
    }

    [Fact]
    public void DeleteRemovesSubtreeSelectsFollowingTextAndUndoes()
    {
        var child = Paragraph("Child", "child-id");
        var parent = Paragraph("Parent", "parent-id", children: [child]);
        var a = Paragraph("A", "a-id");
        var d = Paragraph("D", "d-id");
        var document = Page(a, parent, d);
        var selection = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0), 2));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.DeleteBlock(state, new NodePath(1)));

        var root = state.Document.Root;
        Assert.Equal(["a-id", "d-id"], root.Children.Select(node => node.Id));
        Assert.Same(d, root.Children[1]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(state.Undo());
        Assert.Same(document, state.Document);
        Assert.Equal(selection, state.Selection);
        Assert.True(state.Redo());
        Assert.Equal(["a-id", "d-id"], state.Document.Root.Children.Select(node => node.Id));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
    }

    [Fact]
    public void DeleteLastBlockSelectsPreviousTextBlockEnd()
    {
        var first = Paragraph("hello", "first-id");
        var second = Paragraph("bye", "second-id");
        var document = Page(first, second);
        var state = Collapsed(document, new NodePath(1), 2);

        Assert.True(BlockCommands.DeleteBlock(state, new NodePath(1)));

        Assert.Equal(["first-id"], state.Document.Root.Children.Select(node => node.Id));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 5)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void DeleteOnlyBlockKeepsPageNonEmptyWithParagraphAndSelectsIt()
    {
        var original = new Node(BlockTypes.Page, children: [Paragraph("only", "only-id")], id: "page-id");
        var document = new Document(original);
        var selection = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 4));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.DeleteBlock(state, new NodePath(0)));

        var paragraph = Assert.Single(state.Document.Root.Children);
        Assert.Equal(BlockTypes.Paragraph, paragraph.Type);
        Assert.Equal(TextDelta.Empty, paragraph.Delta);
        Assert.NotEqual("only-id", paragraph.Id);
        Assert.Equal("page-id", state.Document.Root.Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Same(document, state.Document);
        Assert.Equal(selection, state.Selection);

        var dividerDocument = Page(new Node(BlockTypes.Divider, id: "divider-id"));
        var dividerState = new EditorState(dividerDocument);
        Assert.True(BlockCommands.DeleteBlock(dividerState, new NodePath(0)));
        Assert.Equal(BlockTypes.Paragraph, Assert.Single(dividerState.Document.Root.Children).Type);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            dividerState.Selection);
    }

    [Fact]
    public void DeleteLastChildOfColumnInsertsParagraphAndSelectsFollowingText()
    {
        var p0 = Paragraph("A", "p0-id");
        var p1 = Paragraph("Cell", "p1-id");
        var col0 = new Node(BlockTypes.Column, children: [p0], id: "col0-id");
        var col1 = new Node(BlockTypes.Column, children: [p1], id: "col1-id");
        var list = new Node(BlockTypes.ColumnList, children: [col0, col1], id: "list-id");
        var tail = Paragraph("Tail", "tail-id");
        var document = Page(list, tail);
        var state = Collapsed(document, new NodePath(0, 0, 0), 1);

        Assert.True(BlockCommands.DeleteBlock(state, new NodePath(0, 0, 0)));

        var root = state.Document.Root;
        var emptiedColumn = root.Children[0].Children[0];
        var inserted = Assert.Single(emptiedColumn.Children);
        Assert.Equal(BlockTypes.Paragraph, inserted.Type);
        Assert.Equal(TextDelta.Empty, inserted.Delta);
        Assert.NotEqual("p0-id", inserted.Id);
        Assert.Equal("p1-id", Assert.Single(root.Children[0].Children[1].Children).Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1, 0), 0)),
            state.Selection);

        Assert.True(state.Undo());
        Assert.Same(document, state.Document);
    }

    [Fact]
    public void DeleteRemovesEmptyColumnListAndRepairsPageRoot()
    {
        var p0 = Paragraph("A", "p0-id");
        var column = new Node(BlockTypes.Column, children: [p0], id: "column-id");
        var list = new Node(BlockTypes.ColumnList, children: [column], id: "list-id");
        var tail = Paragraph("Tail", "tail-id");
        var document = Page(list, tail);
        var state = Collapsed(document, new NodePath(0, 0, 0), 1);

        Assert.True(BlockCommands.DeleteBlock(state, new NodePath(0, 0)));

        Assert.Equal(["tail-id"], state.Document.Root.Children.Select(node => node.Id));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            state.Selection);

        var singleListDocument = Page(
            new Node(
                BlockTypes.ColumnList,
                children: [new Node(BlockTypes.Column, children: [Paragraph("A", "a-id")], id: "column-id")],
                id: "list-id"));
        var singleState = Collapsed(singleListDocument, new NodePath(0, 0, 0), 1);
        Assert.True(BlockCommands.DeleteBlock(singleState, new NodePath(0, 0)));
        var replacement = Assert.Single(singleState.Document.Root.Children);
        Assert.Equal(BlockTypes.Paragraph, replacement.Type);
        Assert.Equal(TextDelta.Empty, replacement.Delta);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            singleState.Selection);
    }

    [Fact]
    public void DeleteOnlyTextWhenPageStillHasNonTextBlocksInsertsParagraphAtDeletionPoint()
    {
        var first = new Node(BlockTypes.Divider, id: "d0-id");
        var paragraph = Paragraph("only", "only-id");
        var second = new Node(BlockTypes.Divider, id: "d1-id");
        var document = Page(first, paragraph, second);
        var state = Collapsed(document, new NodePath(1), 1);

        Assert.True(BlockCommands.DeleteBlock(state, new NodePath(1)));

        var root = state.Document.Root;
        Assert.Equal(3, root.Children.Count);
        Assert.Equal("d0-id", root.Children[0].Id);
        Assert.Equal(BlockTypes.Paragraph, root.Children[1].Type);
        Assert.Equal(TextDelta.Empty, root.Children[1].Delta);
        Assert.Equal("d1-id", root.Children[2].Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Same(document, state.Document);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 1)),
            state.Selection);
    }

    [Fact]
    public void DeleteRejectsRootAndMissingPaths()
    {
        var document = Page(Paragraph("A", "a-id"));
        var state = Collapsed(document, new NodePath(0), 0);

        Assert.False(BlockCommands.DeleteBlock(state, NodePath.Root));
        Assert.False(BlockCommands.DeleteBlock(state, new NodePath(4)));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);
    }
}
