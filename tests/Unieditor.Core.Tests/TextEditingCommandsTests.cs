using Unieditor.Core.Blocks;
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

    private static BlockRegistry RegistryWith(params BlockDefinition[] definitions)
    {
        var registry = BlockRegistry.CreateDefault();
        foreach (var definition in definitions)
        {
            registry.Register(definition);
        }

        return registry;
    }

    [Fact]
    public void InsertNewlineSplitsParagraphAndKeepsLeftIdentityAndChildren()
    {
        var child = EditingTestHelpers.Paragraph("Child");
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(
                    BlockTypes.Paragraph,
                    delta: TextDelta.FromPlainText("Hello"),
                    children: [child]),
            ]));
        var leftId = document.Root.Children[0].Id;
        var state = StateAt(document, 2);

        Assert.True(TextEditingCommands.InsertNewline(state));

        Assert.Equal(2, state.Document.Root.Children.Count);
        var left = state.Document.Root.Children[0];
        var right = state.Document.Root.Children[1];
        Assert.Equal("He", left.Delta!.PlainText);
        Assert.Equal(leftId, left.Id);
        Assert.Same(child, left.Children[0]);
        Assert.Equal("llo", right.Delta!.PlainText);
        Assert.Equal(BlockTypes.Paragraph, right.Type);
        Assert.NotEqual(left.Id, right.Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void InsertNewlineInHeadingCreatesParagraphWithoutLevel()
    {
        var headingAttrs = Attrs(
            (AttributeKeys.Level, 2),
            (AttributeKeys.Align, "center"));
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(
                    BlockTypes.Heading,
                    headingAttrs,
                    TextDelta.FromPlainText("Title")),
            ]));
        var state = StateAt(document, 2);

        Assert.True(TextEditingCommands.InsertNewline(state));

        var left = state.Document.Root.Children[0];
        var right = state.Document.Root.Children[1];
        Assert.Equal(BlockTypes.Heading, left.Type);
        Assert.Equal("Ti", left.Delta!.PlainText);
        Assert.Equal(2, left.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal("center", left.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal(BlockTypes.Paragraph, right.Type);
        Assert.Equal("tle", right.Delta!.PlainText);
        Assert.False(right.Attributes.ContainsKey(AttributeKeys.Level));
        Assert.Equal("center", right.Attributes.GetString(AttributeKeys.Align));
    }

    [Fact]
    public void InsertNewlineSplitsQuoteAndListsIntoContinuationTypes()
    {
        var quoteDoc = new Document(new Node(
            BlockTypes.Page,
            children: [new Node(BlockTypes.Quote, delta: TextDelta.FromPlainText("Hello"))]));
        var quoteState = StateAt(quoteDoc, 2);
        Assert.True(TextEditingCommands.InsertNewline(quoteState));
        Assert.Equal(BlockTypes.Quote, quoteState.Document.Root.Children[0].Type);
        Assert.Equal(BlockTypes.Quote, quoteState.Document.Root.Children[1].Type);
        Assert.Equal("llo", quoteState.Document.Root.Children[1].Delta!.PlainText);

        foreach (var type in new[] { BlockTypes.BulletedList, BlockTypes.NumberedList })
        {
            var document = new Document(new Node(
                BlockTypes.Page,
                children: [new Node(type, delta: TextDelta.FromPlainText("Item"))]));
            var state = StateAt(document, 2);
            Assert.True(TextEditingCommands.InsertNewline(state));
            Assert.Equal(type, state.Document.Root.Children[0].Type);
            Assert.Equal(type, state.Document.Root.Children[1].Type);
            Assert.Equal("It", state.Document.Root.Children[0].Delta!.PlainText);
            Assert.Equal("em", state.Document.Root.Children[1].Delta!.PlainText);
        }
    }

    [Fact]
    public void InsertNewlineInTodoCreatesUncheckedRightBlock()
    {
        var todoAttrs = Attrs((AttributeKeys.Checked, true), (AttributeKeys.Level, 1));
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.TodoList, todoAttrs, TextDelta.FromPlainText("Task")),
            ]));
        var state = StateAt(document, 2);

        Assert.True(TextEditingCommands.InsertNewline(state));

        var left = state.Document.Root.Children[0];
        var right = state.Document.Root.Children[1];
        Assert.Equal(BlockTypes.TodoList, right.Type);
        Assert.Equal("sk", right.Delta!.PlainText);
        Assert.True(left.Attributes.GetBool(AttributeKeys.Checked));
        Assert.False(right.Attributes.GetBool(AttributeKeys.Checked));
        Assert.Equal(1, right.Attributes.GetInt(AttributeKeys.Level));
    }

    [Fact]
    public void InsertNewlineOnEmptyTopLevelListConvertsToFallbackParagraph()
    {
        var child = EditingTestHelpers.Paragraph("Child");
        var attrs = Attrs(
            (AttributeKeys.Level, 2),
            (AttributeKeys.Checked, false),
            (AttributeKeys.Align, "right"));
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.BulletedList, attrs, TextDelta.Empty, [child]),
            ]));
        var id = document.Root.Children[0].Id;
        var state = StateAt(document, 0);

        Assert.True(TextEditingCommands.InsertNewline(state));

        var block = state.Document.Root.Children[0];
        Assert.Equal(BlockTypes.Paragraph, block.Type);
        Assert.Equal(id, block.Id);
        Assert.Same(TextDelta.Empty, block.Delta);
        Assert.Same(child, block.Children[0]);
        Assert.False(block.Attributes.ContainsKey(AttributeKeys.Level));
        Assert.False(block.Attributes.ContainsKey(AttributeKeys.Checked));
        Assert.Equal("right", block.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            state.Selection);
    }

    [Fact]
    public void InsertNewlineOnNestedEmptyListOutdentsAfterParent()
    {
        var nested = new Node(BlockTypes.BulletedList, delta: TextDelta.Empty);
        var parent = new Node(
            BlockTypes.BulletedList,
            delta: TextDelta.FromPlainText("Parent"),
            children: [nested]);
        var document = new Document(new Node(BlockTypes.Page, children: [parent]));
        var state = StateAt(document, 0, new NodePath(0, 0));

        Assert.True(TextEditingCommands.InsertNewline(state));

        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal("Parent", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Empty(state.Document.Root.Children[0].Children);
        Assert.Equal(BlockTypes.BulletedList, state.Document.Root.Children[1].Type);
        Assert.Equal(nested.Id, state.Document.Root.Children[1].Id);
        Assert.Same(TextDelta.Empty, state.Document.Root.Children[1].Delta);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
    }

    [Fact]
    public void InsertNewlineOnEmptyCustomBlockUsesConfiguredFallback()
    {
        var registry = RegistryWith(new BlockDefinition
        {
            Type = "callout",
            IsTextBlock = true,
            EnterMode = EnterMode.SplitTextBlock,
            ContinuationType = "callout",
            EmptyEnterFallbackType = BlockTypes.Paragraph,
        });
        var attrs = Attrs((AttributeKeys.Level, 1), (AttributeKeys.Align, "left"));
        var document = new Document(new Node(
            BlockTypes.Page,
            children: [new Node("callout", attrs, TextDelta.Empty)]));
        var state = new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            registry);

        Assert.True(TextEditingCommands.InsertNewline(state));

        var block = state.Document.Root.Children[0];
        Assert.Equal(BlockTypes.Paragraph, block.Type);
        Assert.Same(TextDelta.Empty, block.Delta);
        Assert.False(block.Attributes.ContainsKey(AttributeKeys.Level));
        Assert.Equal("left", block.Attributes.GetString(AttributeKeys.Align));
    }

    [Fact]
    public void InsertNewlineUsesCustomSoftLineBreakDefinitionWithTypingHistory()
    {
        var registry = RegistryWith(new BlockDefinition
        {
            Type = "soft_block",
            IsTextBlock = true,
            EnterMode = EnterMode.SoftLineBreak,
        });
        var document = new Document(new Node(
            BlockTypes.Page,
            children: [new Node("soft_block", delta: TextDelta.FromPlainText("ab"))]));
        var state = new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)),
            registry);

        Assert.True(TextEditingCommands.InsertNewline(state));

        Assert.Single(state.Document.Root.Children);
        Assert.Equal("a\nb", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            state.Selection);
        Assert.Equal(HistoryKind.Typing, state.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void InsertNewlineUsesCustomInsertParagraphAfterDefinition()
    {
        var registry = RegistryWith(new BlockDefinition
        {
            Type = "card",
            IsTextBlock = false,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        var document = new Document(new Node(
            BlockTypes.Page,
            children: [new Node("card", delta: TextDelta.FromPlainText("Card"))]));
        var state = new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            registry);

        Assert.True(TextEditingCommands.InsertNewline(state));

        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal("card", state.Document.Root.Children[0].Type);
        Assert.Equal("Card", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[1].Type);
        Assert.Same(TextDelta.Empty, state.Document.Root.Children[1].Delta);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void InsertNewlineReplacesSelectionBeforeSplitting()
    {
        var state = new EditorState(
            EditingTestHelpers.SingleParagraphDocument("Hello"),
            new DocumentSelection(new NodePath(0), 1, 4));

        Assert.True(TextEditingCommands.InsertNewline(state));

        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal("H", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("o", state.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(1), 0), state.Selection!.Start);
    }

    [Fact]
    public void InsertSoftLineBreakInsertsNewlineInBlockAndReplacesSelection()
    {
        var state = StateAt(EditingTestHelpers.SingleParagraphDocument("Hello"), 2);
        Assert.True(TextEditingCommands.InsertSoftLineBreak(state));
        Assert.Single(state.Document.Root.Children);
        Assert.Equal("He\nllo", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 3), state.Selection!.Start);
        Assert.Equal(HistoryKind.Typing, state.History.UndoEntries[^1].Kind);

        var ranged = new EditorState(
            EditingTestHelpers.SingleParagraphDocument("Hello"),
            new DocumentSelection(new NodePath(0), 1, 4));
        Assert.True(TextEditingCommands.InsertSoftLineBreak(ranged));
        Assert.Single(ranged.Document.Root.Children);
        Assert.Equal("H\no", ranged.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 2), ranged.Selection!.Start);
        Assert.Equal(HistoryKind.Typing, ranged.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void DeleteBackwardAndForwardRemoveWholeGraphemes()
    {
        var emojiState = StateAt(EditingTestHelpers.SingleParagraphDocument("a😀b"), 3);
        Assert.True(TextEditingCommands.DeleteBackward(emojiState));
        Assert.Equal("ab", emojiState.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)),
            emojiState.Selection);
        Assert.Equal(HistoryKind.Typing, emojiState.History.UndoEntries[^1].Kind);

        var forwardEmoji = StateAt(EditingTestHelpers.SingleParagraphDocument("a😀b"), 1);
        Assert.True(TextEditingCommands.DeleteForward(forwardEmoji));
        Assert.Equal("ab", forwardEmoji.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 1), forwardEmoji.Selection!.Start);
        Assert.Equal(HistoryKind.Typing, forwardEmoji.History.UndoEntries[^1].Kind);

        var combiningState = StateAt(EditingTestHelpers.SingleParagraphDocument("ae\u0301b"), 3);
        Assert.True(TextEditingCommands.DeleteBackward(combiningState));
        Assert.Equal("ab", combiningState.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 1), combiningState.Selection!.Start);
    }

    [Fact]
    public void DeleteBackwardAtBlockStartMergesIntoPreviousAndPromotesChildren()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var state = StateAt(document, 0, new NodePath(1));

        Assert.True(TextEditingCommands.DeleteBackward(state));

        Assert.Single(state.Document.Root.Children);
        Assert.Equal("HelloWorld", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(document.Root.Children[0].Id, state.Document.Root.Children[0].Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 5)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        var child = EditingTestHelpers.Paragraph("Child");
        var withChild = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                EditingTestHelpers.Paragraph("A"),
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("B"), children: [child]),
            ]));
        var childState = StateAt(withChild, 0, new NodePath(1));
        Assert.True(TextEditingCommands.DeleteBackward(childState));
        Assert.Equal(2, childState.Document.Root.Children.Count);
        Assert.Equal("AB", childState.Document.Root.Children[0].Delta!.PlainText);
        Assert.Same(child, childState.Document.Root.Children[1]);
        Assert.Equal(new DocumentPosition(new NodePath(0), 1), childState.Selection!.Start);
    }

    [Fact]
    public void DeleteBackwardAtFirstChildIsNoOpButNestedEmptyListOutdents()
    {
        var single = StateAt(EditingTestHelpers.SingleParagraphDocument("Hello"), 0);
        Assert.False(TextEditingCommands.DeleteBackward(single));
        Assert.Equal(0, single.History.UndoCount);

        var containerChild = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(
                    BlockTypes.BulletedList,
                    delta: TextDelta.FromPlainText("P"),
                    children: [EditingTestHelpers.Paragraph("Child")]),
            ]));
        var childState = StateAt(containerChild, 0, new NodePath(0, 0));
        var originalDocument = childState.Document;
        Assert.False(TextEditingCommands.DeleteBackward(childState));
        Assert.Same(originalDocument, childState.Document);
        Assert.Equal(0, childState.History.UndoCount);

        var nestedEmpty = new Node(BlockTypes.BulletedList, delta: TextDelta.Empty);
        var nestedDocument = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(
                    BlockTypes.BulletedList,
                    delta: TextDelta.FromPlainText("P"),
                    children: [nestedEmpty]),
            ]));
        var nestedState = StateAt(nestedDocument, 0, new NodePath(0, 0));
        Assert.True(TextEditingCommands.DeleteBackward(nestedState));
        Assert.Equal(2, nestedState.Document.Root.Children.Count);
        Assert.Empty(nestedState.Document.Root.Children[0].Children);
        Assert.Equal(nestedEmpty.Id, nestedState.Document.Root.Children[1].Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            nestedState.Selection);
        Assert.Equal(HistoryKind.Structural, nestedState.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void DeleteBackwardOnEmptyTopLevelListConvertsToParagraph()
    {
        var attrs = Attrs((AttributeKeys.Level, 1), (AttributeKeys.Checked, false));
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.TodoList, attrs, TextDelta.Empty),
            ]));
        var state = StateAt(document, 0);

        Assert.True(TextEditingCommands.DeleteBackward(state));

        var block = state.Document.Root.Children[0];
        Assert.Equal(BlockTypes.Paragraph, block.Type);
        Assert.Same(TextDelta.Empty, block.Delta);
        Assert.False(block.Attributes.ContainsKey(AttributeKeys.Level));
        Assert.False(block.Attributes.ContainsKey(AttributeKeys.Checked));
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), state.Selection!.Start);
    }

    [Fact]
    public void DeleteBackwardAtBlockStartRemovesPreviousNonTextSibling()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.Divider),
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Hi")),
            ]));
        var state = StateAt(document, 0, new NodePath(1));

        Assert.True(TextEditingCommands.DeleteBackward(state));

        Assert.Single(state.Document.Root.Children);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[0].Type);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void DeleteForwardAtBlockEndMergesNextTextBlockAndIgnoresNonText()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var state = StateAt(document, 5, new NodePath(0));

        Assert.True(TextEditingCommands.DeleteForward(state));

        Assert.Single(state.Document.Root.Children);
        Assert.Equal("HelloWorld", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(document.Root.Children[0].Id, state.Document.Root.Children[0].Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 5)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        var withDivider = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Hi")),
                new Node(BlockTypes.Divider),
            ]));
        var dividerState = StateAt(withDivider, 2, new NodePath(0));
        var before = dividerState.Document;
        Assert.False(TextEditingCommands.DeleteForward(dividerState));
        Assert.Same(before, dividerState.Document);
        Assert.Equal(0, dividerState.History.UndoCount);

        var endState = StateAt(EditingTestHelpers.SingleParagraphDocument("Hi"), 2, new NodePath(0));
        Assert.False(TextEditingCommands.DeleteForward(endState));
        Assert.Equal(0, endState.History.UndoCount);
    }

    [Fact]
    public void DeleteBackwardWordDeletesPreviousWordAndSelection()
    {
        var state = StateAt(EditingTestHelpers.SingleParagraphDocument("hello world"), 11);
        Assert.True(TextEditingCommands.DeleteBackwardWord(state));
        Assert.Equal("hello ", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 6), state.Selection!.Start);
        Assert.Equal(HistoryKind.Typing, state.History.UndoEntries[^1].Kind);

        var afterSpace = StateAt(EditingTestHelpers.SingleParagraphDocument("hello "), 6);
        Assert.True(TextEditingCommands.DeleteBackwardWord(afterSpace));
        Assert.Equal(string.Empty, afterSpace.Document.Root.Children[0].Delta!.PlainText);
        Assert.Same(TextDelta.Empty, afterSpace.Document.Root.Children[0].Delta);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), afterSpace.Selection!.Start);

        var ranged = new EditorState(
            EditingTestHelpers.SingleParagraphDocument("hello world"),
            new DocumentSelection(new NodePath(0), 0, 5));
        Assert.True(TextEditingCommands.DeleteBackwardWord(ranged));
        Assert.Equal(" world", ranged.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), ranged.Selection!.Start);
        Assert.Equal(HistoryKind.Structural, ranged.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void DeleteForwardWordDeletesNextWordPunctuationAndSelection()
    {
        var state = StateAt(EditingTestHelpers.SingleParagraphDocument("hello world"), 0);
        Assert.True(TextEditingCommands.DeleteForwardWord(state));
        Assert.Equal(" world", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), state.Selection!.Start);
        Assert.Equal(HistoryKind.Typing, state.History.UndoEntries[^1].Kind);

        var punctuated = StateAt(EditingTestHelpers.SingleParagraphDocument("foo, bar!"), 3);
        Assert.True(TextEditingCommands.DeleteForwardWord(punctuated));
        Assert.Equal("foo!", punctuated.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 3), punctuated.Selection!.Start);

        var ranged = new EditorState(
            EditingTestHelpers.SingleParagraphDocument("hello world"),
            new DocumentSelection(new NodePath(0), 6, 11));
        Assert.True(TextEditingCommands.DeleteForwardWord(ranged));
        Assert.Equal("hello ", ranged.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 6), ranged.Selection!.Start);
        Assert.Equal(HistoryKind.Structural, ranged.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void WordDeletionAtBlockBoundariesUsesMergeBehavior()
    {
        var backward = StateAt(EditingTestHelpers.TwoParagraphDocument("Hello", "World"), 0, new NodePath(1));
        Assert.True(TextEditingCommands.DeleteBackwardWord(backward));
        Assert.Equal("HelloWorld", backward.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 5), backward.Selection!.Start);

        var forward = StateAt(EditingTestHelpers.TwoParagraphDocument("Hello", "World"), 5, new NodePath(0));
        Assert.True(TextEditingCommands.DeleteForwardWord(forward));
        Assert.Equal("HelloWorld", forward.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 5), forward.Selection!.Start);
    }

    [Fact]
    public void ReplaceRangeCrossBlockMergesAndSupportsExplicitAttributes()
    {
        var document = EditingTestHelpers.ParagraphDocument("Hello", "World", "Again");
        var state = StateAt(document, 0);

        Assert.True(TextEditingCommands.ReplaceRange(
            state,
            new DocumentPosition(new NodePath(0), 2),
            new DocumentPosition(new NodePath(2), 2),
            "X"));

        Assert.Single(state.Document.Root.Children);
        Assert.Equal("HeXain", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 3), state.Selection!.Start);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        var italic = Attrs((InlineKeys.Italic, true));
        var formatted = new Document(new Node(
            BlockTypes.Page,
            children: [Paragraph(("H", null), ("el", italic), ("lo", null))]));
        var explicitState = StateAt(formatted, 0);
        var bold = Attrs((InlineKeys.Bold, true), (InlineKeys.Italic, null));
        Assert.True(TextEditingCommands.ReplaceRange(
            explicitState,
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(0), 3),
            "X",
            explicitAttributes: bold));
        var delta = explicitState.Document.Root.Children[0].Delta!;
        Assert.Equal("HXlo", delta.PlainText);
        Assert.Equal("X", delta.Runs[1].Text);
        Assert.True(delta.Runs[1].Attributes.GetBool(InlineKeys.Bold));
        Assert.False(delta.Runs[1].Attributes.ContainsKey(InlineKeys.Italic));
    }

    [Fact]
    public void ReplaceRangeSupportsNewlinesSelectionDeletionAndKind()
    {
        var state = StateAt(EditingTestHelpers.SingleParagraphDocument("Hello"), 2);
        Assert.True(TextEditingCommands.ReplaceRange(
            state,
            new DocumentPosition(new NodePath(0), 2),
            new DocumentPosition(new NodePath(0), 2),
            "A\nB"));
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal("HeA", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("Bllo", state.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(1), 1), state.Selection!.Start);

        var crossBlock = new EditorState(
            EditingTestHelpers.TwoParagraphDocument("Hello", "World"),
            new DocumentSelection(new NodePath(0), 2, 3));
        Assert.True(TextEditingCommands.ReplaceRange(
            crossBlock,
            new DocumentPosition(new NodePath(0), 2),
            new DocumentPosition(new NodePath(1), 3),
            "X\nY"));
        Assert.Equal(2, crossBlock.Document.Root.Children.Count);
        Assert.Equal("HeX", crossBlock.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("Yld", crossBlock.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(1), 1), crossBlock.Selection!.Start);

        var deleted = StateAt(EditingTestHelpers.SingleParagraphDocument("Hello"), 0);
        Assert.True(TextEditingCommands.ReplaceRange(
            deleted,
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(0), 4),
            string.Empty));
        Assert.Single(deleted.Document.Root.Children);
        Assert.Equal("Ho", deleted.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 1), deleted.Selection!.Start);

        var noneState = StateAt(EditingTestHelpers.SingleParagraphDocument("Hello"), 2);
        Assert.True(TextEditingCommands.ReplaceRange(
            noneState,
            new DocumentPosition(new NodePath(0), 2),
            new DocumentPosition(new NodePath(0), 2),
            "!",
            HistoryKind.None));
        Assert.Equal("He!llo", noneState.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(0, noneState.History.UndoCount);
        Assert.False(TextEditingCommands.ReplaceRange(
            noneState,
            new DocumentPosition(new NodePath(0), 2),
            new DocumentPosition(new NodePath(0), 2),
            string.Empty));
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
    public void DeleteSelectionAcrossNestedSiblingsKeepsParentContainer()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(
                    BlockTypes.BulletedList,
                    delta: TextDelta.FromPlainText("Parent"),
                    children:
                    [
                        new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("One")),
                        new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Two")),
                    ]),
            ]));
        var state = new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(new NodePath(0, 0), 1),
                new DocumentPosition(new NodePath(0, 1), 1)));

        Assert.True(TextEditingCommands.DeleteSelection(state));

        Assert.Single(state.Document.Root.Children);
        var parent = state.Document.Root.Children[0];
        Assert.Equal(BlockTypes.BulletedList, parent.Type);
        Assert.Equal("Parent", parent.Delta!.PlainText);
        Assert.Single(parent.Children);
        Assert.Equal("Owo", parent.Children[0].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0), 1)),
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

    [Fact]
    public void TypingCoalescesWhileStructuralCommandsCreateSeparateUndoSteps()
    {
        var state = EditorState.Blank();
        Assert.True(TextEditingCommands.InsertText(state, "a"));
        Assert.True(TextEditingCommands.InsertText(state, "b"));
        Assert.Equal(1, state.History.UndoCount);
        Assert.True(state.History.IsGroupOpen);
        Assert.Equal("ab", state.Document.Root.Children[0].Delta!.PlainText);

        Assert.True(TextEditingCommands.InsertNewline(state));
        Assert.Equal(2, state.History.UndoCount);
        Assert.False(state.History.IsGroupOpen);
        Assert.Equal(2, state.Document.Root.Children.Count);

        Assert.True(TextEditingCommands.InsertText(state, "c"));
        Assert.Equal(3, state.History.UndoCount);
        Assert.Equal("c", state.Document.Root.Children[1].Delta!.PlainText);

        Assert.True(state.Undo());
        Assert.Equal(2, state.History.UndoCount);
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal(string.Empty, state.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(1), 0), state.Selection!.Start);

        Assert.True(state.Undo());
        Assert.Single(state.Document.Root.Children);
        Assert.Equal("ab", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 2), state.Selection!.Start);

        Assert.True(state.Undo());
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal(string.Empty, state.Document.Root.Children[0].Delta!.PlainText);

        Assert.True(state.Redo());
        Assert.Equal("ab", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.True(state.Redo());
        Assert.Equal(2, state.Document.Root.Children.Count);
    }
}
