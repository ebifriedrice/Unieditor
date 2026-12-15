using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class TextEditingCommandsTests
{
    private static Attributes Attrs(params (string Key, object? Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, System.Text.Json.Nodes.JsonNode?>>();
        foreach (var (key, value) in pairs)
        {
            System.Text.Json.Nodes.JsonNode? node = value switch
            {
                null => null,
                bool boolean => System.Text.Json.Nodes.JsonValue.Create(boolean),
                string text => System.Text.Json.Nodes.JsonValue.Create(text),
                int number => System.Text.Json.Nodes.JsonValue.Create(number),
                _ => throw new ArgumentException("Unsupported test attribute value."),
            };
            entries.Add(new KeyValuePair<string, System.Text.Json.Nodes.JsonNode?>(key, node));
        }

        return Attributes.From(entries, includeNulls: true);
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

    private static EditorState StateAt(Document document, int offset, NodePath? path = null)
    {
        return new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path ?? new NodePath(0), offset)));
    }

    private static EditorState WithPendingMarks(EditorState state, Attributes marks)
    {
        var transaction = state.CreateTransaction();
        transaction.SetPendingMarks(marks);
        Assert.True(state.Apply(transaction));
        return state;
    }

    [Fact]
    public void ResolveInsertAttributesInheritsFromPrecedingCharacterAndSafeKeysOnly()
    {
        var bold = Attrs((InlineKeys.Bold, true), (InlineKeys.FontColor, "red"));
        var italic = Attrs((InlineKeys.Italic, true), (InlineKeys.Underline, true));
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                Paragraph(
                    ("A", bold),
                    ("B", italic.Set(InlineKeys.Href, "https://example.com").Set("unknown", true))),
                new Node(BlockTypes.Paragraph, delta: TextDelta.Empty),
            ]));
        var path = new NodePath(0);

        Assert.Equal(bold, TextEditingCommands.ResolveInsertAttributes(StateAt(document, 1), new DocumentPosition(path, 1)));
        Assert.Equal(italic, TextEditingCommands.ResolveInsertAttributes(StateAt(document, 2), new DocumentPosition(path, 2)));
        Assert.Equal(bold, TextEditingCommands.ResolveInsertAttributes(StateAt(document, 1), new DocumentPosition(path, 0)));
        Assert.Equal(Attributes.Empty, TextEditingCommands.ResolveInsertAttributes(StateAt(document, 0), new DocumentPosition(new NodePath(1), 0)));
        Assert.Equal(Attributes.Empty, TextEditingCommands.ResolveInsertAttributes(StateAt(document, 1), new DocumentPosition(new NodePath(9), 0)));
    }

    [Fact]
    public void ResolveInsertAttributesAppliesPendingMarkOverridesAndStripsFalseOrNull()
    {
        var inherited = Attrs(
            (InlineKeys.Bold, true),
            (InlineKeys.Italic, true),
            (InlineKeys.Underline, true),
            (InlineKeys.Code, true),
            (InlineKeys.BgColor, "yellow"));
        var document = new Document(new Node(BlockTypes.Page, children: [Paragraph(("A", inherited))]));
        var state = WithPendingMarks(
            StateAt(document, 1),
            Attrs(
                (InlineKeys.Bold, true),
                (InlineKeys.Italic, null),
                (InlineKeys.Underline, false),
                (InlineKeys.BgColor, "blue"),
                (InlineKeys.Strikethrough, true)));
        var resolved = TextEditingCommands.ResolveInsertAttributes(state, new DocumentPosition(new NodePath(0), 1));

        Assert.True(resolved.GetBool(InlineKeys.Bold));
        Assert.True(resolved.GetBool(InlineKeys.Code));
        Assert.True(resolved.GetBool(InlineKeys.Strikethrough));
        Assert.Equal("blue", resolved.GetString(InlineKeys.BgColor));
        Assert.False(resolved.ContainsKey(InlineKeys.Italic));
        Assert.False(resolved.ContainsKey(InlineKeys.Underline));
        Assert.False(resolved.Get(InlineKeys.Italic) is not null);
        Assert.False(resolved.Get(InlineKeys.Underline) is not null);
        Assert.Equal(4, resolved.Count);
    }

    [Fact]
    public void InsertMultilineTextCreatesParagraphsAndPlacesCaretAtEndOfLastLine()
    {
        var state = StateAt(EditingTestHelpers.SingleParagraphDocument("Hello"), 5);

        Assert.True(TextEditingCommands.InsertMultilineText(state, "A\r\nB\rC"));

        Assert.Equal(3, state.Document.Root.Children.Count);
        Assert.Equal("HelloA", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("B", state.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal("C", state.Document.Root.Children[2].Delta!.PlainText);
        Assert.DoesNotContain('\r', state.Document.Root.Children[2].Delta!.PlainText);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[1].Type);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[2].Type);
        Assert.NotEqual(state.Document.Root.Children[0].Id, state.Document.Root.Children[1].Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 1)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void InsertMultilineTextWithTrailingNewlineCreatesEmptyParagraph()
    {
        var state = StateAt(EditingTestHelpers.SingleParagraphDocument("Hello"), 5);

        Assert.True(TextEditingCommands.InsertMultilineText(state, "A\r\n"));

        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal("HelloA", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Same(TextDelta.Empty, state.Document.Root.Children[1].Delta);
        Assert.Equal(0, state.Document.Root.Children[1].Delta!.Length);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
    }

    [Fact]
    public void InsertMultilineTextReplacesSelectionAndSplitsSurroundingText()
    {
        var single = new EditorState(
            EditingTestHelpers.SingleParagraphDocument("Hello"),
            new DocumentSelection(new NodePath(0), 1, 3));
        Assert.True(TextEditingCommands.InsertMultilineText(single, "A\nB"));
        Assert.Equal(2, single.Document.Root.Children.Count);
        Assert.Equal("HA", single.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("Blo", single.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(1), 1), single.Selection!.Start);

        var crossBlock = new EditorState(
            EditingTestHelpers.TwoParagraphDocument("Hello", "World"),
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 2),
                new DocumentPosition(new NodePath(1), 3)));
        Assert.True(TextEditingCommands.InsertMultilineText(crossBlock, "X\nY"));
        Assert.Equal(2, crossBlock.Document.Root.Children.Count);
        Assert.Equal("HeX", crossBlock.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("Yld", crossBlock.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(1), 1), crossBlock.Selection!.Start);
    }

    [Fact]
    public void InsertMultilineTextWithoutNewlineInsertsInline()
    {
        var state = StateAt(EditingTestHelpers.SingleParagraphDocument("Hello"), 2);
        Assert.True(TextEditingCommands.InsertMultilineText(state, "X"));
        Assert.Single(state.Document.Root.Children);
        Assert.Equal("HeXllo", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 3), state.Selection!.Start);
        Assert.Equal(HistoryKind.Typing, state.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void DeleteSelectionAcrossThreeBlocksMergesPrefixAndSuffix()
    {
        var document = EditingTestHelpers.ParagraphDocument("Hello", "World", "Again");
        var state = new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 2),
                new DocumentPosition(new NodePath(2), 2)));

        Assert.True(TextEditingCommands.DeleteSelection(state));

        Assert.Single(state.Document.Root.Children);
        var block = state.Document.Root.Children[0];
        Assert.Equal("Heain", block.Delta!.PlainText);
        Assert.Same(document.Root.Children[0].Id, block.Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void DeleteSelectionRemovesFullyCoveredIntermediateNonTextNodes()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Hello")),
                new Node(BlockTypes.Divider),
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("World")),
            ]));
        var state = new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 2),
                new DocumentPosition(new NodePath(2), 1)));

        Assert.True(TextEditingCommands.DeleteSelection(state));

        Assert.Single(state.Document.Root.Children);
        Assert.Equal("Heorld", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 2), state.Selection!.Start);
    }

    [Fact]
    public void DeleteSelectionEndingAtLaterBlockStartKeepsThatBlockContentIntact()
    {
        var document = EditingTestHelpers.ParagraphDocument("Hello", "Mid", "World");
        var endId = document.Root.Children[2].Id;
        var state = new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 2),
                new DocumentPosition(new NodePath(2), 0)));

        Assert.True(TextEditingCommands.DeleteSelection(state));

        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal("He", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("World", state.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal(endId, state.Document.Root.Children[1].Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            state.Selection);
    }

    [Fact]
    public void DeleteSelectionFromBlockStartToLaterBlockStartRemovesStartBlock()
    {
        var document = EditingTestHelpers.ParagraphDocument("Hello", "World");
        var endId = document.Root.Children[1].Id;
        var state = new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 0),
                new DocumentPosition(new NodePath(1), 0)));

        Assert.True(TextEditingCommands.DeleteSelection(state));

        Assert.Single(state.Document.Root.Children);
        Assert.Equal("World", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(endId, state.Document.Root.Children[0].Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            state.Selection);
    }

    [Fact]
    public void DeleteSelectionIsNoOpForCollapsedOrMissingSelection()
    {
        var document = EditingTestHelpers.SingleParagraphDocument("Hello");
        var state = StateAt(document, 2);
        Assert.False(TextEditingCommands.DeleteSelection(state));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);

        var unselected = new EditorState(document);
        Assert.False(TextEditingCommands.DeleteSelection(unselected));
    }
}
