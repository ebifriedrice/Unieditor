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
        transaction.HistoryKind = HistoryKind.Typing;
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
    public void InsertTextAtCaretInheritsSafeFormattingFromPrecedingCharacter()
    {
        var firstAttrs = Attrs((InlineKeys.Bold, true), (InlineKeys.FontColor, "red"));
        var secondAttrs = Attrs(
            (InlineKeys.Italic, true),
            (InlineKeys.Href, "https://example.com"),
            ("unknown", true));
        var document = new Document(new Node(
            BlockTypes.Page,
            children: [Paragraph(("A", firstAttrs), ("B", secondAttrs))]));
        var path = new NodePath(0);

        var middle = StateAt(document, 1);
        Assert.True(TextEditingCommands.InsertText(middle, "x"));
        var middleDelta = middle.Document.GetNode(path).Delta!;
        Assert.Equal("AxB", middleDelta.PlainText);
        Assert.Equal(2, middleDelta.Runs.Count);
        Assert.Equal("Ax", middleDelta.Runs[0].Text);
        Assert.Equal(firstAttrs, middleDelta.Runs[0].Attributes);
        Assert.Equal("B", middleDelta.Runs[1].Text);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 2)),
            middle.Selection);
        Assert.Equal(HistoryKind.Typing, middle.History.UndoEntries[^1].Kind);

        var start = StateAt(document, 0);
        Assert.True(TextEditingCommands.InsertText(start, "x"));
        var startDelta = start.Document.GetNode(path).Delta!;
        Assert.Equal("xAB", startDelta.PlainText);
        Assert.Equal("xA", startDelta.Runs[0].Text);
        Assert.Equal(firstAttrs, startDelta.Runs[0].Attributes);

        var end = StateAt(document, 2);
        Assert.True(TextEditingCommands.InsertText(end, "y"));
        var endDelta = end.Document.GetNode(path).Delta!;
        Assert.Equal("ABy", endDelta.PlainText);
        Assert.Equal("y", endDelta.Runs[^1].Text);
        Assert.True(endDelta.Runs[^1].Attributes.GetBool(InlineKeys.Italic));
        Assert.False(endDelta.Runs[^1].Attributes.ContainsKey(InlineKeys.Href));
        Assert.False(endDelta.Runs[^1].Attributes.ContainsKey("unknown"));
        Assert.Equal(new DocumentPosition(path, 3), end.Selection!.Start);
    }

    [Fact]
    public void InsertTextAppliesPendingMarksAndKeepsThemForTyping()
    {
        var italic = Attrs((InlineKeys.Italic, true));
        var document = new Document(new Node(
            BlockTypes.Page,
            children: [Paragraph(("A", italic))]));
        var state = StateAt(document, 1);
        var marks = Attrs((InlineKeys.Bold, true), (InlineKeys.Italic, null));
        WithPendingMarks(state, marks);

        Assert.True(TextEditingCommands.InsertText(state, "x"));

        var delta = state.Document.Root.Children[0].Delta!;
        Assert.Equal("Ax", delta.PlainText);
        Assert.Equal(2, delta.Runs.Count);
        Assert.Equal("A", delta.Runs[0].Text);
        Assert.Equal("x", delta.Runs[1].Text);
        Assert.True(delta.Runs[1].Attributes.GetBool(InlineKeys.Bold));
        Assert.False(delta.Runs[1].Attributes.ContainsKey(InlineKeys.Italic));
        Assert.Equal(marks, state.PendingMarks);

        Assert.True(TextEditingCommands.InsertText(state, "y"));
        var second = state.Document.Root.Children[0].Delta!;
        Assert.Equal("Axy", second.PlainText);
        Assert.Equal("xy", second.Runs[^1].Text);
        Assert.True(second.Runs[^1].Attributes.GetBool(InlineKeys.Bold));
        Assert.False(second.Runs[^1].Attributes.ContainsKey(InlineKeys.Italic));
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void InsertTextReplacesSelectionUsingSelectionStartFormatting()
    {
        var bold = Attrs((InlineKeys.Bold, true));
        var italic = Attrs((InlineKeys.Italic, true));
        var document = new Document(new Node(
            BlockTypes.Page,
            children: [Paragraph(("H", bold), ("el", italic), ("lo", null))]));
        var state = new EditorState(
            document,
            new DocumentSelection(new NodePath(0), 1, 3));

        Assert.True(TextEditingCommands.InsertText(state, "X"));

        var delta = state.Document.Root.Children[0].Delta!;
        Assert.Equal("HXlo", delta.PlainText);
        Assert.Equal(3, delta.Runs.Count);
        Assert.Equal("H", delta.Runs[0].Text);
        Assert.Equal("X", delta.Runs[1].Text);
        Assert.Equal(italic, delta.Runs[1].Attributes);
        Assert.Equal("lo", delta.Runs[2].Text);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        var crossBlock = new EditorState(
            EditingTestHelpers.TwoParagraphDocument("Hello", "World"),
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 2),
                new DocumentPosition(new NodePath(1), 3)));
        Assert.True(TextEditingCommands.InsertText(crossBlock, "X"));
        Assert.Single(crossBlock.Document.Root.Children);
        Assert.Equal("HeXld", crossBlock.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 3), crossBlock.Selection!.Start);
    }

    [Fact]
    public void InsertTextEmptyInputIsNoOpAndNewlinesRouteToMultilineInsertion()
    {
        var state = StateAt(EditingTestHelpers.SingleParagraphDocument("Hello"), 5);
        var document = state.Document;
        Assert.False(TextEditingCommands.InsertText(state, string.Empty));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal("Hello", state.Document.Root.Children[0].Delta!.PlainText);

        Assert.True(TextEditingCommands.InsertText(state, "A\nB"));
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal("HelloA", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("B", state.Document.Root.Children[1].Delta!.PlainText);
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
