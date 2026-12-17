using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ResetColumnWidthsCommandTests
{
    private static Attributes Attrs(params (string Key, AttributeValue? Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, AttributeValue?>>();
        foreach (var (key, value) in pairs)
        {
            entries.Add(new KeyValuePair<string, AttributeValue?>(key, value));
        }

        return Attributes.From(entries);
    }

    private static Node Paragraph(string text, string? id = null)
    {
        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text), id: id);
    }

    private static Node Column(string? id, Attributes? attributes, params Node[] children)
    {
        return new Node(
            BlockTypes.Column,
            attributes,
            children: children.Length == 0 ? [Paragraph("cell")] : children,
            id: id);
    }

    private static Node ColumnList(string id, params Node[] children)
    {
        return new Node(BlockTypes.ColumnList, children: children, id: id);
    }

    private static Document Page(params Node[] children)
    {
        return new Document(new Node(BlockTypes.Page, children: children));
    }

    private static EditorState StateWithColumns(Attributes? firstAttributes, Attributes? secondAttributes)
    {
        var list = ColumnList(
            "list-id",
            Column(
                "col-0",
                firstAttributes,
                Paragraph("left", "left-id")),
            Column(
                "col-1",
                secondAttributes,
                Paragraph("right", "right-id")));
        var document = Page(Paragraph("intro", "intro-id"), list, Paragraph("tail", "tail-id"));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(1, 0, 0), 1),
            new DocumentPosition(new NodePath(1, 1, 0), 2));
        return new EditorState(document, selection);
    }

    [Fact]
    public void ResetColumnWidthsRemovesWidthsAndRecordsOneUndoStep()
    {
        var columnAttributes = Attrs(
            (AttributeKeys.ColumnWidth, AttributeValue.From(0.25d)),
            (AttributeKeys.Align, "center"));
        var state = StateWithColumns(columnAttributes, Attrs((AttributeKeys.ColumnWidth, AttributeValue.From(0.75d))));
        var originalSelection = state.Selection;
        var originalList = state.Document.Root.Children[1];
        var firstCell = originalList.Children[0].Children[0];
        var secondCell = originalList.Children[1].Children[0];

        Assert.True(BlockCommands.ResetColumnWidths(state, new NodePath(1)));

        var list = state.Document.Root.Children[1];
        Assert.Equal("list-id", list.Id);
        Assert.Equal(2, list.Children.Count);
        Assert.Equal("col-0", list.Children[0].Id);
        Assert.Equal("col-1", list.Children[1].Id);
        Assert.Same(firstCell, list.Children[0].Children[0]);
        Assert.Same(secondCell, list.Children[1].Children[0]);
        Assert.False(list.Children[0].Attributes.ContainsKey(AttributeKeys.ColumnWidth));
        Assert.False(list.Children[1].Attributes.ContainsKey(AttributeKeys.ColumnWidth));
        Assert.Equal("center", list.Children[0].Attributes.GetString(AttributeKeys.Align));
        Assert.Equal(new[] { 0.5d, 0.5d }, ColumnLayout.ResolveWidths(list));
        Assert.Equal(originalSelection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        var restored = state.Document.Root.Children[1];
        Assert.True(ColumnLayout.TryGetStoredWidth(restored.Children[0], out var first));
        Assert.True(ColumnLayout.TryGetStoredWidth(restored.Children[1], out var second));
        Assert.Equal(0.25d, first, 10);
        Assert.Equal(0.75d, second, 10);
        Assert.Equal("center", restored.Children[0].Attributes.GetString(AttributeKeys.Align));
        Assert.Equal(originalSelection, state.Selection);

        Assert.True(state.Redo());
        var redone = state.Document.Root.Children[1];
        Assert.False(redone.Children[0].Attributes.ContainsKey(AttributeKeys.ColumnWidth));
        Assert.False(redone.Children[1].Attributes.ContainsKey(AttributeKeys.ColumnWidth));
        Assert.Equal(originalSelection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.False(state.CanRedo);

        Assert.False(BlockCommands.ResetColumnWidths(state, new NodePath(1)));
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void ResetColumnWidthsRemovesPartialAndMalformedWidths()
    {
        var state = StateWithColumns(
            Attrs((AttributeKeys.ColumnWidth, AttributeValue.From(0.4d))),
            Attrs((AttributeKeys.ColumnWidth, AttributeValue.From("malformed"))));

        Assert.True(BlockCommands.ResetColumnWidths(state, new NodePath(1)));
        Assert.All(
            state.Document.Root.Children[1].Children,
            column => Assert.False(column.Attributes.ContainsKey(AttributeKeys.ColumnWidth)));
        Assert.Equal(new[] { 0.5d, 0.5d }, ColumnLayout.ResolveWidths(state.Document.Root.Children[1]));

        Assert.True(state.Undo());
        var restored = state.Document.Root.Children[1];
        Assert.True(ColumnLayout.TryGetStoredWidth(restored.Children[0], out var first));
        Assert.Equal(0.4d, first, 10);
        Assert.True(restored.Children[1].Attributes.ContainsKey(AttributeKeys.ColumnWidth));
    }

    [Fact]
    public void ResetColumnWidthsNoOpWithoutStoredWidths()
    {
        var state = StateWithColumns(Attrs((AttributeKeys.Align, "left")), null);
        var originalDocument = state.Document;
        var originalSelection = state.Selection;

        Assert.False(BlockCommands.ResetColumnWidths(state, new NodePath(1)));

        Assert.Same(originalDocument, state.Document);
        Assert.Equal(originalSelection, state.Selection);
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void ResetColumnWidthsRejectsInvalidPathsAndShapes()
    {
        var state = StateWithColumns(
            Attrs((AttributeKeys.ColumnWidth, AttributeValue.From(0.25d))),
            Attrs((AttributeKeys.ColumnWidth, AttributeValue.From(0.75d))));
        var originalDocument = state.Document;

        Assert.False(BlockCommands.ResetColumnWidths(state, NodePath.Root));
        Assert.False(BlockCommands.ResetColumnWidths(state, new NodePath(99)));
        Assert.False(BlockCommands.ResetColumnWidths(state, new NodePath(0)));
        Assert.False(BlockCommands.ResetColumnWidths(state, new NodePath(1, 0)));
        Assert.Same(originalDocument, state.Document);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Throws<ArgumentNullException>(() => BlockCommands.ResetColumnWidths(null!, new NodePath(1)));

        var single = Page(ColumnList(
            "single",
            Column("only", Attrs((AttributeKeys.ColumnWidth, AttributeValue.From(1d))))));
        var singleState = new EditorState(single);
        Assert.False(BlockCommands.ResetColumnWidths(singleState, new NodePath(0)));
        Assert.Equal(0, singleState.History.UndoCount);

        var mixed = Page(ColumnList(
            "mixed",
            Column("col", Attrs((AttributeKeys.ColumnWidth, AttributeValue.From(0.5d)))),
            new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("paragraph"))));
        var mixedState = new EditorState(mixed);
        Assert.False(BlockCommands.ResetColumnWidths(mixedState, new NodePath(0)));
        Assert.Equal(0, mixedState.History.UndoCount);
    }
}
