using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class FormattingColorCommandsTests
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

    private static Node Paragraph(params (string Text, Attributes? Attributes)[] runs)
    {
        var operations = new List<TextOperation>();
        foreach (var (text, attributes) in runs)
        {
            operations.Add(new TextInsert(text, attributes));
        }

        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromOperations(operations));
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

    private static Attributes AttributesAt(Node node, int offset)
    {
        var position = 0;
        foreach (var run in node.Delta!.Runs)
        {
            var next = position + run.Text.Length;
            if (offset >= position && offset < next)
            {
                return run.Attributes;
            }

            position = next;
        }

        throw new InvalidOperationException($"No character exists at offset {offset}.");
    }

    [Fact]
    public void SetTextColorOnRangeFormatsPartialMultiBlockSlicesPreservingAttributesAndSelection()
    {
        var document = Blocks(
            Paragraph(("ab", null)),
            Paragraph(("cd", Attrs((InlineKeys.Bold, true), ("unknown", "u")))),
            Paragraph(("ef", null)));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(2), 1));
        var state = new EditorState(document, selection);

        Assert.True(FormattingCommands.SetTextColor(state, "  #0F766E  "));

        Assert.Equal("#0F766E", AttributesAt(state.Document.GetNode(new NodePath(0)), 1).GetString(InlineKeys.FontColor));
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(0)), 0).IsEmpty);
        var middle = AttributesAt(state.Document.GetNode(new NodePath(1)), 0);
        Assert.Equal("#0F766E", middle.GetString(InlineKeys.FontColor));
        Assert.True(middle.GetBool(InlineKeys.Bold));
        Assert.Equal("u", middle.GetString("unknown"));
        Assert.Equal("#0F766E", AttributesAt(state.Document.GetNode(new NodePath(2)), 0).GetString(InlineKeys.FontColor));
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(2)), 1).IsEmpty);
        Assert.Equal(selection, state.Selection);
        Assert.Equal("#0F766E", FormattingCommands.GetTextColorAtSelection(state));
        Assert.True(FormattingCommands.IsTextColorActive(state, "#0f766e"));
        Assert.False(FormattingCommands.IsTextColorActive(state, "#ffffff"));
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        var formattedDocument = state.Document;
        Assert.False(FormattingCommands.SetTextColor(state, "#0F766E"));
        Assert.Same(formattedDocument, state.Document);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Same(document, state.Document);
        Assert.Null(FormattingCommands.GetTextColorAtSelection(state));

        Assert.True(state.Redo());
        Assert.Equal("#0F766E", AttributesAt(state.Document.GetNode(new NodePath(1)), 0).GetString(InlineKeys.FontColor));
        Assert.Equal(selection, state.Selection);
    }

    [Fact]
    public void SetTextColorAcceptsArbitraryTrimmedValuesAndRemovesOnEmptyInput()
    {
        var document = Blocks(Paragraph(("ab", Attrs(
            (InlineKeys.Bold, true),
            (InlineKeys.FontColor, "red"),
            (InlineKeys.BgColor, "yellow"),
            ("unknown", "u")))));
        var selection = DocumentSelection.Create(new NodePath(0), 0, 2);
        var state = new EditorState(document, selection);

        Assert.True(FormattingCommands.SetTextColor(state, "  rgb(1, 2, 3)  "));
        var rgb = AttributesAt(state.Document.GetNode(new NodePath(0)), 0);
        Assert.Equal("rgb(1, 2, 3)", rgb.GetString(InlineKeys.FontColor));
        Assert.True(rgb.GetBool(InlineKeys.Bold));
        Assert.Equal("yellow", rgb.GetString(InlineKeys.BgColor));
        Assert.Equal("u", rgb.GetString("unknown"));

        foreach (var removal in new string?[] { null, string.Empty, "   " })
        {
            var removalDocument = Blocks(Paragraph(("ab", Attrs(
                (InlineKeys.Bold, true),
                (InlineKeys.FontColor, "red"),
                (InlineKeys.BgColor, "yellow"),
                ("unknown", "u")))));
            var removalState = new EditorState(removalDocument, selection);
            Assert.True(FormattingCommands.SetTextColor(removalState, removal));
            var attributes = AttributesAt(removalState.Document.GetNode(new NodePath(0)), 0);
            Assert.False(attributes.ContainsKey(InlineKeys.FontColor));
            Assert.Equal("yellow", attributes.GetString(InlineKeys.BgColor));
            Assert.True(attributes.GetBool(InlineKeys.Bold));
            Assert.Equal("u", attributes.GetString("unknown"));
            Assert.Null(FormattingCommands.GetTextColorAtSelection(removalState));
            Assert.Equal(1, removalState.History.UndoCount);
            Assert.False(FormattingCommands.SetTextColor(removalState, removal));
            Assert.Equal(1, removalState.History.UndoCount);
        }
    }

    [Fact]
    public void SetTextColorCollapsedStoresPendingOverrideTypedIntoNextInsertionAndRemovesInheritedColor()
    {
        var document = Blocks(
            Paragraph(
                ("A", Attrs((InlineKeys.FontColor, "red"), (InlineKeys.Bold, true))),
                ("B", null)));
        var path = new NodePath(0);
        var state = Collapsed(document, path, 1);

        Assert.Equal("red", FormattingCommands.GetTextColorAtSelection(state));
        Assert.True(FormattingCommands.SetTextColor(state, "  blue  "));
        Assert.Same(document, state.Document);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 1)), state.Selection);
        Assert.Equal(0, state.History.UndoCount);
        Assert.True(state.PendingMarks.ContainsKey(InlineKeys.FontColor));
        Assert.Equal("blue", FormattingCommands.GetTextColorAtSelection(state));
        Assert.Equal("blue", FormattingCommands.GetEffectiveAttributesAtCaret(state).GetString(InlineKeys.FontColor));
        Assert.False(FormattingCommands.SetTextColor(state, "blue"));

        Assert.True(TextEditingCommands.InsertText(state, "x"));
        var updated = state.Document.GetNode(path);
        Assert.Equal("AxB", updated.Delta!.PlainText);
        var inserted = AttributesAt(updated, 1);
        Assert.Equal("blue", inserted.GetString(InlineKeys.FontColor));
        Assert.True(inserted.GetBool(InlineKeys.Bold));
        Assert.Equal("red", AttributesAt(updated, 0).GetString(InlineKeys.FontColor));
        Assert.Equal(1, state.History.UndoCount);

        var suppressState = Collapsed(document, path, 1);
        Assert.True(FormattingCommands.RemoveTextColor(suppressState));
        Assert.Same(document, suppressState.Document);
        Assert.Equal(0, suppressState.History.UndoCount);
        Assert.True(suppressState.PendingMarks.ContainsKey(InlineKeys.FontColor));
        Assert.False(suppressState.PendingMarks.GetBool(InlineKeys.FontColor, true));
        Assert.Null(FormattingCommands.GetTextColorAtSelection(suppressState));
        Assert.False(FormattingCommands.IsTextColorActive(suppressState, "red"));

        Assert.True(TextEditingCommands.InsertText(suppressState, "y"));
        var suppressed = suppressState.Document.GetNode(path);
        Assert.Equal("AyB", suppressed.Delta!.PlainText);
        Assert.False(AttributesAt(suppressed, 1).ContainsKey(InlineKeys.FontColor));
        Assert.True(AttributesAt(suppressed, 1).GetBool(InlineKeys.Bold));

        var resetState = Collapsed(document, path, 1);
        Assert.True(FormattingCommands.SetTextColor(resetState, "blue"));
        Assert.True(FormattingCommands.SetTextColor(resetState, " red "));
        Assert.True(resetState.PendingMarks.IsEmpty);
        Assert.Equal("red", FormattingCommands.GetTextColorAtSelection(resetState));
        Assert.Equal(0, resetState.History.UndoCount);
    }

    [Fact]
    public void GetTextColorAtSelectionHandlesCommonMixedCollapsedPendingAndEmptySelections()
    {
        var document = Blocks(
            Paragraph(
                ("ab", Attrs((InlineKeys.FontColor, "red"))),
                ("cd", Attrs((InlineKeys.FontColor, "red"), (InlineKeys.Bold, true)))),
            Paragraph(("ef", Attrs((InlineKeys.FontColor, "blue")))),
            Paragraph(("gh", null)),
            new Node(BlockTypes.Paragraph, delta: TextDelta.Empty),
            new Node(BlockTypes.Paragraph, delta: TextDelta.Empty));
        var path0 = new NodePath(0);
        var path1 = new NodePath(1);
        var path2 = new NodePath(2);
        var path3 = new NodePath(3);
        var path4 = new NodePath(4);

        Assert.Equal("red", FormattingCommands.GetTextColorAtSelection(Ranged(document, path0, 0, path0, 4)));
        Assert.Equal("red", FormattingCommands.GetTextColorAtSelection(Ranged(document, path0, 2, path0, 4)));
        Assert.Null(FormattingCommands.GetTextColorAtSelection(Ranged(document, path0, 3, path1, 2)));
        Assert.Equal("blue", FormattingCommands.GetTextColorAtSelection(Ranged(document, path1, 0, path1, 2)));
        Assert.Null(FormattingCommands.GetTextColorAtSelection(Ranged(document, path2, 0, path2, 2)));
        Assert.Equal("red", FormattingCommands.GetTextColorAtSelection(Collapsed(document, path0, 1)));
        Assert.Equal("blue", FormattingCommands.GetTextColorAtSelection(Collapsed(document, path1, 1)));
        Assert.Null(FormattingCommands.GetTextColorAtSelection(Collapsed(document, path2, 1)));

        var emptyState = Ranged(document, path3, 0, path4, 0);
        Assert.False(emptyState.Selection!.IsCollapsed);
        Assert.Null(FormattingCommands.GetTextColorAtSelection(emptyState));
        Assert.False(FormattingCommands.IsTextColorActive(emptyState, "red"));

        var noSelection = new EditorState(document, selection: null);
        Assert.Null(FormattingCommands.GetTextColorAtSelection(noSelection));
        Assert.False(FormattingCommands.IsTextColorActive(noSelection, "red"));

        var pendingState = Collapsed(document, path0, 1);
        Assert.True(FormattingCommands.SetTextColor(pendingState, "green"));
        Assert.Equal("green", FormattingCommands.GetTextColorAtSelection(pendingState));
        Assert.True(FormattingCommands.IsTextColorActive(pendingState, "GREEN"));
        Assert.True(FormattingCommands.SetTextColor(pendingState, "red"));
        Assert.True(pendingState.PendingMarks.IsEmpty);
        Assert.Equal("red", FormattingCommands.GetTextColorAtSelection(pendingState));
        Assert.True(FormattingCommands.RemoveTextColor(pendingState));
        Assert.Null(FormattingCommands.GetTextColorAtSelection(pendingState));
    }

    [Fact]
    public void SetBackgroundColorOnRangeAndCaretPreservesAttributesAndSupportsRemoval()
    {
        var document = Blocks(
            Paragraph(("ab", Attrs((InlineKeys.FontColor, "red"), ("unknown", "u")))),
            Paragraph(("cd", null)),
            Paragraph(("ef", null)));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(2), 1));
        var state = new EditorState(document, selection);

        Assert.True(FormattingCommands.SetBackgroundColor(state, "  yellow  "));

        var partialStart = AttributesAt(state.Document.GetNode(new NodePath(0)), 0);
        Assert.False(partialStart.ContainsKey(InlineKeys.BgColor));
        Assert.Equal("red", partialStart.GetString(InlineKeys.FontColor));
        Assert.Equal("u", partialStart.GetString("unknown"));
        var selectedStart = AttributesAt(state.Document.GetNode(new NodePath(0)), 1);
        Assert.Equal("yellow", selectedStart.GetString(InlineKeys.BgColor));
        Assert.Equal("red", selectedStart.GetString(InlineKeys.FontColor));
        Assert.Equal("u", selectedStart.GetString("unknown"));
        Assert.Equal("yellow", AttributesAt(state.Document.GetNode(new NodePath(1)), 0).GetString(InlineKeys.BgColor));
        Assert.Equal("yellow", AttributesAt(state.Document.GetNode(new NodePath(2)), 0).GetString(InlineKeys.BgColor));
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(2)), 1).IsEmpty);
        Assert.Equal(selection, state.Selection);
        Assert.Equal("yellow", FormattingCommands.GetBackgroundColorAtSelection(state));
        Assert.True(FormattingCommands.IsBackgroundColorActive(state, "YELLOW"));
        Assert.False(FormattingCommands.IsBackgroundColorActive(state, "red"));
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        var formattedDocument = state.Document;
        Assert.False(FormattingCommands.SetBackgroundColor(state, "yellow"));
        Assert.Same(formattedDocument, state.Document);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(FormattingCommands.RemoveBackgroundColor(state));
        var removed = AttributesAt(state.Document.GetNode(new NodePath(1)), 0);
        Assert.False(removed.ContainsKey(InlineKeys.BgColor));
        Assert.Equal("red", AttributesAt(state.Document.GetNode(new NodePath(0)), 1).GetString(InlineKeys.FontColor));
        Assert.Equal("u", AttributesAt(state.Document.GetNode(new NodePath(0)), 1).GetString("unknown"));
        Assert.Null(FormattingCommands.GetBackgroundColorAtSelection(state));
        Assert.Equal(2, state.History.UndoCount);
        Assert.False(FormattingCommands.RemoveBackgroundColor(state));
        Assert.Equal(2, state.History.UndoCount);
        Assert.True(state.Undo());
        Assert.Equal("yellow", AttributesAt(state.Document.GetNode(new NodePath(1)), 0).GetString(InlineKeys.BgColor));
        Assert.True(state.Undo());
        Assert.Same(document, state.Document);
    }

    [Fact]
    public void BackgroundColorCaretPendingTypingAndQueriesMatchTextColorSemantics()
    {
        var document = Blocks(
            Paragraph(
                ("A", Attrs((InlineKeys.BgColor, "yellow"), (InlineKeys.Italic, true))),
                ("B", null)),
            Paragraph(("C", Attrs((InlineKeys.BgColor, "blue")))),
            Paragraph(("D", null)));
        var path0 = new NodePath(0);
        var path1 = new NodePath(1);
        var path2 = new NodePath(2);

        var state = Collapsed(document, path0, 1);
        Assert.Equal("yellow", FormattingCommands.GetBackgroundColorAtSelection(state));
        Assert.True(FormattingCommands.SetBackgroundColor(state, "green"));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal("green", FormattingCommands.GetBackgroundColorAtSelection(state));
        Assert.True(FormattingCommands.IsBackgroundColorActive(state, "GREEN"));

        Assert.True(TextEditingCommands.InsertText(state, "z"));
        var updated = state.Document.GetNode(path0);
        Assert.Equal("AzB", updated.Delta!.PlainText);
        Assert.Equal("green", AttributesAt(updated, 1).GetString(InlineKeys.BgColor));
        Assert.True(AttributesAt(updated, 1).GetBool(InlineKeys.Italic));

        var suppressState = Collapsed(document, path0, 1);
        Assert.True(FormattingCommands.RemoveBackgroundColor(suppressState));
        Assert.Same(document, suppressState.Document);
        Assert.Equal(0, suppressState.History.UndoCount);
        Assert.False(suppressState.PendingMarks.GetBool(InlineKeys.BgColor, true));
        Assert.Null(FormattingCommands.GetBackgroundColorAtSelection(suppressState));
        Assert.False(FormattingCommands.IsBackgroundColorActive(suppressState, "yellow"));
        Assert.True(TextEditingCommands.InsertText(suppressState, "q"));
        Assert.False(AttributesAt(suppressState.Document.GetNode(path0), 1).ContainsKey(InlineKeys.BgColor));
        Assert.True(AttributesAt(suppressState.Document.GetNode(path0), 1).GetBool(InlineKeys.Italic));

        Assert.Equal(
            "yellow",
            FormattingCommands.GetBackgroundColorAtSelection(Ranged(document, path0, 0, path0, 1)));
        Assert.Null(FormattingCommands.GetBackgroundColorAtSelection(Ranged(document, path0, 0, path0, 2)));
        Assert.Null(FormattingCommands.GetBackgroundColorAtSelection(Ranged(document, path0, 1, path1, 1)));
        Assert.Equal(
            "blue",
            FormattingCommands.GetBackgroundColorAtSelection(Collapsed(document, path1, 1)));
        Assert.Null(FormattingCommands.GetBackgroundColorAtSelection(Collapsed(document, path2, 0)));
        Assert.Null(FormattingCommands.GetBackgroundColorAtSelection(
            new EditorState(document, selection: null)));
    }

    [Fact]
    public void ColorCommandsUseOneHistoryStepPerCommandAndUndoRedoInOrder()
    {
        var document = Blocks(Paragraph(("abcd", null)));
        var path = new NodePath(0);
        var selection = DocumentSelection.Create(path, 1, 3);
        var state = new EditorState(document, selection);

        Assert.True(FormattingCommands.SetTextColor(state, "red"));
        Assert.Equal(1, state.History.UndoCount);
        Assert.True(FormattingCommands.SetBackgroundColor(state, "yellow"));
        Assert.Equal(2, state.History.UndoCount);
        Assert.True(FormattingCommands.SetTextColor(state, "blue"));
        Assert.Equal(3, state.History.UndoCount);
        Assert.Equal("blue", FormattingCommands.GetTextColorAtSelection(state));
        Assert.Equal("yellow", FormattingCommands.GetBackgroundColorAtSelection(state));

        Assert.True(state.Undo());
        Assert.Equal("red", FormattingCommands.GetTextColorAtSelection(state));
        Assert.Equal("yellow", FormattingCommands.GetBackgroundColorAtSelection(state));

        Assert.True(state.Undo());
        Assert.Equal("red", FormattingCommands.GetTextColorAtSelection(state));
        Assert.Null(FormattingCommands.GetBackgroundColorAtSelection(state));

        Assert.True(state.Undo());
        Assert.Same(document, state.Document);
        Assert.False(state.CanUndo);
        Assert.Equal(selection, state.Selection);

        Assert.True(state.Redo());
        Assert.Equal("red", FormattingCommands.GetTextColorAtSelection(state));
        Assert.Null(FormattingCommands.GetBackgroundColorAtSelection(state));
        Assert.True(state.Redo());
        Assert.Equal("red", FormattingCommands.GetTextColorAtSelection(state));
        Assert.Equal("yellow", FormattingCommands.GetBackgroundColorAtSelection(state));
        Assert.True(state.Redo());
        Assert.Equal("blue", FormattingCommands.GetTextColorAtSelection(state));
        Assert.Equal("yellow", FormattingCommands.GetBackgroundColorAtSelection(state));
        Assert.Equal(3, state.History.UndoCount);
        Assert.Equal(selection, state.Selection);
    }
}
