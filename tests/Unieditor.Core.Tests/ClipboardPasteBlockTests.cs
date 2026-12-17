using Unieditor.Core.Blocks;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ClipboardPasteBlockTests
{
    private static readonly Document TwoBlockRich = ClipboardTestHelpers.Page(
        ClipboardTestHelpers.Paragraph("First"),
        new Node(
            BlockTypes.Heading,
            ClipboardTestHelpers.Attrs((AttributeKeys.Level, 2)),
            TextDelta.FromPlainText("Second")));

    [Fact]
    public void PasteMultiBlockRichIntoMiddleOfParagraphSplitsAndInsertsBetween()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello World"));
        var originalId = document.Root.Children[0].Id;
        var state = ClipboardTestHelpers.Caret(document, new NodePath(0), 5);

        Assert.True(ClipboardCommands.Paste(state, new ClipboardPayload("ignored", TwoBlockRich)));

        Assert.Equal(4, state.Document.Root.Children.Count);
        var prefix = state.Document.Root.Children[0];
        Assert.Equal("Hello", prefix.Delta!.PlainText);
        Assert.Equal(originalId, prefix.Id);
        Assert.Equal("First", state.Document.Root.Children[1].Delta!.PlainText);
        var heading = state.Document.Root.Children[2];
        Assert.Equal(BlockTypes.Heading, heading.Type);
        Assert.Equal(2, heading.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal("Second", heading.Delta!.PlainText);
        Assert.Equal(" World", state.Document.Root.Children[3].Delta!.PlainText);

        var ids = state.Document.Enumerate().Select(entry => entry.Node.Id).ToArray();
        Assert.Equal(ids.Length, ids.Distinct().Count());
        Assert.NotEqual(originalId, state.Document.Root.Children[1].Id);
        Assert.NotEqual(originalId, state.Document.Root.Children[2].Id);
        Assert.NotEqual(originalId, state.Document.Root.Children[3].Id);

        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 6)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(state.Undo());
        var restored = Assert.Single(state.Document.Root.Children);
        Assert.Equal("Hello World", restored.Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 5)),
            state.Selection);

        Assert.True(state.Redo());
        Assert.Equal(4, state.Document.Root.Children.Count);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 6)),
            state.Selection);
    }

    [Fact]
    public void PasteMultiBlockRichAtParagraphEndStartAndEmptyBlock()
    {
        var endState = ClipboardTestHelpers.Caret(
            ClipboardTestHelpers.Page(ClipboardTestHelpers.Paragraph("Hello")),
            new NodePath(0),
            5);
        Assert.True(ClipboardCommands.Paste(endState, new ClipboardPayload("ignored", TwoBlockRich)));
        Assert.Equal(3, endState.Document.Root.Children.Count);
        Assert.Equal("Hello", endState.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("First", endState.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal("Second", endState.Document.Root.Children[2].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 6)),
            endState.Selection);

        var startDocument = ClipboardTestHelpers.Page(ClipboardTestHelpers.Paragraph("Hello"));
        var originalId = startDocument.Root.Children[0].Id;
        var startState = ClipboardTestHelpers.Caret(startDocument, new NodePath(0), 0);
        Assert.True(ClipboardCommands.Paste(startState, new ClipboardPayload("ignored", TwoBlockRich)));
        Assert.Equal(3, startState.Document.Root.Children.Count);
        Assert.Equal("First", startState.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("Second", startState.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal("Hello", startState.Document.Root.Children[2].Delta!.PlainText);
        Assert.Equal(originalId, startState.Document.Root.Children[2].Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 6)),
            startState.Selection);

        var emptyState = ClipboardTestHelpers.Caret(
            ClipboardTestHelpers.Page(new Node(BlockTypes.Paragraph, delta: TextDelta.Empty)),
            new NodePath(0),
            0);
        Assert.True(ClipboardCommands.Paste(emptyState, new ClipboardPayload("ignored", TwoBlockRich)));
        Assert.Equal(2, emptyState.Document.Root.Children.Count);
        Assert.Equal("First", emptyState.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("Second", emptyState.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 6)),
            emptyState.Selection);
    }

    [Fact]
    public void PasteMultiBlockRichReplacesSelectionAndMergesSurvivorsAroundInsertedBlocks()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello"),
            ClipboardTestHelpers.Paragraph("Middle"),
            ClipboardTestHelpers.Paragraph("World"));
        var state = ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            2,
            new NodePath(2),
            3);
        var rich = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("A"),
            ClipboardTestHelpers.Paragraph("B"));

        Assert.True(ClipboardCommands.Paste(state, new ClipboardPayload("A\nB", rich)));

        Assert.Equal(4, state.Document.Root.Children.Count);
        Assert.Equal("He", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("A", state.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal("B", state.Document.Root.Children[2].Delta!.PlainText);
        Assert.Equal("ld", state.Document.Root.Children[3].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 1)),
            state.Selection);

        Assert.True(state.Undo());
        Assert.Equal(3, state.Document.Root.Children.Count);
        Assert.Equal("Hello", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("Middle", state.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal("World", state.Document.Root.Children[2].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 2), state.Selection!.Start);
        Assert.Equal(new DocumentPosition(new NodePath(2), 3), state.Selection.End);
    }

    [Fact]
    public void PasteClonedBlocksGetFreshIdsAndPreserveChildrenOnEveryPaste()
    {
        var rich = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("A"),
            new Node(
                BlockTypes.Table,
                children: [new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("Cell"))]));
        var document = ClipboardTestHelpers.Page(ClipboardTestHelpers.Paragraph("Base"));
        var state = ClipboardTestHelpers.Caret(document, new NodePath(0), 4);

        Assert.True(ClipboardCommands.Paste(state, new ClipboardPayload("A\nCell", rich)));
        Assert.Equal(3, state.Document.Root.Children.Count);
        Assert.Equal("Base", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("A", state.Document.Root.Children[1].Delta!.PlainText);
        var firstTable = state.Document.Root.Children[2];
        Assert.Equal(BlockTypes.Table, firstTable.Type);
        Assert.Equal("Cell", Assert.Single(firstTable.Children).Delta!.PlainText);
        var firstParagraphId = state.Document.Root.Children[1].Id;
        var firstTableId = firstTable.Id;
        var firstCellId = firstTable.Children[0].Id;
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2, 0), 4)),
            state.Selection);

        var secondState = new EditorState(
            state.Document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 4)));
        Assert.True(ClipboardCommands.Paste(secondState, new ClipboardPayload("A\nCell", rich)));
        Assert.Equal(5, secondState.Document.Root.Children.Count);
        var secondParagraphId = secondState.Document.Root.Children[1].Id;
        var secondTable = secondState.Document.Root.Children[2];
        var secondTableId = secondTable.Id;
        var secondCellId = secondTable.Children[0].Id;
        Assert.Equal("Cell", Assert.Single(secondTable.Children).Delta!.PlainText);
        Assert.NotEqual(firstParagraphId, secondParagraphId);
        Assert.NotEqual(firstTableId, secondTableId);
        Assert.NotEqual(firstCellId, secondCellId);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2, 0), 4)),
            secondState.Selection);

        var allIds = secondState.Document.Enumerate().Select(entry => entry.Node.Id).ToArray();
        Assert.Equal(allIds.Length, allIds.Distinct().Count());
    }

    [Fact]
    public void PasteNonTextRichBlockSplitsCurrentBlockAndHandlesMissingSelectionAtRoot()
    {
        var dividerRich = ClipboardTestHelpers.Page(new Node(BlockTypes.Divider));
        var document = ClipboardTestHelpers.Page(ClipboardTestHelpers.Paragraph("Hello"));
        var state = ClipboardTestHelpers.Caret(document, new NodePath(0), 2);

        Assert.True(ClipboardCommands.Paste(state, new ClipboardPayload("", dividerRich)));

        Assert.Equal(3, state.Document.Root.Children.Count);
        Assert.Equal("He", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(BlockTypes.Divider, state.Document.Root.Children[1].Type);
        Assert.Null(state.Document.Root.Children[1].Delta);
        Assert.Equal("llo", state.Document.Root.Children[2].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            state.Selection);

        var noSelectionDocument = ClipboardTestHelpers.Page(new Node(BlockTypes.Divider));
        var noSelectionState = new EditorState(noSelectionDocument);
        Assert.Null(noSelectionState.Selection);
        var paragraphRich = ClipboardTestHelpers.Page(ClipboardTestHelpers.Paragraph("Hi"));
        Assert.True(ClipboardCommands.Paste(noSelectionState, new ClipboardPayload("Hi", paragraphRich)));
        Assert.Equal(2, noSelectionState.Document.Root.Children.Count);
        Assert.Equal(BlockTypes.Divider, noSelectionState.Document.Root.Children[0].Type);
        Assert.Equal("Hi", noSelectionState.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 2)),
            noSelectionState.Selection);
    }

    [Fact]
    public void PasteCustomRegistryContainerKeepsNormalizedEmptyTextDeltas()
    {
        var registry = BlockRegistry.CreateDefault();
        registry.Register(new BlockDefinition
        {
            Type = "panel",
            IsContainer = true,
            AllowsChildren = true,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        registry.Register(new BlockDefinition
        {
            Type = "card",
            IsTextBlock = true,
            AllowsChildren = true,
            EnterMode = EnterMode.SplitTextBlock,
            ContinuationType = "card",
        });
        var rich = ClipboardTestHelpers.Page(
            new Node(
                "panel",
                ClipboardTestHelpers.Attrs(("gap", 8)),
                children:
                [
                    new Node("card", ClipboardTestHelpers.Attrs(("tone", "info"))),
                    new Node("card", delta: TextDelta.FromPlainText("Second")),
                ]));
        var document = ClipboardTestHelpers.Page(new Node(BlockTypes.Paragraph, delta: TextDelta.Empty));
        var state = ClipboardTestHelpers.Caret(document, new NodePath(0), 0, registry);

        Assert.True(ClipboardCommands.Paste(state, new ClipboardPayload("Second", rich)));

        var panel = Assert.Single(state.Document.Root.Children);
        Assert.Equal("panel", panel.Type);
        Assert.Equal(8, panel.Attributes.GetInt("gap"));
        Assert.Null(panel.Delta);
        Assert.Equal(2, panel.Children.Count);
        var emptyCard = panel.Children[0];
        Assert.Equal("card", emptyCard.Type);
        Assert.True(emptyCard.IsTextBlock);
        Assert.Equal(TextDelta.Empty, emptyCard.Delta);
        Assert.Equal("info", emptyCard.Attributes.GetString("tone"));
        Assert.Equal("Second", panel.Children[1].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1), 6)),
            state.Selection);
    }

    [Fact]
    public void PasteCopiedMultiBlockPayloadPreservesInlineFormattingAndSelection()
    {
        var boldItalic = ClipboardTestHelpers.Attrs(
            (InlineKeys.Bold, true),
            (InlineKeys.Italic, true));
        var source = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph(("Alpha ", null), ("Beta", boldItalic)),
            new Node(
                BlockTypes.Heading,
                ClipboardTestHelpers.Attrs((AttributeKeys.Level, 3)),
                TextDelta.FromPlainText("Title")));
        var copied = ClipboardCommands.Copy(ClipboardTestHelpers.State(
            source,
            new NodePath(0),
            0,
            new NodePath(1),
            5));
        Assert.NotNull(copied);
        Assert.Equal("Alpha Beta\nTitle", copied.PlainText);
        var sourceParagraphId = source.Root.Children[0].Id;

        var target = ClipboardTestHelpers.Page(ClipboardTestHelpers.Paragraph("end"));
        var state = ClipboardTestHelpers.Caret(target, new NodePath(0), 3);
        Assert.True(ClipboardCommands.Paste(state, copied));

        Assert.Equal(3, state.Document.Root.Children.Count);
        Assert.Equal("end", state.Document.Root.Children[0].Delta!.PlainText);
        var pastedParagraph = state.Document.Root.Children[1];
        Assert.Equal("Alpha Beta", pastedParagraph.Delta!.PlainText);
        Assert.Equal(2, pastedParagraph.Delta.Runs.Count);
        Assert.Equal("Alpha ", pastedParagraph.Delta.Runs[0].Text);
        Assert.Equal("Beta", pastedParagraph.Delta.Runs[1].Text);
        Assert.True(pastedParagraph.Delta.Runs[1].Attributes.GetBool(InlineKeys.Bold));
        Assert.True(pastedParagraph.Delta.Runs[1].Attributes.GetBool(InlineKeys.Italic));
        Assert.NotEqual(sourceParagraphId, pastedParagraph.Id);

        var pastedHeading = state.Document.Root.Children[2];
        Assert.Equal(BlockTypes.Heading, pastedHeading.Type);
        Assert.Equal(3, pastedHeading.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal("Title", pastedHeading.Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 5)),
            state.Selection);
    }
}
