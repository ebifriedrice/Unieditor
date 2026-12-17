using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ResizeColumnsCommandTests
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

    private static Node Paragraph(string text = "cell", string? id = null)
    {
        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text), id: id);
    }

    private static Node Column(string? id = null, Attributes? attributes = null, params Node[] children)
    {
        return new Node(
            BlockTypes.Column,
            attributes,
            children: children.Length == 0 ? [Paragraph()] : children,
            id: id);
    }

    private static Node ColumnList(string? id = null, params Node[] columns)
    {
        return new Node(BlockTypes.ColumnList, children: columns, id: id);
    }

    private static Document Page(params Node[] children)
    {
        return new Document(new Node(BlockTypes.Page, children: children));
    }

    private static EditorState StateWithColumns(
        int columnCount = 2,
        Attributes? columnAttributes = null)
    {
        var columns = new Node[columnCount];
        for (var i = 0; i < columnCount; i++)
        {
            columns[i] = Column(
                $"col-{i}",
                columnAttributes,
                Paragraph($"cell-{i}", $"cell-{i}-id"));
        }

        var columnList = ColumnList("list-id", columns);
        var document = Page(Paragraph("intro"), columnList, Paragraph("tail"));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(1, 0, 0), 1),
            new DocumentPosition(new NodePath(1, 1, 0), 0));
        return new EditorState(document, selection);
    }

    [Fact]
    public void ResizeColumnsNormalizesWidthsAndPreservesIdentityChildrenAttributesAndSelection()
    {
        var state = StateWithColumns(
            columnAttributes: Attrs((AttributeKeys.Align, "left"), (AttributeKeys.BackgroundColor, "#FFEEEEEE")));
        var originalDocument = state.Document;
        var originalSelection = state.Selection;
        var originalList = originalDocument.Root.Children[1];
        var originalIntro = originalDocument.Root.Children[0];
        var originalTail = originalDocument.Root.Children[2];
        var firstColumn = originalList.Children[0];
        var secondColumn = originalList.Children[1];
        var firstCell = firstColumn.Children[0];
        var secondCell = secondColumn.Children[0];

        Assert.True(BlockCommands.ResizeColumns(state, new NodePath(1), [2d, 6d]));

        var root = state.Document.Root;
        Assert.Same(originalIntro, root.Children[0]);
        Assert.Same(originalTail, root.Children[2]);
        var list = root.Children[1];
        Assert.Equal(originalList.Id, list.Id);
        Assert.Equal(BlockTypes.ColumnList, list.Type);
        Assert.Equal(2, list.Children.Count);

        var resizedFirst = list.Children[0];
        var resizedSecond = list.Children[1];
        Assert.Equal(firstColumn.Id, resizedFirst.Id);
        Assert.Equal(secondColumn.Id, resizedSecond.Id);
        Assert.Equal(BlockTypes.Column, resizedFirst.Type);
        Assert.Equal(BlockTypes.Column, resizedSecond.Type);
        Assert.Same(firstCell, resizedFirst.Children[0]);
        Assert.Same(secondCell, resizedSecond.Children[0]);
        Assert.Equal("left", resizedFirst.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("#FFEEEEEE", resizedFirst.Attributes.GetString(AttributeKeys.BackgroundColor));
        Assert.Equal("left", resizedSecond.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("#FFEEEEEE", resizedSecond.Attributes.GetString(AttributeKeys.BackgroundColor));

        Assert.True(ColumnLayout.TryGetStoredWidth(resizedFirst, out var firstWidth));
        Assert.True(ColumnLayout.TryGetStoredWidth(resizedSecond, out var secondWidth));
        Assert.Equal(0.25d, firstWidth, 10);
        Assert.Equal(0.75d, secondWidth, 10);
        Assert.Equal(new[] { 0.25d, 0.75d }, ColumnLayout.ResolveWidths(list));
        Assert.Equal(originalSelection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal(new[] { 0.5d, 0.5d }, ColumnLayout.ResolveWidths(state.Document.Root.Children[1]));
        Assert.False(state.Document.Root.Children[1].Children[0].Attributes.ContainsKey(AttributeKeys.ColumnWidth));
        Assert.False(state.Document.Root.Children[1].Children[1].Attributes.ContainsKey(AttributeKeys.ColumnWidth));
        Assert.Equal(originalSelection, state.Selection);
        Assert.False(state.CanUndo);

        Assert.True(state.Redo());
        Assert.Equal(new[] { 0.25d, 0.75d }, ColumnLayout.ResolveWidths(state.Document.Root.Children[1]));
        Assert.Equal(originalSelection, state.Selection);
        Assert.False(state.CanRedo);
    }

    [Fact]
    public void ResizeColumnsNormalizesThreeColumnsAndTreatsProportionalInputAsNoOp()
    {
        var state = StateWithColumns(3);
        var originalDocument = state.Document;

        Assert.True(BlockCommands.ResizeColumns(state, new NodePath(1), [1d, 2d, 3d]));
        var list = state.Document.Root.Children[1];
        Assert.Equal(1d / 6d, ColumnLayout.ResolveWidths(list)[0], 10);
        Assert.Equal(1d / 3d, ColumnLayout.ResolveWidths(list)[1], 10);
        Assert.Equal(0.5d, ColumnLayout.ResolveWidths(list)[2], 10);
        Assert.Equal(1, state.History.UndoCount);
        var resizedDocument = state.Document;

        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(1), [2d, 4d, 6d]));
        Assert.Same(resizedDocument, state.Document);
        Assert.Equal(1, state.History.UndoCount);
        Assert.NotSame(originalDocument, state.Document);
    }

    [Fact]
    public void ResizeColumnsEqualSharesOnDefaultColumnsIsNoOpWithoutStoringAttributes()
    {
        var state = StateWithColumns();
        var originalDocument = state.Document;

        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(1), [1d, 1d]));
        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(1), [0.5d, 0.5d]));

        Assert.Same(originalDocument, state.Document);
        Assert.Equal(0, state.History.UndoCount);
        Assert.All(
            state.Document.Root.Children[1].Children,
            column => Assert.False(column.Attributes.ContainsKey(AttributeKeys.ColumnWidth)));
    }

    [Fact]
    public void ResizeColumnsExplicitEqualWidthsAreNoOpAndKeepStoredAttributes()
    {
        var explicitEqual = Attrs((AttributeKeys.ColumnWidth, AttributeValue.From(0.5d)));
        var state = StateWithColumns(columnAttributes: explicitEqual);
        var originalDocument = state.Document;

        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(1), [1d, 1d]));

        Assert.Same(originalDocument, state.Document);
        Assert.Equal(0, state.History.UndoCount);
        Assert.All(
            state.Document.Root.Children[1].Children,
            column => Assert.True(column.Attributes.ContainsKey(AttributeKeys.ColumnWidth)));
    }

    [Fact]
    public void ResizeColumnsRejectsInvalidPathsShapesAndWidthsWithoutHistory()
    {
        var state = StateWithColumns();
        var originalDocument = state.Document;
        var originalSelection = state.Selection;

        Assert.False(BlockCommands.ResizeColumns(state, NodePath.Root, [0.25d, 0.75d]));
        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(99), [0.25d, 0.75d]));
        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(0), [0.25d, 0.75d]));
        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(1, 0), [0.25d, 0.75d]));
        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(1), []));
        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(1), [1d]));
        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(1), [1d, 2d, 3d]));
        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(1), [0d, 1d]));
        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(1), [-1d, 2d]));
        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(1), [double.NaN, 1d]));
        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(1), [1d, double.PositiveInfinity]));
        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(1), [1d, double.NegativeInfinity]));

        Assert.Same(originalDocument, state.Document);
        Assert.Equal(originalSelection, state.Selection);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Throws<ArgumentNullException>(() => BlockCommands.ResizeColumns(state, new NodePath(1), null!));
        Assert.Throws<ArgumentNullException>(() => BlockCommands.ResizeColumns(null!, new NodePath(1), [1d, 1d]));
    }

    [Fact]
    public void ResizeColumnsRejectsColumnListsWithFewerThanTwoOrNonColumnChildren()
    {
        var single = Page(ColumnList("single", Column("only")));
        var singleState = new EditorState(single, DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)));
        Assert.False(BlockCommands.ResizeColumns(singleState, new NodePath(0), [1d]));
        Assert.Equal(0, singleState.History.UndoCount);

        var mixed = Page(ColumnList(
            "mixed",
            Column("col"),
            new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("not a column"))));
        var mixedState = new EditorState(mixed, DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)));
        Assert.False(BlockCommands.ResizeColumns(mixedState, new NodePath(0), [0.5d, 0.5d]));
        Assert.Equal(0, mixedState.History.UndoCount);
    }

    [Fact]
    public void ResizeColumnsReplacesMalformedStoredWidthsWhenLayoutChanges()
    {
        var columns = new[]
        {
            Column("col-0", Attrs((AttributeKeys.ColumnWidth, AttributeValue.From("bad")))),
            Column("col-1", Attrs((AttributeKeys.ColumnWidth, AttributeValue.From(-1)))),
        };
        var state = new EditorState(
            Page(ColumnList("list", columns)),
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)));

        Assert.Equal(new[] { 0.5d, 0.5d }, ColumnLayout.ResolveWidths(state.Document.Root.Children[0]));
        Assert.True(BlockCommands.ResizeColumns(state, new NodePath(0), [1d, 3d]));

        var list = state.Document.Root.Children[0];
        Assert.True(ColumnLayout.TryGetStoredWidth(list.Children[0], out var first));
        Assert.True(ColumnLayout.TryGetStoredWidth(list.Children[1], out var second));
        Assert.Equal(0.25d, first, 10);
        Assert.Equal(0.75d, second, 10);

        var partialColumns = new[]
        {
            Column("p-0", Attrs((AttributeKeys.ColumnWidth, AttributeValue.From(2d)))),
            Column("p-1"),
        };
        var partialState = new EditorState(
            Page(ColumnList("partial", partialColumns)),
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)));
        Assert.True(BlockCommands.ResizeColumns(partialState, new NodePath(0), [1d, 3d]));
        Assert.Equal(new[] { 0.25d, 0.75d }, ColumnLayout.ResolveWidths(partialState.Document.Root.Children[0]));
        Assert.Equal(1, partialState.History.UndoCount);
    }
}
