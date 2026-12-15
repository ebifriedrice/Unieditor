using System.Text.Json.Nodes;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class FormattingCommandsTests
{
    private static JsonNode? JNode(object? value)
    {
        return value switch
        {
            null => null,
            JsonNode node => node,
            bool boolean => System.Text.Json.Nodes.JsonValue.Create(boolean),
            string text => System.Text.Json.Nodes.JsonValue.Create(text),
            int number => System.Text.Json.Nodes.JsonValue.Create(number),
            _ => throw new ArgumentException("Unsupported test attribute value."),
        };
    }

    private static Attributes Attrs(params (string Key, object? Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, JsonNode?>>();
        foreach (var (key, value) in pairs)
        {
            entries.Add(new KeyValuePair<string, JsonNode?>(key, JNode(value)));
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
    public void ToggleMarkOnRangeAddsMarkAcrossPartialSlicesPreservingUnknownAttributesAndSelection()
    {
        var document = Blocks(
            Paragraph(("a", null), ("b", Attrs(("unknown", "u")))),
            Paragraph(("cd", Attrs((InlineKeys.Bold, true), ("unknown", "k")))),
            Paragraph(("ef", null)));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(2), 1));
        var state = new EditorState(document, selection);

        Assert.True(FormattingCommands.ToggleBold(state));

        Assert.Equal(document.Root.Children[0].Id, state.Document.GetNode(new NodePath(0)).Id);
        Assert.Equal(
            Attrs(("unknown", "u"), (InlineKeys.Bold, true)),
            AttributesAt(state.Document.GetNode(new NodePath(0)), 1));
        Assert.Equal(
            Attrs((InlineKeys.Bold, true), ("unknown", "k")),
            AttributesAt(state.Document.GetNode(new NodePath(1)), 0));
        Assert.Equal(
            Attrs(("unknown", "k"), (InlineKeys.Bold, true)),
            AttributesAt(state.Document.GetNode(new NodePath(1)), 1));
        Assert.Equal(
            Attrs((InlineKeys.Bold, true)),
            AttributesAt(state.Document.GetNode(new NodePath(2)), 0));
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(0)), 0).IsEmpty);
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(1)), 0).GetBool(InlineKeys.Bold));
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(1)), 0).ContainsKey("unknown"));
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(2)), 1).IsEmpty);
        Assert.Equal(selection, state.Selection);
        Assert.Equal(new DocumentPosition(new NodePath(0), 1), state.SelectionAnchor);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void ToggleMarkOnRangeRemovesOnlyWhenEverySelectedCharacterHasTheMark()
    {
        var document = Blocks(
            Paragraph(("a", null), ("b", Attrs((InlineKeys.Bold, true)))),
            Paragraph(("cd", Attrs((InlineKeys.Bold, true)))));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 0),
            new DocumentPosition(new NodePath(1), 2));
        var state = new EditorState(document, selection);

        Assert.True(FormattingCommands.ToggleMark(state, InlineKeys.Bold));

        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(0)), 0).GetBool(InlineKeys.Bold));
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(0)), 1).GetBool(InlineKeys.Bold));
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(1)), 1).GetBool(InlineKeys.Bold));
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(FormattingCommands.ToggleMark(state, InlineKeys.Bold));

        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(0)), 0).IsEmpty);
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(0)), 1).IsEmpty);
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(1)), 0).IsEmpty);
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(1)), 1).IsEmpty);
        Assert.Equal(selection, state.Selection);
        Assert.Equal(2, state.History.UndoCount);
    }

    [Fact]
    public void ToggleMarkIgnoresEmptySlicesAndRejectsRangeCoveringOnlyEmptyBlocks()
    {
        var emptyDocument = Blocks(
            new Node(BlockTypes.Paragraph, delta: TextDelta.Empty),
            new Node(BlockTypes.Paragraph, delta: TextDelta.Empty));
        var emptySelection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 0),
            new DocumentPosition(new NodePath(1), 0));
        var emptyState = new EditorState(emptyDocument, emptySelection);

        Assert.False(emptyState.Selection!.IsCollapsed);
        Assert.False(FormattingCommands.ToggleBold(emptyState));
        Assert.False(FormattingCommands.IsBoldActive(emptyState));
        Assert.Equal(Attributes.Empty, FormattingCommands.GetCommonMarks(emptyState));
        Assert.False(FormattingCommands.SetInlineAttribute(emptyState, InlineKeys.FontColor, JNode("red")));
        Assert.False(FormattingCommands.SetLink(emptyState, "https://example.com"));
        Assert.Same(emptyDocument, emptyState.Document);
        Assert.Equal(0, emptyState.History.UndoCount);

        var document = Blocks(
            new Node(BlockTypes.Paragraph, delta: TextDelta.Empty),
            Paragraph(("x", Attrs((InlineKeys.Bold, true)))));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 0),
            new DocumentPosition(new NodePath(1), 1));
        var state = new EditorState(document, selection);

        Assert.True(FormattingCommands.ToggleBold(state));
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(1)), 0).IsEmpty);
        Assert.Equal(selection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void ToggleMarkExplicitValueForcesStateAndNoOpSkipsHistory()
    {
        var document = Blocks(Paragraph(("abc", null)));
        var selection = DocumentSelection.Create(new NodePath(0), 1, 2);
        var state = new EditorState(document, selection);

        Assert.True(FormattingCommands.ToggleMark(state, InlineKeys.Bold, true));
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(0)), 1).GetBool(InlineKeys.Bold));
        Assert.Equal(1, state.History.UndoCount);

        var unchangedDocument = state.Document;
        Assert.False(FormattingCommands.ToggleMark(state, InlineKeys.Bold, true));
        Assert.Same(unchangedDocument, state.Document);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(FormattingCommands.ToggleMark(state, InlineKeys.Bold, false));
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(0)), 1).IsEmpty);
        Assert.Equal(2, state.History.UndoCount);

        var removedDocument = state.Document;
        Assert.False(FormattingCommands.ToggleMark(state, InlineKeys.Bold, false));
        Assert.Same(removedDocument, state.Document);
        Assert.Equal(2, state.History.UndoCount);
    }

    [Fact]
    public void ToggleMarkCollapsedStoresPendingSuppressionAndPersistsAcrossTyping()
    {
        var document = Blocks(Paragraph(("A", Attrs((InlineKeys.Bold, true))), ("B", null)));
        var path = new NodePath(0);
        var state = Collapsed(document, path, 1);
        Assert.True(FormattingCommands.IsBoldActive(state));
        Assert.True(FormattingCommands.GetEffectiveAttributesAtCaret(state).GetBool(InlineKeys.Bold));

        Assert.True(FormattingCommands.ToggleBold(state));

        Assert.Same(document, state.Document);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 1)), state.Selection);
        Assert.Equal(0, state.History.UndoCount);
        Assert.True(state.PendingMarks.ContainsKey(InlineKeys.Bold));
        Assert.False(state.PendingMarks.GetBool(InlineKeys.Bold, true));
        Assert.False(FormattingCommands.IsBoldActive(state));
        Assert.False(FormattingCommands.GetEffectiveAttributesAtCaret(state).ContainsKey(InlineKeys.Bold));

        Assert.True(TextEditingCommands.InsertText(state, "x"));

        var updated = state.Document.GetNode(path);
        Assert.Equal("AxB", updated.Delta!.PlainText);
        Assert.False(AttributesAt(updated, 1).GetBool(InlineKeys.Bold));
        Assert.True(AttributesAt(updated, 0).GetBool(InlineKeys.Bold));
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 2)), state.Selection);
        Assert.True(state.PendingMarks.ContainsKey(InlineKeys.Bold));
        Assert.False(state.PendingMarks.GetBool(InlineKeys.Bold, true));
    }

    [Fact]
    public void ToggleMarkCollapsedTwiceReturnsToInheritedBehaviorAndHandlesBlockStarts()
    {
        var inheritedDocument = Blocks(Paragraph(("A", Attrs((InlineKeys.Bold, true))), ("B", null)));
        var path = new NodePath(0);
        var inheritedState = Collapsed(inheritedDocument, path, 1);

        Assert.True(FormattingCommands.ToggleBold(inheritedState));
        Assert.True(inheritedState.PendingMarks.ContainsKey(InlineKeys.Bold));
        Assert.True(FormattingCommands.ToggleBold(inheritedState));
        Assert.True(inheritedState.PendingMarks.IsEmpty);
        Assert.True(FormattingCommands.IsBoldActive(inheritedState));
        Assert.Equal(0, inheritedState.History.UndoCount);

        var plainDocument = Blocks(Paragraph(("A", null), ("B", null)));
        var plainState = Collapsed(plainDocument, path, 1);
        Assert.False(FormattingCommands.IsBoldActive(plainState));
        Assert.True(FormattingCommands.ToggleBold(plainState));
        Assert.True(plainState.PendingMarks.GetBool(InlineKeys.Bold));
        Assert.True(FormattingCommands.IsBoldActive(plainState));
        Assert.True(FormattingCommands.ToggleBold(plainState));
        Assert.True(plainState.PendingMarks.IsEmpty);
        Assert.False(FormattingCommands.IsBoldActive(plainState));
        Assert.Equal(0, plainState.History.UndoCount);

        var startState = Collapsed(inheritedDocument, path, 0);
        Assert.True(FormattingCommands.IsBoldActive(startState));
        Assert.True(FormattingCommands.ToggleBold(startState));
        Assert.False(startState.PendingMarks.GetBool(InlineKeys.Bold, true));
        Assert.False(FormattingCommands.IsBoldActive(startState));

        var emptyDocument = Blocks(Paragraph());
        var emptyState = Collapsed(emptyDocument, path, 0);
        Assert.True(FormattingCommands.ToggleItalic(emptyState));
        Assert.True(emptyState.PendingMarks.GetBool(InlineKeys.Italic));
        Assert.True(FormattingCommands.IsItalicActive(emptyState));
        Assert.True(FormattingCommands.GetEffectiveAttributesAtCaret(emptyState).GetBool(InlineKeys.Italic));
        Assert.True(FormattingCommands.ToggleItalic(emptyState));
        Assert.True(emptyState.PendingMarks.IsEmpty);
        Assert.False(FormattingCommands.IsItalicActive(emptyState));
    }

    [Fact]
    public void ToolbarHelpersToggleAndReportAllInlineMarks()
    {
        var document = Blocks(Paragraph(("hello", null)));
        var state = Ranged(document, new NodePath(0), 0, new NodePath(0), 5);

        Assert.False(FormattingCommands.IsBoldActive(state));
        Assert.False(FormattingCommands.IsItalicActive(state));
        Assert.False(FormattingCommands.IsUnderlineActive(state));
        Assert.False(FormattingCommands.IsStrikethroughActive(state));
        Assert.False(FormattingCommands.IsCodeActive(state));

        Assert.True(FormattingCommands.ToggleBold(state));
        Assert.True(FormattingCommands.ToggleItalic(state));
        Assert.True(FormattingCommands.ToggleUnderline(state));
        Assert.True(FormattingCommands.ToggleStrikethrough(state));
        Assert.True(FormattingCommands.ToggleInlineCode(state));

        Assert.True(FormattingCommands.IsBoldActive(state));
        Assert.True(FormattingCommands.IsItalicActive(state));
        Assert.True(FormattingCommands.IsUnderlineActive(state));
        Assert.True(FormattingCommands.IsStrikethroughActive(state));
        Assert.True(FormattingCommands.IsCodeActive(state));
        var attributes = AttributesAt(state.Document.GetNode(new NodePath(0)), 0);
        Assert.True(attributes.GetBool(InlineKeys.Bold));
        Assert.True(attributes.GetBool(InlineKeys.Italic));
        Assert.True(attributes.GetBool(InlineKeys.Underline));
        Assert.True(attributes.GetBool(InlineKeys.Strikethrough));
        Assert.True(attributes.GetBool(InlineKeys.Code));

        Assert.True(FormattingCommands.ToggleBold(state));
        Assert.False(FormattingCommands.IsBoldActive(state));
        Assert.True(FormattingCommands.IsItalicActive(state));
        Assert.True(FormattingCommands.IsCodeActive(state));
        Assert.Equal(6, state.History.UndoCount);
    }

    [Fact]
    public void MarkQueriesHandleMixedRunsEmptySelectionsAndPendingOverrides()
    {
        var document = Blocks(
            Paragraph(
                ("ab", Attrs((InlineKeys.Bold, true), (InlineKeys.Italic, true), ("unknown", "u"))),
                ("cd", Attrs((InlineKeys.Bold, true)))),
            Paragraph(("ef", Attrs((InlineKeys.Bold, true)))));
        var state = Ranged(document, new NodePath(0), 0, new NodePath(0), 4);

        Assert.True(FormattingCommands.IsMarkActive(state, InlineKeys.Bold));
        Assert.False(FormattingCommands.IsMarkActive(state, InlineKeys.Italic));
        Assert.Equal(
            Attrs((InlineKeys.Bold, true)),
            FormattingCommands.GetCommonMarks(state));
        Assert.Equal(
            Attrs((InlineKeys.Bold, true)),
            FormattingCommands.GetCommonMarks(Ranged(document, new NodePath(1), 0, new NodePath(1), 2)));

        var collapsedState = Collapsed(document, new NodePath(0), 1);
        Assert.Equal(
            Attrs((InlineKeys.Bold, true), (InlineKeys.Italic, true), ("unknown", "u")),
            FormattingCommands.GetEffectiveAttributesAtCaret(collapsedState));
        Assert.Equal(
            FormattingCommands.GetEffectiveAttributesAtCaret(collapsedState),
            FormattingCommands.GetCommonMarks(collapsedState));
        Assert.True(FormattingCommands.ToggleItalic(collapsedState));
        Assert.False(FormattingCommands.IsItalicActive(collapsedState));
        Assert.True(FormattingCommands.IsBoldActive(collapsedState));
        Assert.False(FormattingCommands.GetEffectiveAttributesAtCaret(collapsedState).ContainsKey(InlineKeys.Italic));
        Assert.True(FormattingCommands.GetEffectiveAttributesAtCaret(collapsedState).ContainsKey("unknown"));

        var pending = Attributes.From(
            [
                new KeyValuePair<string, JsonNode?>(InlineKeys.Bold, JNode(false)),
                new KeyValuePair<string, JsonNode?>(InlineKeys.Italic, null),
                new KeyValuePair<string, JsonNode?>(InlineKeys.FontColor, JNode("red")),
                new KeyValuePair<string, JsonNode?>("extra", JNode(true)),
            ],
            includeNulls: true);
        var transaction = collapsedState.CreateTransaction();
        transaction.HistoryKind = HistoryKind.None;
        transaction.SetPendingMarks(pending);
        Assert.True(collapsedState.Apply(transaction));

        var effective = FormattingCommands.GetEffectiveAttributesAtCaret(collapsedState);
        Assert.False(effective.ContainsKey(InlineKeys.Bold));
        Assert.False(effective.ContainsKey(InlineKeys.Italic));
        Assert.Equal("red", effective.GetString(InlineKeys.FontColor));
        Assert.True(effective.GetBool("extra"));
        Assert.True(effective.ContainsKey("unknown"));
        Assert.False(FormattingCommands.IsBoldActive(collapsedState));
        Assert.False(FormattingCommands.IsItalicActive(collapsedState));
        Assert.Equal(effective, FormattingCommands.GetCommonMarks(collapsedState));

        var unselected = new EditorState(document, selection: null);
        Assert.False(FormattingCommands.IsBoldActive(unselected));
        Assert.Equal(Attributes.Empty, FormattingCommands.GetEffectiveAttributesAtCaret(unselected));
        Assert.Equal(Attributes.Empty, FormattingCommands.GetCommonMarks(unselected));
        Assert.Null(FormattingCommands.GetLinkAtSelection(unselected));
    }

    [Fact]
    public void SetInlineAttributeOnRangeSetsRemovesEmptyStringsAndSkipsNoOps()
    {
        var document = Blocks(
            Paragraph(("a", Attrs((InlineKeys.Bold, true))), ("b", Attrs(("unknown", "u")))),
            Paragraph(("cd", null)));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(1), 1));
        var state = new EditorState(document, selection);

        Assert.True(FormattingCommands.SetInlineAttribute(state, InlineKeys.FontColor, JNode("red")));
        Assert.Equal(
            Attrs((InlineKeys.FontColor, "red"), ("unknown", "u")),
            AttributesAt(state.Document.GetNode(new NodePath(0)), 1));
        Assert.Equal(
            Attrs((InlineKeys.FontColor, "red")),
            AttributesAt(state.Document.GetNode(new NodePath(1)), 0));
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(0)), 0).ContainsKey(InlineKeys.Bold));
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(1)), 1).IsEmpty);
        Assert.Equal(selection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        var unchangedDocument = state.Document;
        Assert.False(FormattingCommands.SetInlineAttribute(state, InlineKeys.FontColor, JNode("red")));
        Assert.Same(unchangedDocument, state.Document);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(FormattingCommands.SetInlineAttribute(state, InlineKeys.FontColor, JNode("")));
        Assert.False(AttributesAt(state.Document.GetNode(new NodePath(0)), 1).ContainsKey(InlineKeys.FontColor));
        Assert.True(AttributesAt(state.Document.GetNode(new NodePath(0)), 1).ContainsKey("unknown"));
        Assert.False(AttributesAt(state.Document.GetNode(new NodePath(1)), 0).ContainsKey(InlineKeys.FontColor));
        Assert.Equal(2, state.History.UndoCount);

        Assert.True(FormattingCommands.SetInlineAttribute(state, InlineKeys.BgColor, JNode("yellow")));
        Assert.Equal(
            "yellow",
            AttributesAt(state.Document.GetNode(new NodePath(1)), 0).GetString(InlineKeys.BgColor));
        Assert.True(FormattingCommands.SetInlineAttribute(state, InlineKeys.BgColor, null));
        Assert.False(AttributesAt(state.Document.GetNode(new NodePath(1)), 0).ContainsKey(InlineKeys.BgColor));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(4, state.History.UndoCount);
    }

    [Fact]
    public void SetInlineAttributeAtCaretStoresPendingOverridesAndIgnoresLinks()
    {
        var document = Blocks(
            Paragraph(("A", Attrs((InlineKeys.FontColor, "red"), (InlineKeys.Bold, true))), ("B", null)));
        var path = new NodePath(0);
        var state = Collapsed(document, path, 1);

        Assert.False(FormattingCommands.SetInlineAttribute(state, InlineKeys.FontColor, JNode("red")));
        Assert.True(state.PendingMarks.IsEmpty);

        Assert.True(FormattingCommands.SetInlineAttribute(state, InlineKeys.FontColor, JNode("blue")));
        Assert.Same(document, state.Document);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(path, 1)), state.Selection);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal(
            Attrs((InlineKeys.FontColor, "blue"), (InlineKeys.Bold, true)),
            FormattingCommands.GetEffectiveAttributesAtCaret(state));

        Assert.True(TextEditingCommands.InsertText(state, "x"));
        var updated = state.Document.GetNode(path);
        Assert.Equal("AxB", updated.Delta!.PlainText);
        Assert.Equal("blue", AttributesAt(updated, 1).GetString(InlineKeys.FontColor));
        Assert.True(AttributesAt(updated, 1).GetBool(InlineKeys.Bold));
        Assert.True(state.PendingMarks.ContainsKey(InlineKeys.FontColor));

        Assert.True(FormattingCommands.SetInlineAttribute(state, InlineKeys.FontColor, JNode("")));
        Assert.True(state.PendingMarks.ContainsKey(InlineKeys.FontColor));
        Assert.False(state.PendingMarks.GetBool(InlineKeys.FontColor, true));
        Assert.False(FormattingCommands.GetEffectiveAttributesAtCaret(state).ContainsKey(InlineKeys.FontColor));
        Assert.True(FormattingCommands.GetEffectiveAttributesAtCaret(state).GetBool(InlineKeys.Bold));
        Assert.Equal(1, state.History.UndoCount);

        var linkState = Collapsed(document, path, 1);
        var documentBeforeLink = linkState.Document;
        Assert.False(FormattingCommands.SetInlineAttribute(linkState, InlineKeys.Href, JNode("https://example.com")));
        Assert.False(FormattingCommands.SetLink(linkState, "https://example.com"));
        Assert.False(FormattingCommands.SetLink(linkState, null));
        Assert.Same(documentBeforeLink, linkState.Document);
        Assert.True(linkState.PendingMarks.IsEmpty);
        Assert.Equal(0, linkState.History.UndoCount);
    }

    [Fact]
    public void SetLinkTrimsUrlRemovesOnEmptyAndReportsCommonHref()
    {
        var document = Blocks(Paragraph(("ab", null)), Paragraph(("cd", null)));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(1), 1));
        var state = new EditorState(document, selection);

        Assert.True(FormattingCommands.SetLink(state, "  https://example.com  "));
        Assert.Equal(
            "https://example.com",
            AttributesAt(state.Document.GetNode(new NodePath(0)), 1).GetString(InlineKeys.Href));
        Assert.Equal(
            "https://example.com",
            AttributesAt(state.Document.GetNode(new NodePath(1)), 0).GetString(InlineKeys.Href));
        Assert.Equal("https://example.com", FormattingCommands.GetLinkAtSelection(state));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(FormattingCommands.SetLink(state, "   "));
        Assert.False(AttributesAt(state.Document.GetNode(new NodePath(0)), 1).ContainsKey(InlineKeys.Href));
        Assert.False(AttributesAt(state.Document.GetNode(new NodePath(1)), 0).ContainsKey(InlineKeys.Href));
        Assert.Null(FormattingCommands.GetLinkAtSelection(state));
        Assert.Equal(2, state.History.UndoCount);

        var unchangedDocument = state.Document;
        Assert.False(FormattingCommands.SetLink(state, null));
        Assert.Same(unchangedDocument, state.Document);
        Assert.Equal(2, state.History.UndoCount);
    }

    [Fact]
    public void GetLinkAtSelectionReturnsCommonHrefAndNullForMixedOrMissingLinks()
    {
        var document = Blocks(
            Paragraph(
                ("ab", Attrs((InlineKeys.Href, "https://same"))),
                ("cd", Attrs((InlineKeys.Href, "https://same"), (InlineKeys.Bold, true)))),
            Paragraph(("ef", Attrs((InlineKeys.Href, "https://other")))),
            Paragraph(("gh", null)));
        var path0 = new NodePath(0);
        var path1 = new NodePath(1);
        var path2 = new NodePath(2);

        Assert.Equal(
            "https://same",
            FormattingCommands.GetLinkAtSelection(Ranged(document, path0, 0, path0, 4)));
        Assert.Equal(
            "https://same",
            FormattingCommands.GetLinkAtSelection(Ranged(document, path0, 2, path0, 4)));
        Assert.Null(FormattingCommands.GetLinkAtSelection(Ranged(document, path0, 3, path1, 2)));
        Assert.Equal(
            "https://other",
            FormattingCommands.GetLinkAtSelection(Ranged(document, path1, 0, path1, 2)));
        Assert.Null(FormattingCommands.GetLinkAtSelection(Ranged(document, path2, 0, path2, 2)));
        Assert.Equal(
            "https://same",
            FormattingCommands.GetLinkAtSelection(Collapsed(document, path0, 1)));

        var emptyDocument = Blocks(
            new Node(BlockTypes.Paragraph, delta: TextDelta.Empty),
            new Node(BlockTypes.Paragraph, delta: TextDelta.Empty));
        Assert.Null(FormattingCommands.GetLinkAtSelection(Ranged(
            emptyDocument,
            new NodePath(0),
            0,
            new NodePath(1),
            0)));
    }

    [Fact]
    public void RangeFormattingUndoRedoCreatesSeparateStepsAndNoOpsAddNoHistory()
    {
        var document = Blocks(Paragraph(("abcd", null)));
        var path = new NodePath(0);
        var selection = DocumentSelection.Create(path, 1, 3);
        var state = new EditorState(document, selection);
        var original = state.Document;

        Assert.True(FormattingCommands.ToggleBold(state));
        Assert.True(FormattingCommands.SetInlineAttribute(state, InlineKeys.FontColor, JNode("red")));
        Assert.True(FormattingCommands.ToggleItalic(state));
        Assert.Equal(3, state.History.UndoCount);
        Assert.Equal(selection, state.Selection);

        Assert.True(state.Undo());
        Assert.False(AttributesAt(state.Document.GetNode(path), 1).GetBool(InlineKeys.Italic));
        Assert.Equal("red", AttributesAt(state.Document.GetNode(path), 1).GetString(InlineKeys.FontColor));
        Assert.True(AttributesAt(state.Document.GetNode(path), 1).GetBool(InlineKeys.Bold));

        Assert.True(state.Undo());
        Assert.False(AttributesAt(state.Document.GetNode(path), 1).ContainsKey(InlineKeys.FontColor));
        Assert.True(AttributesAt(state.Document.GetNode(path), 1).GetBool(InlineKeys.Bold));

        Assert.True(state.Undo());
        Assert.Same(original, state.Document);
        Assert.False(state.CanUndo);

        Assert.True(state.Redo());
        Assert.True(state.Redo());
        Assert.True(state.Redo());
        Assert.Equal(3, state.History.UndoCount);
        var formattedDocument = state.Document;

        Assert.False(FormattingCommands.ToggleBold(state, true));
        Assert.False(FormattingCommands.SetInlineAttribute(state, InlineKeys.FontColor, JNode("red")));
        Assert.Same(formattedDocument, state.Document);
        Assert.Equal(3, state.History.UndoCount);
        Assert.Equal(selection, state.Selection);
    }
}
