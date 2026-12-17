using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class FormattingAlignmentCommandsTests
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

        return Attributes.From(entries);
    }

    private static Node TextBlock(
        string type = BlockTypes.Paragraph,
        string text = "",
        Attributes? attributes = null)
    {
        return new Node(type, attributes: attributes, delta: TextDelta.FromPlainText(text));
    }

    private static Document Blocks(params Node[] blocks)
    {
        return new Document(new Node(BlockTypes.Page, children: blocks));
    }

    private static EditorState Collapsed(Document document, NodePath path, int offset)
    {
        return new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, offset)));
    }

    private static EditorState Ranged(
        Document document,
        NodePath startPath,
        int startOffset,
        NodePath endPath,
        int endOffset)
    {
        return new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(startPath, startOffset),
                new DocumentPosition(endPath, endOffset)));
    }

    [Fact]
    public void SetAlignmentOnRangeUpdatesIntersectingTextBlocksPreservingAttributesAndSelection()
    {
        var document = Blocks(
            TextBlock(BlockTypes.Paragraph, "ab", Attrs((AttributeKeys.Align, "right"), ("custom", "keep"))),
            new Node(BlockTypes.Divider),
            TextBlock(
                BlockTypes.Heading,
                "cd",
                Attrs(
                    (AttributeKeys.Level, 2),
                    (AttributeKeys.TextDirection, "rtl"),
                    ("custom", "heading"))),
            TextBlock(BlockTypes.Paragraph, "ef", Attrs((AttributeKeys.Align, "right"))));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(2), 1));
        var state = new EditorState(document, selection);
        Assert.Null(FormattingCommands.GetAlignment(state));

        Assert.True(FormattingCommands.SetAlignment(state, "  CENTER  "));

        var first = state.Document.GetNode(new NodePath(0));
        Assert.Equal("center", first.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("keep", first.Attributes.GetString("custom"));
        var divider = state.Document.GetNode(new NodePath(1));
        Assert.Equal(BlockTypes.Divider, divider.Type);
        Assert.True(divider.Attributes.IsEmpty);
        var heading = state.Document.GetNode(new NodePath(2));
        Assert.Equal("center", heading.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal(2, heading.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal("rtl", heading.Attributes.GetString(AttributeKeys.TextDirection));
        Assert.Equal("heading", heading.Attributes.GetString("custom"));
        var untouched = state.Document.GetNode(new NodePath(3));
        Assert.Equal("right", untouched.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal(selection, state.Selection);
        Assert.Equal("center", FormattingCommands.GetAlignment(state));
        Assert.True(FormattingCommands.IsAlignmentActive(state, "center"));
        Assert.True(FormattingCommands.IsAlignmentActive(state, "CENTER"));
        Assert.False(FormattingCommands.IsAlignmentActive(state, "right"));
        Assert.False(FormattingCommands.IsAlignmentActive(state, "left"));
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        var formattedDocument = state.Document;
        Assert.False(FormattingCommands.SetAlignment(state, "center"));
        Assert.False(FormattingCommands.SetAlignment(state, "CENTER"));
        Assert.Same(formattedDocument, state.Document);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Same(document, state.Document);
        Assert.Null(FormattingCommands.GetAlignment(state));
        Assert.True(state.Redo());
        Assert.Equal("center", state.Document.GetNode(new NodePath(0)).Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("center", state.Document.GetNode(new NodePath(2)).Attributes.GetString(AttributeKeys.Align));
        Assert.Equal(selection, state.Selection);
    }

    [Fact]
    public void SetAlignmentDefaultValuesRemoveAttributeAndPreserveOtherAttributes()
    {
        var document = Blocks(
            TextBlock(BlockTypes.Paragraph, "ab", Attrs((AttributeKeys.Align, "center"), ("custom", "keep"))),
            TextBlock(BlockTypes.Paragraph, "cd", Attrs((AttributeKeys.Align, "left"), ("keep", "k"))));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 0),
            new DocumentPosition(new NodePath(1), 2));
        var state = new EditorState(document, selection);

        Assert.True(FormattingCommands.SetAlignment(state, "LEFT"));

        var first = state.Document.GetNode(new NodePath(0));
        Assert.False(first.Attributes.ContainsKey(AttributeKeys.Align));
        Assert.Equal("keep", first.Attributes.GetString("custom"));
        var second = state.Document.GetNode(new NodePath(1));
        Assert.False(second.Attributes.ContainsKey(AttributeKeys.Align));
        Assert.Equal("k", second.Attributes.GetString("keep"));
        Assert.Equal(selection, state.Selection);
        Assert.Null(FormattingCommands.GetAlignment(state));
        Assert.True(FormattingCommands.IsAlignmentActive(state, "left"));
        Assert.True(FormattingCommands.IsAlignmentActive(state, "LEFT"));
        Assert.Equal(1, state.History.UndoCount);
        Assert.False(FormattingCommands.SetAlignment(state, "left"));
        Assert.False(FormattingCommands.SetAlignment(state, null));
        Assert.Equal(1, state.History.UndoCount);

        foreach (var removal in new string?[] { null, string.Empty, "   " })
        {
            var removalDocument = Blocks(
                TextBlock(BlockTypes.Paragraph, "ab", Attrs((AttributeKeys.Align, "center"), ("keep", "k"))));
            var removalState = Ranged(removalDocument, new NodePath(0), 0, new NodePath(0), 2);
            Assert.True(FormattingCommands.SetAlignment(removalState, removal));
            var attributes = removalState.Document.GetNode(new NodePath(0)).Attributes;
            Assert.False(attributes.ContainsKey(AttributeKeys.Align));
            Assert.Equal("k", attributes.GetString("keep"));
            Assert.Equal(1, removalState.History.UndoCount);
            Assert.False(FormattingCommands.SetAlignment(removalState, removal));
            Assert.Equal(1, removalState.History.UndoCount);
        }
    }

    [Fact]
    public void SetAlignmentAtCaretUpdatesOnlyCaretBlockAndRejectsInvalidValuesWithoutHistory()
    {
        var document = Blocks(
            TextBlock(BlockTypes.Paragraph, "ab", Attrs(("custom", "u"))),
            TextBlock(BlockTypes.Paragraph, "cd", Attrs((AttributeKeys.Align, "center"), ("keep", "k"))));
        var state = Collapsed(document, new NodePath(0), 1);

        Assert.True(FormattingCommands.SetAlignment(state, "RIGHT"));

        var caretBlock = state.Document.GetNode(new NodePath(0));
        Assert.Equal("right", caretBlock.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("u", caretBlock.Attributes.GetString("custom"));
        var otherBlock = state.Document.GetNode(new NodePath(1));
        Assert.Equal("center", otherBlock.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("k", otherBlock.Attributes.GetString("keep"));
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)), state.Selection);
        Assert.Equal("right", FormattingCommands.GetAlignment(state));
        Assert.True(FormattingCommands.IsAlignmentActive(state, "right"));
        Assert.Equal(1, state.History.UndoCount);

        var afterRight = state.Document;
        foreach (var invalid in new[] { "justify", "start", "centre", "middle", "ltr" })
        {
            Assert.False(FormattingCommands.SetAlignment(state, invalid));
            Assert.Same(afterRight, state.Document);
            Assert.Equal(1, state.History.UndoCount);
        }

        var noSelection = new EditorState(document, selection: null);
        Assert.False(FormattingCommands.SetAlignment(noSelection, "center"));
        Assert.Same(document, noSelection.Document);
        Assert.Equal(0, noSelection.History.UndoCount);
        Assert.Null(FormattingCommands.GetAlignment(noSelection));
        Assert.False(FormattingCommands.IsAlignmentActive(noSelection, "left"));

        var emptyDocument = Blocks(new Node(BlockTypes.Paragraph, delta: TextDelta.Empty));
        var emptyState = Collapsed(emptyDocument, new NodePath(0), 0);
        Assert.Null(FormattingCommands.GetAlignment(emptyState));
        Assert.True(FormattingCommands.SetAlignment(emptyState, "center"));
        Assert.Equal(
            "center",
            emptyState.Document.GetNode(new NodePath(0)).Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("center", FormattingCommands.GetAlignment(emptyState));
        Assert.Equal(1, emptyState.History.UndoCount);
    }

    [Fact]
    public void SetAlignmentRangeCoveringEmptyTextBlocksUpdatesThemTogether()
    {
        var document = Blocks(
            new Node(BlockTypes.Paragraph, delta: TextDelta.Empty),
            new Node(BlockTypes.Divider),
            new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("ab")));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 0),
            new DocumentPosition(new NodePath(2), 0));
        var state = new EditorState(document, selection);

        Assert.True(FormattingCommands.SetAlignment(state, "center"));

        Assert.Equal(
            "center",
            state.Document.GetNode(new NodePath(0)).Attributes.GetString(AttributeKeys.Align));
        Assert.True(state.Document.GetNode(new NodePath(1)).Attributes.IsEmpty);
        Assert.Equal(
            "center",
            state.Document.GetNode(new NodePath(2)).Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("center", FormattingCommands.GetAlignment(state));
        Assert.True(FormattingCommands.IsAlignmentActive(state, "center"));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void GetAlignmentReportsCommonDefaultMixedCollapsedAndMissingSelections()
    {
        var document = Blocks(
            TextBlock(BlockTypes.Paragraph, "ab", Attrs((AttributeKeys.Align, "center"))),
            TextBlock(BlockTypes.Paragraph, "cd", Attrs((AttributeKeys.Align, " Center "), ("keep", "k"))),
            TextBlock(BlockTypes.Paragraph, "ef", Attrs((AttributeKeys.Align, "left"))),
            TextBlock(BlockTypes.Paragraph, "gh", null),
            TextBlock(BlockTypes.Paragraph, "ij", Attrs((AttributeKeys.Align, "right"))));
        var path0 = new NodePath(0);
        var path1 = new NodePath(1);
        var path2 = new NodePath(2);
        var path3 = new NodePath(3);
        var path4 = new NodePath(4);

        Assert.Equal("center", FormattingCommands.GetAlignment(Ranged(document, path0, 0, path1, 2)));
        Assert.Null(FormattingCommands.GetAlignment(Ranged(document, path1, 0, path2, 2)));
        Assert.Null(FormattingCommands.GetAlignment(Ranged(document, path2, 0, path3, 2)));
        Assert.Null(FormattingCommands.GetAlignment(Ranged(document, path3, 0, path4, 2)));
        Assert.Equal("right", FormattingCommands.GetAlignment(Ranged(document, path4, 0, path4, 2)));
        Assert.Null(FormattingCommands.GetAlignment(Ranged(document, path0, 0, path4, 2)));

        Assert.Equal("center", FormattingCommands.GetAlignment(Collapsed(document, path0, 1)));
        Assert.Null(FormattingCommands.GetAlignment(Collapsed(document, path2, 1)));
        Assert.Null(FormattingCommands.GetAlignment(Collapsed(document, path3, 0)));
        Assert.Equal("right", FormattingCommands.GetAlignment(Collapsed(document, path4, 1)));
        Assert.Null(FormattingCommands.GetAlignment(new EditorState(document, selection: null)));
    }

    [Fact]
    public void IsAlignmentActiveChecksEveryBlockAndNormalizesDefaultAndCase()
    {
        var document = Blocks(
            TextBlock(BlockTypes.Paragraph, "ab", null),
            TextBlock(BlockTypes.Paragraph, "cd", Attrs((AttributeKeys.Align, "left"))),
            TextBlock(BlockTypes.Paragraph, "ef", Attrs((AttributeKeys.Align, "center"))),
            TextBlock(BlockTypes.Paragraph, "gh", Attrs((AttributeKeys.Align, "right"))));
        var path0 = new NodePath(0);
        var path1 = new NodePath(1);
        var path2 = new NodePath(2);
        var path3 = new NodePath(3);

        var defaults = Ranged(document, path0, 0, path1, 2);
        Assert.True(FormattingCommands.IsAlignmentActive(defaults, "left"));
        Assert.True(FormattingCommands.IsAlignmentActive(defaults, "LEFT"));
        Assert.True(FormattingCommands.IsAlignmentActive(defaults, "  "));
        Assert.False(FormattingCommands.IsAlignmentActive(defaults, "center"));
        Assert.False(FormattingCommands.IsAlignmentActive(defaults, "right"));

        Assert.True(FormattingCommands.IsAlignmentActive(Collapsed(document, path1, 1), "left"));
        Assert.True(FormattingCommands.IsAlignmentActive(Collapsed(document, path2, 1), "center"));
        Assert.True(FormattingCommands.IsAlignmentActive(Collapsed(document, path2, 1), "CENTER"));
        Assert.False(FormattingCommands.IsAlignmentActive(Collapsed(document, path2, 1), "left"));
        Assert.False(FormattingCommands.IsAlignmentActive(Collapsed(document, path2, 1), "right"));
        Assert.True(FormattingCommands.IsAlignmentActive(Collapsed(document, path3, 1), "right"));
        Assert.False(FormattingCommands.IsAlignmentActive(Collapsed(document, path3, 1), "center"));

        var mixed = Ranged(document, path1, 0, path2, 2);
        Assert.False(FormattingCommands.IsAlignmentActive(mixed, "left"));
        Assert.False(FormattingCommands.IsAlignmentActive(mixed, "center"));
        Assert.False(FormattingCommands.IsAlignmentActive(mixed, "right"));

        var mixedExplicit = Ranged(document, path2, 0, path3, 2);
        Assert.False(FormattingCommands.IsAlignmentActive(mixedExplicit, "center"));
        Assert.False(FormattingCommands.IsAlignmentActive(mixedExplicit, "right"));
        Assert.False(FormattingCommands.IsAlignmentActive(mixedExplicit, "left"));

        Assert.False(FormattingCommands.IsAlignmentActive(Collapsed(document, path2, 1), "justify"));
        Assert.False(FormattingCommands.IsAlignmentActive(Collapsed(document, path2, 1), "middle"));
        Assert.False(FormattingCommands.IsAlignmentActive(new EditorState(document, selection: null), "left"));
    }
}
