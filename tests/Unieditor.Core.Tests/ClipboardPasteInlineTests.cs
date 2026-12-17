using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ClipboardPasteInlineTests
{
    private static readonly Document RichBoldParagraph = ClipboardTestHelpers.Page(
        ClipboardTestHelpers.TextNode(
            BlockTypes.Paragraph,
            ("Hi ", null),
            ("bold", ClipboardTestHelpers.Attrs((InlineKeys.Bold, true)))));

    [Fact]
    public void PasteSingleRichTextBlockInsertsInlineRunsWithPastedAttributes()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello World"));
        var state = ClipboardTestHelpers.Caret(document, new NodePath(0), 5);
        var payload = new ClipboardPayload("plain fallback", RichBoldParagraph);

        Assert.True(ClipboardCommands.Paste(state, payload));

        Assert.Single(state.Document.Root.Children);
        var block = state.Document.Root.Children[0];
        Assert.Equal("HelloHi bold World", block.Delta!.PlainText);
        var runs = block.Delta.Runs;
        Assert.Equal(3, runs.Count);
        Assert.Equal("HelloHi ", runs[0].Text);
        Assert.False(runs[0].Attributes.ContainsKey(InlineKeys.Bold));
        Assert.Equal("bold", runs[1].Text);
        Assert.True(runs[1].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal(" World", runs[2].Text);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 12)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
        Assert.Equal(document.Root.Children[0].Id, block.Id);

        Assert.True(state.Undo());
        Assert.Equal("Hello World", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.True(state.Redo());
        Assert.Equal("HelloHi bold World", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 12)),
            state.Selection);
    }

    [Fact]
    public void PasteSingleRichTextBlockReplacesSelectionPreservingPastedRunAttributes()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello World"));
        var state = ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            2,
            new NodePath(0),
            8);
        var rich = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.TextNode(
                BlockTypes.Paragraph,
                ("X", ClipboardTestHelpers.Attrs((InlineKeys.Italic, true)))));

        Assert.True(ClipboardCommands.Paste(state, new ClipboardPayload("ignored", rich)));

        var block = Assert.Single(state.Document.Root.Children);
        Assert.Equal("HeXrld", block.Delta!.PlainText);
        Assert.Equal(3, block.Delta.Runs.Count);
        var pastedRun = block.Delta.Runs[1];
        Assert.Equal("X", pastedRun.Text);
        Assert.True(pastedRun.Attributes.GetBool(InlineKeys.Italic));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 3)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void PasteSingleRichTextBlockDeletesCrossBlockSelectionBeforeInsertingInline()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello"),
            ClipboardTestHelpers.Paragraph("World"));
        var state = ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            2,
            new NodePath(1),
            3);
        var rich = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.TextNode(
                BlockTypes.Paragraph,
                ("XY", ClipboardTestHelpers.Attrs((InlineKeys.Bold, true)))));

        Assert.True(ClipboardCommands.Paste(state, new ClipboardPayload("XY", rich)));

        var block = Assert.Single(state.Document.Root.Children);
        Assert.Equal("HeXYld", block.Delta!.PlainText);
        Assert.Equal(3, block.Delta.Runs.Count);
        Assert.Equal("He", block.Delta.Runs[0].Text);
        Assert.Equal("XY", block.Delta.Runs[1].Text);
        Assert.True(block.Delta.Runs[1].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal("ld", block.Delta.Runs[2].Text);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 4)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(state.Undo());
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal("Hello", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("World", state.Document.Root.Children[1].Delta!.PlainText);
    }

    [Fact]
    public void PasteSingleRichTextBlockPreservesSpecialCharactersAndRunAttributes()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("ab"));
        var state = ClipboardTestHelpers.Caret(document, new NodePath(0), 1);
        var rich = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.TextNode(
                BlockTypes.Paragraph,
                ("Z & <ok>", ClipboardTestHelpers.Attrs((InlineKeys.Underline, true)))));

        Assert.True(ClipboardCommands.Paste(state, new ClipboardPayload("Z & <ok>", rich)));

        var block = state.Document.Root.Children[0];
        Assert.Equal("aZ & <ok>b", block.Delta!.PlainText);
        Assert.Equal(3, block.Delta.Runs.Count);
        Assert.Equal("Z & <ok>", block.Delta.Runs[1].Text);
        Assert.True(block.Delta.Runs[1].Attributes.GetBool(InlineKeys.Underline));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 9)),
            state.Selection);
    }
}
