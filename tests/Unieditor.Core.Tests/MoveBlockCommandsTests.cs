using System.Text.Json.Nodes;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class MoveBlockCommandsTests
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

    private static Node Paragraph(string text = "", string? id = null, IEnumerable<Node>? children = null)
    {
        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text), children: children, id: id);
    }

    private static Node Plain(string text = "", string? id = null, IEnumerable<Node>? children = null)
    {
        return new Node(
            BlockTypes.Paragraph,
            attributes: Attrs((AttributeKeys.Align, "left")),
            delta: TextDelta.FromPlainText(text),
            children: children,
            id: id);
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
    public void MovesBlocksWithinSameParentBeforeAndAfterPreservingSiblingsAndIdentity()
    {
        var a = Paragraph("A", "a-id");
        var b = Paragraph("B", "b-id");
        var c = Paragraph("C", "c-id");
        var document = Page(a, b, c);
        var selection = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 1));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.MoveBlock(state, new NodePath(2), new NodePath(0), before: true));

        var root = state.Document.Root;
        Assert.Equal(["c-id", "a-id", "b-id"], root.Children.Select(child => child.Id));
        Assert.Same(c, root.Children[0]);
        Assert.Same(a, root.Children[1]);
        Assert.Same(b, root.Children[2]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(BlockCommands.MoveBlock(state, new NodePath(1), new NodePath(2), before: false));

        root = state.Document.Root;
        Assert.Equal(["c-id", "b-id", "a-id"], root.Children.Select(child => child.Id));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            state.Selection);
        Assert.Equal(2, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal(["c-id", "a-id", "b-id"], state.Document.Root.Children.Select(child => child.Id));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            state.Selection);
        Assert.True(state.Undo());
        Assert.Same(document, state.Document);
        Assert.Equal(selection, state.Selection);

        Assert.True(state.Redo());
        Assert.Equal(["c-id", "a-id", "b-id"], state.Document.Root.Children.Select(child => child.Id));
        Assert.True(state.Redo());
        Assert.Equal(["c-id", "b-id", "a-id"], state.Document.Root.Children.Select(child => child.Id));
    }

    [Fact]
    public void RejectsInvalidSourcesTargetsSelfDescendantsAndNoOpMoves()
    {
        var a = Paragraph("A", "a-id", [Paragraph("A1", "a1-id")]);
        var b = Paragraph("B", "b-id");
        var document = Page(a, b);
        var state = Collapsed(document, new NodePath(1), 0);

        Assert.False(BlockCommands.MoveBlock(state, NodePath.Root, new NodePath(0), before: true));
        Assert.False(BlockCommands.MoveBlock(state, new NodePath(0), NodePath.Root, before: true));
        Assert.False(BlockCommands.MoveBlock(state, new NodePath(0), new NodePath(0), before: true));
        Assert.False(BlockCommands.MoveBlock(state, new NodePath(0), new NodePath(0, 0), before: true));
        Assert.False(BlockCommands.MoveBlock(state, new NodePath(5), new NodePath(0), before: true));
        Assert.False(BlockCommands.MoveBlock(state, new NodePath(0), new NodePath(5), before: true));
        Assert.False(BlockCommands.MoveBlock(state, new NodePath(0), new NodePath(1), before: true));
        Assert.False(BlockCommands.MoveBlock(state, new NodePath(1), new NodePath(0), before: false));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);

        var three = Page(Paragraph("A", "a-id"), Paragraph("B", "b-id"), Paragraph("C", "c-id"));
        var threeState = Collapsed(three, new NodePath(1), 0);
        Assert.False(BlockCommands.MoveBlock(threeState, new NodePath(0), new NodePath(1), before: true));
        Assert.False(BlockCommands.MoveBlock(threeState, new NodePath(1), new NodePath(1), before: true));
        Assert.False(BlockCommands.MoveBlock(threeState, new NodePath(1), new NodePath(2), before: true));
        Assert.False(BlockCommands.MoveBlock(threeState, new NodePath(1), new NodePath(0), before: false));
        Assert.Same(three, threeState.Document);
        Assert.Equal(0, threeState.History.UndoCount);
    }

    [Fact]
    public void MovesSubtreesAcrossParentsAndRepairsEmptiedColumn()
    {
        var p0 = Paragraph("zero", "p0-id");
        var p1 = Paragraph("one", "p1-id");
        var child = Paragraph("child", "child-id");
        var parentBlock = Paragraph("parent", "parent-id", [child]);
        var col0 = new Node(BlockTypes.Column, children: [parentBlock], id: "col0-id");
        var col1 = new Node(BlockTypes.Column, children: [Paragraph("cell", "cell-id")], id: "col1-id");
        var list = new Node(BlockTypes.ColumnList, children: [col0, col1], id: "list-id");
        var tail = Paragraph("tail", "tail-id");
        var document = Page(p0, list, tail);
        var selection = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.MoveBlock(state, new NodePath(1, 0, 0), new NodePath(2), before: false));

        var root = state.Document.Root;
        Assert.Equal(["p0-id", "list-id", "tail-id", "parent-id"], root.Children.Select(childNode => childNode.Id));
        var movedParent = root.Children[3];
        Assert.Same(parentBlock, movedParent);
        Assert.Equal("child-id", Assert.Single(movedParent.Children).Id);

        var movedList = root.Children[1];
        Assert.Equal(2, movedList.Children.Count);
        var emptiedColumn = movedList.Children[0];
        Assert.Equal("col0-id", emptiedColumn.Id);
        Assert.Equal(BlockTypes.Column, emptiedColumn.Type);
        var replacement = Assert.Single(emptiedColumn.Children);
        Assert.Equal(BlockTypes.Paragraph, replacement.Type);
        Assert.Equal(TextDelta.Empty, replacement.Delta);
        Assert.NotEqual("parent-id", replacement.Id);
        Assert.Equal("cell-id", Assert.Single(movedList.Children[1].Children).Id);

        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(3), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Same(document, state.Document);
        Assert.Equal(selection, state.Selection);

        Assert.True(state.Redo());
        Assert.Equal(["p0-id", "list-id", "tail-id", "parent-id"], state.Document.Root.Children.Select(childNode => childNode.Id));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(3), 0)),
            state.Selection);
    }

    [Fact]
    public void MovesBlockIntoColumnBeforeAndAfterTargetRemappingShiftedPaths()
    {
        var a = Paragraph("A", "a-id");
        var p0 = Paragraph("P0", "p0-id");
        var p1 = Paragraph("P1", "p1-id");
        var col0 = new Node(BlockTypes.Column, children: [p0], id: "col0-id");
        var col1 = new Node(BlockTypes.Column, children: [p1], id: "col1-id");
        var list = new Node(BlockTypes.ColumnList, children: [col0, col1], id: "list-id");
        var document = Page(a, list);
        var state = Collapsed(document, new NodePath(0), 1);

        Assert.True(BlockCommands.MoveBlock(state, new NodePath(0), new NodePath(1, 1, 0), before: true));

        var root = state.Document.Root;
        Assert.Equal(["list-id"], root.Children.Select(child => child.Id));
        var movedList = root.Children[0];
        Assert.Equal(["p0-id"], movedList.Children[0].Children.Select(child => child.Id));
        Assert.Equal(["a-id", "p1-id"], movedList.Children[1].Children.Select(child => child.Id));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1, 0), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(BlockCommands.MoveBlock(state, new NodePath(0, 1, 0), new NodePath(0, 0, 0), before: false));

        movedList = state.Document.Root.Children[0];
        Assert.Equal(["p0-id", "a-id"], movedList.Children[0].Children.Select(child => child.Id));
        Assert.Equal(["p1-id"], movedList.Children[1].Children.Select(child => child.Id));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 1), 0)),
            state.Selection);
        Assert.Equal(2, state.History.UndoCount);
    }

    [Fact]
    public void MovesNestedBlockBeforeAncestorTarget()
    {
        var child = Paragraph("Child", "child-id");
        var parent = Paragraph("Parent", "parent-id", [child]);
        var document = Page(Paragraph("Before", "before-id"), parent);
        var state = Collapsed(document, new NodePath(1, 0), 1);

        Assert.True(BlockCommands.MoveBlock(state, new NodePath(1, 0), new NodePath(1), before: true));

        var root = state.Document.Root;
        Assert.Equal(["before-id", "child-id", "parent-id"], root.Children.Select(childNode => childNode.Id));
        Assert.Empty(root.Children[1].Children);
        Assert.Empty(root.Children[2].Children);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void SelectionFallsBackToFollowingThenAnyTextBlockAndCanBecomeNull()
    {
        var a = Paragraph("A", "a-id");
        var divider = new Node(BlockTypes.Divider, id: "d-id");
        var b = Paragraph("B", "b-id");
        var document = Page(a, divider, b);
        var state = Collapsed(document, new NodePath(0), 1);

        Assert.True(BlockCommands.MoveBlock(state, new NodePath(1), new NodePath(2), before: false));

        Assert.Equal(["a-id", "b-id", "d-id"], state.Document.Root.Children.Select(child => child.Id));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            state.Selection);

        Assert.True(BlockCommands.MoveBlock(state, new NodePath(2), new NodePath(0), before: false));

        Assert.Equal(["a-id", "d-id", "b-id"], state.Document.Root.Children.Select(child => child.Id));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            state.Selection);

        var noTextDocument = Page(
            new Node(BlockTypes.Divider, id: "d0-id"),
            new Node(BlockTypes.Divider, id: "d1-id"));
        var noTextState = new EditorState(noTextDocument);
        Assert.Null(noTextState.Selection);

        Assert.True(BlockCommands.MoveBlock(noTextState, new NodePath(0), new NodePath(1), before: false));

        Assert.Equal(["d1-id", "d0-id"], noTextState.Document.Root.Children.Select(child => child.Id));
        Assert.Null(noTextState.Selection);
        Assert.Equal(1, noTextState.History.UndoCount);
    }

    [Fact]
    public void MoveFromColumnLeavesSiblingContentWithoutRepairWhenNotEmpty()
    {
        var p0 = Paragraph("P0", "p0-id");
        var p1 = Paragraph("P1", "p1-id");
        var col = new Node(BlockTypes.Column, children: [p0, p1], id: "col-id");
        var list = new Node(BlockTypes.ColumnList, children: [col], id: "list-id");
        var tail = Paragraph("Tail", "tail-id");
        var document = Page(list, tail);
        var state = Collapsed(document, new NodePath(0, 0, 0), 1);

        Assert.True(BlockCommands.MoveBlock(state, new NodePath(0, 0, 0), new NodePath(1), before: false));

        var root = state.Document.Root;
        Assert.Equal(["list-id", "tail-id", "p0-id"], root.Children.Select(child => child.Id));
        Assert.Equal(["p1-id"], Assert.Single(root.Children[0].Children).Children.Select(child => child.Id));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            state.Selection);
    }
}
