using System.Text.Json.Nodes;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class DuplicateBlockCommandsTests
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
    public void DuplicateClonesSubtreeWithFreshIdsAndSelectsFirstTextInClone()
    {
        var grandchild = Paragraph("Grandchild", "grandchild-id");
        var child = Paragraph("Child", "child-id", children: [grandchild]);
        var source = Paragraph(
            "Source",
            "source-id",
            Attrs((AttributeKeys.Align, "center"), ("custom", "keep")),
            [child]);
        var sibling = Paragraph("Sibling", "sibling-id");
        var document = Page(source, sibling);
        var selection = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.DuplicateBlock(state, new NodePath(0)));

        var root = state.Document.Root;
        Assert.Equal(3, root.Children.Count);
        Assert.Same(source, root.Children[0]);
        Assert.Same(sibling, root.Children[2]);
        var clone = root.Children[1];
        Assert.NotSame(source, clone);
        Assert.Equal(BlockTypes.Paragraph, clone.Type);
        Assert.Equal("Source", clone.Delta!.PlainText);
        Assert.Equal("center", clone.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("keep", clone.Attributes.GetString("custom"));

        var allIds = state.Document.Enumerate().Select(entry => entry.Node.Id).ToList();
        Assert.Equal(allIds.Count, allIds.Distinct(StringComparer.Ordinal).Count());
        Assert.NotEqual("source-id", clone.Id);
        var clonedChild = Assert.Single(clone.Children);
        Assert.NotSame(child, clonedChild);
        Assert.Equal("Child", clonedChild.Delta!.PlainText);
        Assert.NotEqual("child-id", clonedChild.Id);
        var clonedGrandchild = Assert.Single(clonedChild.Children);
        Assert.NotSame(grandchild, clonedGrandchild);
        Assert.Equal("Grandchild", clonedGrandchild.Delta!.PlainText);
        Assert.NotEqual("grandchild-id", clonedGrandchild.Id);

        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(state.Undo());
        Assert.Same(document, state.Document);
        Assert.Equal(selection, state.Selection);
        Assert.True(state.Redo());
        Assert.Equal(3, state.Document.Root.Children.Count);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
    }

    [Fact]
    public void DuplicateNonTextContainerSelectsFirstTextInCloneAndFallsBackToFollowingOrAny()
    {
        var cell = Paragraph("Cell", "cell-id");
        var column = new Node(BlockTypes.Column, children: [cell], id: "column-id");
        var list = new Node(BlockTypes.ColumnList, children: [column], id: "list-id");
        var document = Page(list);
        var state = Collapsed(document, new NodePath(0), 0);

        Assert.True(BlockCommands.DuplicateBlock(state, new NodePath(0)));

        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 0)),
            state.Selection);
        var clone = state.Document.Root.Children[1];
        Assert.NotEqual("list-id", clone.Id);
        Assert.Single(list.Children);

        var divider = new Node(BlockTypes.Divider, id: "divider-id");
        var after = Paragraph("After", "after-id");
        var before = Paragraph("Before", "before-id");
        var mixedDocument = Page(before, divider, after);
        var mixedState = Collapsed(mixedDocument, new NodePath(0), 1);

        Assert.True(BlockCommands.DuplicateBlock(mixedState, new NodePath(1)));

        Assert.Equal(4, mixedState.Document.Root.Children.Count);
        Assert.Equal(BlockTypes.Paragraph, mixedState.Document.Root.Children[0].Type);
        Assert.Equal(BlockTypes.Divider, mixedState.Document.Root.Children[1].Type);
        Assert.Equal(BlockTypes.Divider, mixedState.Document.Root.Children[2].Type);
        Assert.Equal(BlockTypes.Paragraph, mixedState.Document.Root.Children[3].Type);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(3), 0)),
            mixedState.Selection);

        var lastDocument = Page(before, divider);
        var lastState = Collapsed(lastDocument, new NodePath(1), 0);
        Assert.True(BlockCommands.DuplicateBlock(lastState, new NodePath(1)));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            lastState.Selection);

        var noTextDocument = Page(new Node(BlockTypes.Divider, id: "d-id"));
        var noTextState = new EditorState(noTextDocument);
        Assert.True(BlockCommands.DuplicateBlock(noTextState, new NodePath(0)));
        Assert.Null(noTextState.Selection);
        Assert.Equal(2, noTextState.Document.Root.Children.Count);
    }

    [Fact]
    public void DuplicateRejectsRootAndMissingPaths()
    {
        var document = Page(Paragraph("A", "a-id"));
        var state = Collapsed(document, new NodePath(0), 0);

        Assert.False(BlockCommands.DuplicateBlock(state, NodePath.Root));
        Assert.False(BlockCommands.DuplicateBlock(state, new NodePath(5)));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);
    }
}
