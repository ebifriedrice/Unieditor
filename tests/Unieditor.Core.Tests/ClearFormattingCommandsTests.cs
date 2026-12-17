using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ClearFormattingCommandsTests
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
    public void ClearFormattingRemovesSupportedInlineKeysAcrossSlicesPreservingUnknownAttributes()
    {
        var document = Blocks(
            Paragraph(
                ("a", Attrs((InlineKeys.Bold, true))),
                ("b", Attrs(
                    (InlineKeys.Bold, true),
                    (InlineKeys.Italic, true),
                    (InlineKeys.Underline, true),
                    (InlineKeys.Strikethrough, true),
                    (InlineKeys.Code, true),
                    (InlineKeys.Href, "https://example.com"),
                    (InlineKeys.FontColor, "red"),
                    (InlineKeys.BgColor, "yellow"),
                    (InlineKeys.FontFamily, "mono"),
                    ("unknown", "u"))),
                ("c", null)),
            Paragraph((
                "de",
                Attrs((InlineKeys.FontColor, "blue"), (InlineKeys.Bold, true), ("other", "v")))));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(1), 1));
        var state = new EditorState(document, selection);

        Assert.True(FormattingCommands.ClearFormatting(state));

        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(0)), 0).GetBool(InlineKeys.Bold));
        var cleared = AttributesAt(state.Document.GetNode(new NodePath(0)), 1);
        Assert.False(cleared.ContainsKey(InlineKeys.Bold));
        Assert.False(cleared.ContainsKey(InlineKeys.Italic));
        Assert.False(cleared.ContainsKey(InlineKeys.Underline));
        Assert.False(cleared.ContainsKey(InlineKeys.Strikethrough));
        Assert.False(cleared.ContainsKey(InlineKeys.Code));
        Assert.False(cleared.ContainsKey(InlineKeys.Href));
        Assert.False(cleared.ContainsKey(InlineKeys.FontColor));
        Assert.False(cleared.ContainsKey(InlineKeys.BgColor));
        Assert.Equal("mono", cleared.GetString(InlineKeys.FontFamily));
        Assert.Equal("u", cleared.GetString("unknown"));
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(0)), 2).IsEmpty);
        var clearedSecond = AttributesAt(state.Document.GetNode(new NodePath(1)), 0);
        Assert.False(clearedSecond.ContainsKey(InlineKeys.FontColor));
        Assert.False(clearedSecond.ContainsKey(InlineKeys.Bold));
        Assert.Equal("v", clearedSecond.GetString("other"));
        var untouched = AttributesAt(state.Document.GetNode(new NodePath(1)), 1);
        Assert.Equal("blue", untouched.GetString(InlineKeys.FontColor));
        Assert.True(untouched.GetBool(InlineKeys.Bold));
        Assert.Equal("v", untouched.GetString("other"));
        Assert.Equal(selection, state.Selection);
        Assert.Null(FormattingCommands.GetTextColorAtSelection(state));
        Assert.Null(FormattingCommands.GetBackgroundColorAtSelection(state));
        Assert.Null(FormattingCommands.GetLinkAtSelection(state));
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(state.Undo());
        Assert.Same(document, state.Document);
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(0)), 1).GetBool(InlineKeys.Bold));
        Assert.Equal(
            "https://example.com",
            AttributesAt(state.Document.GetNode(new NodePath(0)), 1).GetString(InlineKeys.Href));
        Assert.Equal("blue", AttributesAt(state.Document.GetNode(new NodePath(1)), 0).GetString(InlineKeys.FontColor));

        Assert.True(state.Redo());
        Assert.False(AttributesAt(state.Document.GetNode(new NodePath(0)), 1).ContainsKey(InlineKeys.Bold));
        var redoneSecond = AttributesAt(state.Document.GetNode(new NodePath(1)), 0);
        Assert.False(redoneSecond.ContainsKey(InlineKeys.FontColor));
        Assert.False(redoneSecond.ContainsKey(InlineKeys.Bold));
        Assert.Equal("v", redoneSecond.GetString("other"));
        Assert.Equal(selection, state.Selection);
    }

    [Fact]
    public void ClearFormattingNoOpsWhenNothingSupportedIsSelectedOrSelectionIsMissing()
    {
        var unsupported = Blocks(Paragraph(("ab", Attrs((InlineKeys.FontFamily, "mono"), ("unknown", "u")))));
        var state = new EditorState(unsupported, DocumentSelection.Create(new NodePath(0), 0, 2));
        Assert.False(FormattingCommands.ClearFormatting(state));
        Assert.Same(unsupported, state.Document);
        Assert.Equal(0, state.History.UndoCount);

        var plain = Blocks(Paragraph(("ab", null)));
        var plainState = new EditorState(plain, DocumentSelection.Create(new NodePath(0), 0, 2));
        Assert.False(FormattingCommands.ClearFormatting(plainState));
        Assert.Same(plain, plainState.Document);
        Assert.Equal(0, plainState.History.UndoCount);

        var emptyDocument = Blocks(
            new Node(BlockTypes.Paragraph, delta: TextDelta.Empty),
            new Node(BlockTypes.Paragraph, delta: TextDelta.Empty));
        var emptyState = new EditorState(
            emptyDocument,
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 0),
                new DocumentPosition(new NodePath(1), 0)));
        Assert.False(emptyState.Selection!.IsCollapsed);
        Assert.False(FormattingCommands.ClearFormatting(emptyState));
        Assert.Same(emptyDocument, emptyState.Document);
        Assert.Equal(0, emptyState.History.UndoCount);

        var noSelection = new EditorState(plain, selection: null);
        Assert.False(FormattingCommands.ClearFormatting(noSelection));
        Assert.Same(plain, noSelection.Document);
        Assert.Equal(0, noSelection.History.UndoCount);
    }

    [Fact]
    public void ClearFormattingAtCaretClearsPendingMarksWithoutEditingDocumentOrHistory()
    {
        var document = Blocks(Paragraph(("abc", null)));
        var path = new NodePath(0);
        var state = Collapsed(document, path, 1);

        Assert.False(FormattingCommands.ClearFormatting(state));
        Assert.True(state.PendingMarks.IsEmpty);
        Assert.Equal(0, state.History.UndoCount);

        var pending = Attributes.From(
            [
                new KeyValuePair<string, AttributeValue?>(InlineKeys.Bold, JNode(true)),
                new KeyValuePair<string, AttributeValue?>(InlineKeys.FontColor, JNode("red")),
                new KeyValuePair<string, AttributeValue?>(InlineKeys.BgColor, JNode(false)),
            ],
            includeNulls: true);
        var transaction = state.CreateTransaction();
        transaction.HistoryKind = HistoryKind.None;
        transaction.SetPendingMarks(pending);
        Assert.True(state.Apply(transaction));
        Assert.False(state.PendingMarks.IsEmpty);
        Assert.Equal(0, state.History.UndoCount);

        var documentBefore = state.Document;
        var selectionBefore = state.Selection;
        Assert.True(FormattingCommands.ClearFormatting(state));
        Assert.True(state.PendingMarks.IsEmpty);
        Assert.Same(documentBefore, state.Document);
        Assert.Equal(selectionBefore, state.Selection);
        Assert.Equal(0, state.History.UndoCount);
        Assert.False(FormattingCommands.ClearFormatting(state));
        Assert.Equal(0, state.History.UndoCount);
    }
}
