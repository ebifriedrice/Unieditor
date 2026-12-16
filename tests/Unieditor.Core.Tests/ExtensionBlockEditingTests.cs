using System.Text.Json.Nodes;
using Unieditor.Core.Blocks;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ExtensionBlockEditingTests
{
    private static Attributes Attrs(params (string Key, object? Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, JsonNode?>>();
        foreach (var (key, value) in pairs)
        {
            JsonNode? node = value switch
            {
                null => null,
                bool boolean => JsonValue.Create(boolean),
                string text => JsonValue.Create(text),
                int number => JsonValue.Create(number),
                _ => throw new ArgumentException("Unsupported test attribute value."),
            };
            entries.Add(new KeyValuePair<string, JsonNode?>(key, node));
        }

        return Attributes.From(entries, includeNulls: true);
    }

    private static Node TextBlock(
        string type,
        string text,
        Attributes? attributes = null,
        IEnumerable<Node>? children = null)
    {
        return new Node(type, attributes, TextDelta.FromPlainText(text), children);
    }

    private static Node Paragraph(string text)
    {
        return TextBlock(BlockTypes.Paragraph, text);
    }

    private static Document Page(params Node[] children)
    {
        return new Document(new Node(BlockTypes.Page, children: children));
    }

    private static EditorState StateAt(Document document, NodePath path, int offset)
    {
        return new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(path, offset)));
    }

    private static Node ColumnList(params Node[] columns)
    {
        return new Node(BlockTypes.ColumnList, children: columns);
    }

    private static Node Column(params Node[] children)
    {
        return new Node(BlockTypes.Column, children: children);
    }

    [Fact]
    public void EnterInCodeBlockInsertsNewlineWithinSameBlock()
    {
        var state = StateAt(Page(TextBlock(BlockTypes.Code, "ab")), new NodePath(0), 1);

        Assert.True(TextEditingCommands.InsertNewline(state));

        var block = Assert.Single(state.Document.Root.Children);
        Assert.Equal(BlockTypes.Code, block.Type);
        Assert.Equal("a\nb", block.Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            state.Selection);
        Assert.Equal(HistoryKind.Typing, state.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void EnterInCalloutSplitsIntoParagraphAndStripsCalloutAttributes()
    {
        var attributes = Attrs(
            (AttributeKeys.Icon, "🔥"),
            (AttributeKeys.BackgroundColor, "#FDE68A"),
            (AttributeKeys.Align, "center"));
        var state = StateAt(
            Page(TextBlock(BlockTypes.Callout, "Hello", attributes)),
            new NodePath(0),
            2);

        Assert.True(TextEditingCommands.InsertNewline(state));

        var root = state.Document.Root;
        Assert.Equal(2, root.Children.Count);
        var left = root.Children[0];
        Assert.Equal(BlockTypes.Callout, left.Type);
        Assert.Equal("He", left.Delta!.PlainText);
        Assert.Equal("🔥", left.Attributes.GetString(AttributeKeys.Icon));
        Assert.Equal("#FDE68A", left.Attributes.GetString(AttributeKeys.BackgroundColor));

        var right = root.Children[1];
        Assert.Equal(BlockTypes.Paragraph, right.Type);
        Assert.Equal("llo", right.Delta!.PlainText);
        Assert.False(right.Attributes.ContainsKey(AttributeKeys.Icon));
        Assert.False(right.Attributes.ContainsKey(AttributeKeys.BackgroundColor));
        Assert.Equal("center", right.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(state.Undo());
        Assert.Equal(BlockTypes.Callout, Assert.Single(state.Document.Root.Children).Type);
        Assert.True(state.Redo());
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[1].Type);
    }

    [Fact]
    public void EnterOnEmptyCalloutFallsBackToParagraphAndStripsCalloutAttributes()
    {
        var attributes = Attrs(
            (AttributeKeys.Icon, "💡"),
            (AttributeKeys.BackgroundColor, "#FFF3C4"),
            (AttributeKeys.Align, "left"));
        var state = StateAt(
            Page(TextBlock(BlockTypes.Callout, string.Empty, attributes)),
            new NodePath(0),
            0);

        Assert.True(TextEditingCommands.InsertNewline(state));

        var block = Assert.Single(state.Document.Root.Children);
        Assert.Equal(BlockTypes.Paragraph, block.Type);
        Assert.Equal(TextDelta.Empty, block.Delta);
        Assert.False(block.Attributes.ContainsKey(AttributeKeys.Icon));
        Assert.False(block.Attributes.ContainsKey(AttributeKeys.BackgroundColor));
        Assert.Equal("left", block.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void BackspaceAtCodeStartInsideColumnDoesNotCrossContainerBoundary()
    {
        var document = Page(
            ColumnList(
                Column(
                    TextBlock(BlockTypes.Code, "let x = 1;"),
                    Paragraph("after"))));
        var state = StateAt(document, new NodePath(0, 0, 0), 0);
        var original = state.Document;

        Assert.False(TextEditingCommands.DeleteBackward(state));

        Assert.Same(original, state.Document);
        Assert.Equal(0, state.History.UndoCount);

        var rootCode = StateAt(Page(TextBlock(BlockTypes.Code, "abc")), new NodePath(0), 0);
        var rootOriginal = rootCode.Document;
        Assert.False(TextEditingCommands.DeleteBackward(rootCode));
        Assert.Same(rootOriginal, rootCode.Document);
    }

    [Fact]
    public void BackspaceInsideColumnMergesOnlyWithinColumn()
    {
        var document = Page(
            ColumnList(
                Column(Paragraph("A"), Paragraph("B"))),
            Paragraph("outside"));
        var state = StateAt(document, new NodePath(0, 0, 1), 0);

        Assert.True(TextEditingCommands.DeleteBackward(state));

        var root = state.Document.Root;
        Assert.Equal(2, root.Children.Count);
        var columnList = root.Children[0];
        Assert.Equal(BlockTypes.ColumnList, columnList.Type);
        var column = Assert.Single(columnList.Children);
        Assert.Equal(BlockTypes.Column, column.Type);
        var merged = Assert.Single(column.Children);
        Assert.Equal("AB", merged.Delta!.PlainText);
        Assert.Equal("outside", root.Children[1].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 1)),
            state.Selection);
    }

    [Fact]
    public void BackspaceAtParagraphAfterColumnListDoesNotUnwrapColumns()
    {
        var document = Page(
            ColumnList(Column(Paragraph("cell"))),
            Paragraph("after"));
        var state = StateAt(document, new NodePath(1), 0);
        var original = state.Document;

        Assert.False(TextEditingCommands.DeleteBackward(state));

        Assert.Same(original, state.Document);
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void EnterIndentAndOutdentInsideColumnStayWithinColumn()
    {
        var document = Page(
            ColumnList(
                Column(Paragraph("one"), Paragraph("two"))));
        var state = StateAt(document, new NodePath(0, 0, 0), 3);

        Assert.True(TextEditingCommands.InsertNewline(state));
        var column = state.Document.Root.Children[0].Children[0];
        Assert.Equal(3, column.Children.Count);
        Assert.Equal(new NodePath(0, 0, 1), state.Selection!.Start.Path);

        var secondState = new EditorState(
            Page(ColumnList(Column(Paragraph("A"), Paragraph("B"), Paragraph("C")))),
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 1), 1)));

        Assert.True(BlockCommands.Indent(secondState));
        var nestedColumn = secondState.Document.Root.Children[0].Children[0];
        Assert.Equal(2, nestedColumn.Children.Count);
        Assert.Equal("A", nestedColumn.Children[0].Delta!.PlainText);
        var nested = Assert.Single(nestedColumn.Children[0].Children);
        Assert.Equal("B", nested.Delta!.PlainText);
        Assert.Equal(new NodePath(0, 0, 0, 0), secondState.Selection!.Start.Path);

        Assert.True(BlockCommands.Outdent(secondState));
        var restoredColumn = secondState.Document.Root.Children[0].Children[0];
        Assert.Equal(3, restoredColumn.Children.Count);
        Assert.Equal("B", restoredColumn.Children[1].Delta!.PlainText);
        Assert.Equal(new NodePath(0, 0, 1), secondState.Selection!.Start.Path);

        var firstChildState = new EditorState(
            Page(ColumnList(Column(Paragraph("only")))),
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 2)));
        Assert.False(BlockCommands.CanOutdent(firstChildState));
        Assert.False(BlockCommands.Outdent(firstChildState));
        Assert.Equal(BlockTypes.Column, firstChildState.Document.Root.Children[0].Children[0].Type);
        Assert.Single(firstChildState.Document.Root.Children[0].Children[0].Children);
    }
}
