using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class FormattingTextDirectionCommandsTests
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
    public void SetTextDirectionOnRangeNormalizesValuesUpdatesOneStepAndPreservesAttributes()
    {
        var document = Blocks(
            TextBlock(BlockTypes.Paragraph, "ab", Attrs((AttributeKeys.Align, "center"), ("custom", "keep"))),
            new Node(BlockTypes.Divider),
            TextBlock(
                BlockTypes.Heading,
                "cd",
                Attrs((AttributeKeys.Level, 2), ("custom", "heading"))),
            TextBlock(BlockTypes.Paragraph, "ef", null));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(2), 1));
        var state = new EditorState(document, selection);
        Assert.Null(FormattingCommands.GetTextDirection(state));

        Assert.True(FormattingCommands.SetTextDirection(state, "  RTL  "));

        var first = state.Document.GetNode(new NodePath(0));
        Assert.Equal("rtl", first.Attributes.GetString(AttributeKeys.TextDirection));
        Assert.Equal("center", first.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("keep", first.Attributes.GetString("custom"));
        var divider = state.Document.GetNode(new NodePath(1));
        Assert.Equal(BlockTypes.Divider, divider.Type);
        Assert.True(divider.Attributes.IsEmpty);
        var heading = state.Document.GetNode(new NodePath(2));
        Assert.Equal("rtl", heading.Attributes.GetString(AttributeKeys.TextDirection));
        Assert.Equal(2, heading.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal("heading", heading.Attributes.GetString("custom"));
        Assert.False(state.Document.GetNode(new NodePath(3)).Attributes.ContainsKey(AttributeKeys.TextDirection));
        Assert.Equal(selection, state.Selection);
        Assert.Equal("rtl", FormattingCommands.GetTextDirection(state));
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        var formattedDocument = state.Document;
        Assert.False(FormattingCommands.SetTextDirection(state, "rtl"));
        Assert.False(FormattingCommands.SetTextDirection(state, "RTL"));
        Assert.Same(formattedDocument, state.Document);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(FormattingCommands.SetTextDirection(state, "AUTO"));
        Assert.Equal("auto", state.Document.GetNode(new NodePath(0)).Attributes.GetString(AttributeKeys.TextDirection));
        Assert.Equal("auto", state.Document.GetNode(new NodePath(2)).Attributes.GetString(AttributeKeys.TextDirection));
        Assert.Equal("auto", FormattingCommands.GetTextDirection(state));
        Assert.Equal(2, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal("rtl", FormattingCommands.GetTextDirection(state));
        Assert.True(state.Undo());
        Assert.Same(document, state.Document);
        Assert.Null(FormattingCommands.GetTextDirection(state));
        Assert.True(state.Redo());
        Assert.Equal("rtl", state.Document.GetNode(new NodePath(2)).Attributes.GetString(AttributeKeys.TextDirection));
        Assert.Equal(selection, state.Selection);
    }

    [Fact]
    public void SetTextDirectionAtCaretUpdatesOnlyCaretBlockIncludingEmptyBlocks()
    {
        var document = Blocks(
            TextBlock(BlockTypes.Paragraph, "ab", Attrs((AttributeKeys.Align, "center"), ("custom", "u"))),
            TextBlock(BlockTypes.Paragraph, "cd", Attrs((AttributeKeys.TextDirection, "rtl"))));
        var state = Collapsed(document, new NodePath(0), 1);

        Assert.True(FormattingCommands.SetTextDirection(state, "LTR"));

        var caretBlock = state.Document.GetNode(new NodePath(0));
        Assert.Equal("ltr", caretBlock.Attributes.GetString(AttributeKeys.TextDirection));
        Assert.Equal("center", caretBlock.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("u", caretBlock.Attributes.GetString("custom"));
        var otherBlock = state.Document.GetNode(new NodePath(1));
        Assert.Equal("rtl", otherBlock.Attributes.GetString(AttributeKeys.TextDirection));
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)), state.Selection);
        Assert.Equal("ltr", FormattingCommands.GetTextDirection(state));
        Assert.Equal(1, state.History.UndoCount);
        Assert.False(FormattingCommands.SetTextDirection(state, "ltr"));
        Assert.Equal(1, state.History.UndoCount);

        var emptyDocument = Blocks(new Node(BlockTypes.Paragraph, delta: TextDelta.Empty));
        var emptyState = Collapsed(emptyDocument, new NodePath(0), 0);
        Assert.Null(FormattingCommands.GetTextDirection(emptyState));
        Assert.True(FormattingCommands.SetTextDirection(emptyState, "AUTO"));
        Assert.Equal(
            "auto",
            emptyState.Document.GetNode(new NodePath(0)).Attributes.GetString(AttributeKeys.TextDirection));
        Assert.Equal("auto", FormattingCommands.GetTextDirection(emptyState));
        Assert.Equal(1, emptyState.History.UndoCount);
    }

    [Fact]
    public void SetTextDirectionRemovesOnNullEmptyAndWhitespaceInput()
    {
        foreach (var removal in new string?[] { null, string.Empty, "   " })
        {
            var document = Blocks(
                TextBlock(
                    BlockTypes.Paragraph,
                    "ab",
                    Attrs((AttributeKeys.TextDirection, "rtl"), ("keep", "k"))),
                TextBlock(
                    BlockTypes.Paragraph,
                    "cd",
                    Attrs((AttributeKeys.TextDirection, "ltr"), ("keep", "j"))));
            var selection = new DocumentSelection(
                new DocumentPosition(new NodePath(0), 0),
                new DocumentPosition(new NodePath(1), 2));
            var state = new EditorState(document, selection);

            Assert.True(FormattingCommands.SetTextDirection(state, removal));

            var first = state.Document.GetNode(new NodePath(0));
            Assert.False(first.Attributes.ContainsKey(AttributeKeys.TextDirection));
            Assert.Equal("k", first.Attributes.GetString("keep"));
            var second = state.Document.GetNode(new NodePath(1));
            Assert.False(second.Attributes.ContainsKey(AttributeKeys.TextDirection));
            Assert.Equal("j", second.Attributes.GetString("keep"));
            Assert.Equal(selection, state.Selection);
            Assert.Null(FormattingCommands.GetTextDirection(state));
            Assert.Equal(1, state.History.UndoCount);
            Assert.False(FormattingCommands.SetTextDirection(state, removal));
            Assert.Equal(1, state.History.UndoCount);

            Assert.True(state.Undo());
            Assert.Equal(
                "rtl",
                state.Document.GetNode(new NodePath(0)).Attributes.GetString(AttributeKeys.TextDirection));
            Assert.Equal(
                "ltr",
                state.Document.GetNode(new NodePath(1)).Attributes.GetString(AttributeKeys.TextDirection));
        }
    }

    [Fact]
    public void SetTextDirectionRejectsInvalidValuesWithoutHistory()
    {
        var document = Blocks(TextBlock(BlockTypes.Paragraph, "ab", null));
        var selection = DocumentSelection.Create(new NodePath(0), 0, 2);
        var state = new EditorState(document, selection);

        foreach (var invalid in new[] { "vertical", "rtl2", "left", "right", "bidi", "rtl ltr" })
        {
            Assert.False(FormattingCommands.SetTextDirection(state, invalid));
            Assert.Same(document, state.Document);
            Assert.Equal(0, state.History.UndoCount);
        }

        var noSelection = new EditorState(document, selection: null);
        Assert.False(FormattingCommands.SetTextDirection(noSelection, "rtl"));
        Assert.Same(document, noSelection.Document);
        Assert.Equal(0, noSelection.History.UndoCount);

        var collapsed = Collapsed(document, new NodePath(0), 1);
        Assert.False(FormattingCommands.SetTextDirection(collapsed, "vertical"));
        Assert.Same(document, collapsed.Document);
        Assert.True(collapsed.PendingMarks.IsEmpty);
        Assert.Equal(0, collapsed.History.UndoCount);
    }

    [Fact]
    public void GetTextDirectionReportsCommonNormalizedMixedDefaultAndCollapsedValues()
    {
        var document = Blocks(
            TextBlock(BlockTypes.Paragraph, "ab", Attrs((AttributeKeys.TextDirection, " RTL "))),
            TextBlock(BlockTypes.Paragraph, "cd", Attrs((AttributeKeys.TextDirection, "rtl"))),
            TextBlock(BlockTypes.Paragraph, "ef", Attrs((AttributeKeys.TextDirection, "auto"))),
            TextBlock(BlockTypes.Paragraph, "gh", null),
            TextBlock(BlockTypes.Paragraph, "ij", Attrs((AttributeKeys.TextDirection, "ltr"))));
        var path0 = new NodePath(0);
        var path1 = new NodePath(1);
        var path2 = new NodePath(2);
        var path3 = new NodePath(3);
        var path4 = new NodePath(4);

        Assert.Equal("rtl", FormattingCommands.GetTextDirection(Ranged(document, path0, 0, path1, 2)));
        Assert.Null(FormattingCommands.GetTextDirection(Ranged(document, path1, 0, path2, 2)));
        Assert.Equal("auto", FormattingCommands.GetTextDirection(Ranged(document, path2, 0, path2, 2)));
        Assert.Null(FormattingCommands.GetTextDirection(Ranged(document, path3, 0, path3, 2)));
        Assert.Equal("ltr", FormattingCommands.GetTextDirection(Ranged(document, path4, 0, path4, 2)));
        Assert.Null(FormattingCommands.GetTextDirection(Ranged(document, path0, 0, path3, 2)));
        Assert.Null(FormattingCommands.GetTextDirection(Ranged(document, path0, 0, path4, 2)));

        Assert.Equal("rtl", FormattingCommands.GetTextDirection(Collapsed(document, path0, 1)));
        Assert.Equal("auto", FormattingCommands.GetTextDirection(Collapsed(document, path2, 1)));
        Assert.Null(FormattingCommands.GetTextDirection(Collapsed(document, path3, 0)));
        Assert.Equal("ltr", FormattingCommands.GetTextDirection(Collapsed(document, path4, 1)));
        Assert.Null(FormattingCommands.GetTextDirection(new EditorState(document, selection: null)));
    }
}
