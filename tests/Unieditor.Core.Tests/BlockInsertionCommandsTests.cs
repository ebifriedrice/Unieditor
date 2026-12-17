using Unieditor.Core.Blocks;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class BlockInsertionCommandsTests
{
    private static AttributeValue? JNode(object? value)
    {
        return value switch
        {
            null => null,
            AttributeValue node => node,
            bool boolean => AttributeValue.From(boolean),
            string text => AttributeValue.From(text),
            int number => AttributeValue.From(number),
            _ => throw new ArgumentException("Unsupported test attribute value."),
        };
    }

    private static Attributes Attrs(params (string Key, object? Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, AttributeValue?>>();
        foreach (var (key, value) in pairs)
        {
            entries.Add(new KeyValuePair<string, AttributeValue?>(key, JNode(value)));
        }

        return Attributes.From(entries, includeNulls: true);
    }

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
        return new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(path, offset)));
    }

    [Fact]
    public void InsertBlockAfterCreatesFreshSiblingWithAttributesDeltaAndCaret()
    {
        var anchorId = "anchor-id";
        var secondId = "second-id";
        var state = StateAt(Page(Paragraph("one", anchorId), Paragraph("two", secondId)), new NodePath(0), 1);
        var attrs = Attrs((AttributeKeys.Language, "csharp"));

        var path = BlockCommands.InsertBlockAfter(
            state,
            new NodePath(0),
            BlockTypes.Code,
            attrs,
            TextDelta.FromPlainText("x\ny"));

        Assert.Equal(new NodePath(1), path);
        var root = state.Document.Root;
        Assert.Equal(3, root.Children.Count);
        Assert.Equal(anchorId, root.Children[0].Id);
        Assert.Equal(secondId, root.Children[2].Id);
        var inserted = root.Children[1];
        Assert.Equal(BlockTypes.Code, inserted.Type);
        Assert.NotEqual(anchorId, inserted.Id);
        Assert.NotEqual(secondId, inserted.Id);
        Assert.Equal("x\ny", inserted.Delta!.PlainText);
        Assert.Equal("csharp", inserted.Attributes.GetString(AttributeKeys.Language));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(state.Undo());
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.True(state.Redo());
        Assert.Equal(BlockTypes.Code, state.Document.Root.Children[1].Type);
    }

    [Fact]
    public void InsertBlockAfterNonTextAppendsParagraphWhenNoTextBlockFollows()
    {
        var state = StateAt(Page(Paragraph("only")), new NodePath(0), 2);

        var path = BlockCommands.InsertBlockAfter(state, new NodePath(0), BlockTypes.Divider);

        Assert.Equal(new NodePath(1), path);
        var root = state.Document.Root;
        Assert.Equal(3, root.Children.Count);
        Assert.Equal(BlockTypes.Divider, root.Children[1].Type);
        Assert.Null(root.Children[1].Delta);
        Assert.Equal(BlockTypes.Paragraph, root.Children[2].Type);
        Assert.Equal(TextDelta.Empty, root.Children[2].Delta);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            state.Selection);
    }

    [Fact]
    public void InsertBlockAfterRejectsRootMissingAnchorAndEmptyType()
    {
        var state = StateAt(Page(Paragraph("one")), new NodePath(0), 0);
        var document = state.Document;

        Assert.Null(BlockCommands.InsertBlockAfter(state, NodePath.Root, BlockTypes.Paragraph));
        Assert.Null(BlockCommands.InsertBlockAfter(state, new NodePath(4), BlockTypes.Paragraph));
        Assert.Throws<ArgumentException>(() =>
            BlockCommands.InsertBlockAfter(state, new NodePath(0), " "));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void InsertBlockBeforeCreatesSiblingAboveAnchorWithCaretAndSingleUndo()
    {
        var anchorId = "anchor-id";
        var secondId = "second-id";
        var state = StateAt(Page(Paragraph("one", anchorId), Paragraph("two", secondId)), new NodePath(1), 2);

        var path = BlockCommands.InsertBlockBefore(state, new NodePath(1), BlockTypes.Paragraph);

        Assert.Equal(new NodePath(1), path);
        var root = state.Document.Root;
        Assert.Equal(3, root.Children.Count);
        Assert.Equal(anchorId, root.Children[0].Id);
        Assert.Equal("one", root.Children[0].Delta!.PlainText);
        var inserted = root.Children[1];
        Assert.Equal(BlockTypes.Paragraph, inserted.Type);
        Assert.Equal("", inserted.Delta!.PlainText);
        Assert.NotEqual(anchorId, inserted.Id);
        Assert.NotEqual(secondId, inserted.Id);
        Assert.Equal(secondId, root.Children[2].Id);
        Assert.Equal("two", root.Children[2].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal(anchorId, state.Document.Root.Children[0].Id);
        Assert.Equal(secondId, state.Document.Root.Children[1].Id);
        Assert.True(state.Redo());
        Assert.Equal(3, state.Document.Root.Children.Count);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[1].Type);
    }

    [Fact]
    public void InsertBlockBeforeNestedColumnAnchorKeepsSameColumnParent()
    {
        var first = Paragraph("first", "first-id");
        var anchor = Paragraph("anchor", "anchor-id");
        var column = new Node(BlockTypes.Column, children: [first, anchor]);
        var columnList = new Node(BlockTypes.ColumnList, children: [column]);
        var state = StateAt(Page(columnList), new NodePath(0, 0, 1), 3);

        var path = BlockCommands.InsertBlockBefore(state, new NodePath(0, 0, 1), BlockTypes.Paragraph);

        Assert.Equal(new NodePath(0, 0, 1), path);
        var root = state.Document.Root;
        var list = Assert.Single(root.Children);
        Assert.Equal(BlockTypes.ColumnList, list.Type);
        var columnAfter = Assert.Single(list.Children);
        Assert.Equal(3, columnAfter.Children.Count);
        Assert.Equal("first-id", columnAfter.Children[0].Id);
        Assert.Equal("", columnAfter.Children[1].Delta!.PlainText);
        Assert.Equal("anchor-id", columnAfter.Children[2].Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 1), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void InsertBlockBeforeRejectsRootMissingAnchorAndEmptyTypeWithoutHistory()
    {
        var state = StateAt(Page(Paragraph("one")), new NodePath(0), 0);
        var document = state.Document;

        Assert.Null(BlockCommands.InsertBlockBefore(state, NodePath.Root, BlockTypes.Paragraph));
        Assert.Null(BlockCommands.InsertBlockBefore(state, new NodePath(4), BlockTypes.Paragraph));
        Assert.Throws<ArgumentException>(() =>
            BlockCommands.InsertBlockBefore(state, new NodePath(0), " "));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void InsertBlockAtSelectionReplacesEmptyParagraphOrInsertsAfterContent()
    {
        var blankState = StateAt(Page(Paragraph()), new NodePath(0), 0);
        var attrs = Attrs((AttributeKeys.Language, "python"));

        var blankPath = BlockCommands.InsertBlockAtSelection(blankState, BlockTypes.Code, attrs);

        Assert.Equal(new NodePath(0), blankPath);
        var code = Assert.Single(blankState.Document.Root.Children);
        Assert.Equal(BlockTypes.Code, code.Type);
        Assert.Same(TextDelta.Empty, code.Delta);
        Assert.Equal("python", code.Attributes.GetString(AttributeKeys.Language));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            blankState.Selection);

        var contentState = StateAt(Page(Paragraph("hello")), new NodePath(0), 2);
        var calloutAttrs = Attrs((AttributeKeys.Icon, "🔥"));

        var contentPath = BlockCommands.InsertBlockAtSelection(
            contentState,
            BlockTypes.Callout,
            calloutAttrs,
            TextDelta.FromPlainText("note"));

        Assert.Equal(new NodePath(1), contentPath);
        var root = contentState.Document.Root;
        Assert.Equal(2, root.Children.Count);
        Assert.Equal(BlockTypes.Callout, root.Children[1].Type);
        Assert.Equal("note", root.Children[1].Delta!.PlainText);
        Assert.Equal("🔥", root.Children[1].Attributes.GetString(AttributeKeys.Icon));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            contentState.Selection);
    }

    [Fact]
    public void InsertBlockAtSelectionNonTextEnsuresFollowingEmptyParagraph()
    {
        var state = StateAt(Page(Paragraph("hello")), new NodePath(0), 2);

        var path = BlockCommands.InsertBlockAtSelection(state, BlockTypes.Divider);

        Assert.Equal(new NodePath(1), path);
        var root = state.Document.Root;
        Assert.Equal(3, root.Children.Count);
        Assert.Equal(BlockTypes.Divider, root.Children[1].Type);
        Assert.Equal(BlockTypes.Paragraph, root.Children[2].Type);
        Assert.Equal(TextDelta.Empty, root.Children[2].Delta);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            state.Selection);

        var existingId = "existing-empty";
        var reusingState = StateAt(
            Page(Paragraph("hello"), new Node(BlockTypes.Paragraph, delta: TextDelta.Empty, id: existingId)),
            new NodePath(0),
            0);

        Assert.Equal(new NodePath(1), BlockCommands.InsertBlockAtSelection(reusingState, BlockTypes.Divider));
        Assert.Equal(3, reusingState.Document.Root.Children.Count);
        Assert.Equal(existingId, reusingState.Document.Root.Children[2].Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            reusingState.Selection);

        var noSelection = new EditorState(Page(Paragraph("hello")));
        Assert.Null(BlockCommands.InsertBlockAtSelection(noSelection, BlockTypes.Code));
    }

    [Fact]
    public void InsertColumnsCreatesNestedColumnsAndSelectsFirstCellParagraph()
    {
        var state = StateAt(Page(Paragraph()), new NodePath(0), 0);

        var path = BlockCommands.InsertColumns(state, 3);

        Assert.Equal(new NodePath(0), path);
        var columnList = Assert.Single(state.Document.Root.Children);
        Assert.Equal(BlockTypes.ColumnList, columnList.Type);
        Assert.Null(columnList.Delta);
        Assert.Equal(3, columnList.Children.Count);
        Assert.All(columnList.Children, column =>
        {
            Assert.Equal(BlockTypes.Column, column.Type);
            Assert.Null(column.Delta);
            var cell = Assert.Single(column.Children);
            Assert.Equal(BlockTypes.Paragraph, cell.Type);
            Assert.Equal(TextDelta.Empty, cell.Delta);
        });
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)),
            state.Selection);

        var contentState = StateAt(Page(Paragraph("hello")), new NodePath(0), 5);
        Assert.Equal(new NodePath(1), BlockCommands.InsertColumns(contentState));
        var root = contentState.Document.Root;
        Assert.Equal(2, root.Children.Count);
        Assert.Equal(BlockTypes.ColumnList, root.Children[1].Type);
        Assert.Equal(2, root.Children[1].Children.Count);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 0)),
            contentState.Selection);
        Assert.Equal(HistoryKind.Structural, contentState.History.UndoEntries[^1].Kind);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(6)]
    public void InsertColumnsRejectsCountsOutsideTwoToFive(int count)
    {
        var state = StateAt(Page(Paragraph()), new NodePath(0), 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => BlockCommands.InsertColumns(state, count));
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void SetBlockAttributesPatchesReplacesAndPreservesNodeContent()
    {
        var child = Paragraph("child", "child-id");
        var original = new Node(
            BlockTypes.Callout,
            Attrs((AttributeKeys.Align, "center"), (AttributeKeys.Icon, "💡")),
            TextDelta.FromPlainText("text"),
            children: [child],
            id: "callout-id");
        var state = StateAt(Page(original), new NodePath(0), 2);

        Assert.True(BlockCommands.SetBlockAttributes(
            state,
            new NodePath(0),
            Attrs((AttributeKeys.BackgroundColor, "#FFF3C4"))));
        var updated = state.Document.Root.Children[0];
        Assert.Equal("callout-id", updated.Id);
        Assert.Equal("text", updated.Delta!.PlainText);
        Assert.Equal("child-id", Assert.Single(updated.Children).Id);
        Assert.Equal("center", updated.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("💡", updated.Attributes.GetString(AttributeKeys.Icon));
        Assert.Equal("#FFF3C4", updated.Attributes.GetString(AttributeKeys.BackgroundColor));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            state.Selection);

        Assert.True(BlockCommands.SetBlockAttributes(
            state,
            new NodePath(0),
            Attrs((AttributeKeys.Icon, null))));
        Assert.False(state.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.Icon));

        Assert.True(BlockCommands.SetBlockAttributes(
            state,
            new NodePath(0),
            Attrs((AttributeKeys.Language, "csharp")),
            replace: true));
        var replaced = state.Document.Root.Children[0];
        Assert.Equal("csharp", replaced.Attributes.GetString(AttributeKeys.Language));
        Assert.False(replaced.Attributes.ContainsKey(AttributeKeys.Align));
        Assert.False(replaced.Attributes.ContainsKey(AttributeKeys.BackgroundColor));
        Assert.Equal("text", replaced.Delta!.PlainText);
        Assert.Equal("child-id", Assert.Single(replaced.Children).Id);

        var historyCount = state.History.UndoCount;
        Assert.False(BlockCommands.SetBlockAttributes(
            state,
            new NodePath(0),
            Attrs((AttributeKeys.Language, "csharp")),
            replace: true));
        Assert.Equal(historyCount, state.History.UndoCount);
        Assert.False(BlockCommands.SetBlockAttributes(state, NodePath.Root, Attrs(("x", 1))));
        Assert.False(BlockCommands.SetBlockAttributes(state, new NodePath(9), Attrs(("x", 1))));

        Assert.True(state.Undo());
        Assert.Equal("callout-id", state.Document.Root.Children[0].Id);
        Assert.False(state.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.Language));
    }
}
