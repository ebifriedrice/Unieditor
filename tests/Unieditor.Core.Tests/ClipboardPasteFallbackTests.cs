using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ClipboardPasteFallbackTests
{
    [Fact]
    public void PastePlainSingleLineInsertsInlineAndReplacesSelection()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello World"));
        var state = ClipboardTestHelpers.Caret(document, new NodePath(0), 5);

        Assert.True(ClipboardCommands.Paste(state, new ClipboardPayload("XY")));

        Assert.Equal("HelloXY World", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 7)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Typing, state.History.UndoEntries[^1].Kind);
        Assert.True(state.Undo());
        Assert.Equal("Hello World", state.Document.Root.Children[0].Delta!.PlainText);

        var replaceDocument = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello"));
        var replaceState = ClipboardTestHelpers.State(
            replaceDocument,
            new NodePath(0),
            1,
            new NodePath(0),
            4);
        Assert.True(ClipboardCommands.Paste(replaceState, new ClipboardPayload("new")));
        Assert.Equal("Hnewo", replaceState.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 4)),
            replaceState.Selection);
        Assert.Equal(HistoryKind.Structural, replaceState.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void PastePlainMultilineNormalizesCrLfAndCreatesParagraphs()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello World"));
        var state = ClipboardTestHelpers.Caret(document, new NodePath(0), 5);

        Assert.True(ClipboardCommands.Paste(state, new ClipboardPayload("One\r\nTwo\rThree")));

        Assert.Equal(3, state.Document.Root.Children.Count);
        Assert.Equal("HelloOne", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("Two", state.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal("Three World", state.Document.Root.Children[2].Delta!.PlainText);
        Assert.All(
            state.Document.Root.Children,
            child => Assert.DoesNotContain('\r', child.Delta!.PlainText));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 5)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(state.Undo());
        var restored = Assert.Single(state.Document.Root.Children);
        Assert.Equal("Hello World", restored.Delta!.PlainText);
    }

    [Fact]
    public void PasteMalformedOrEmptyRichXmlFallsBackToPlainText()
    {
        string[] malformed =
        [
            "not xml",
            """<uneditor version="1"><document><page><unknown/></page></document></uneditor>""",
            """<uneditor version="1"><document/></uneditor>""",
        ];

        foreach (var rich in malformed)
        {
            var document = ClipboardTestHelpers.Page(
                ClipboardTestHelpers.Paragraph("Hello"));
            var state = ClipboardTestHelpers.Caret(document, new NodePath(0), 5);

            Assert.True(ClipboardCommands.Paste(state, new ClipboardPayload("Fallback", rich)));

            Assert.Equal("HelloFallback", state.Document.Root.Children[0].Delta!.PlainText);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 13)),
                state.Selection);
        }
    }

    [Fact]
    public void PasteRichSingleBlockDocumentUsesFirstNodeAsPastedBlock()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello"));
        var state = ClipboardTestHelpers.Caret(document, new NodePath(0), 5);
        const string xml = """
            <uneditor version="1"><document><paragraph><text bold="true">Bare</text></paragraph></document></uneditor>
            """;

        Assert.True(ClipboardCommands.Paste(state, new ClipboardPayload("Bare", xml)));

        var block = Assert.Single(state.Document.Root.Children);
        Assert.Equal("HelloBare", block.Delta!.PlainText);
        Assert.True(block.Delta.Runs[1].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 9)),
            state.Selection);
    }

    [Fact]
    public void PasteEmptyPayloadsAreNoOpsWithoutHistory()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello"));
        var state = ClipboardTestHelpers.Caret(document, new NodePath(0), 2);

        Assert.False(ClipboardCommands.Paste(state, null));
        Assert.False(ClipboardCommands.Paste(state, new ClipboardPayload(string.Empty)));
        Assert.False(ClipboardCommands.Paste(state, new ClipboardPayload(string.Empty, "   ")));
        Assert.False(ClipboardCommands.Paste(
            state,
            new ClipboardPayload(string.Empty, """<uneditor version="1"><document><page/></document></uneditor>""")));
        Assert.False(ClipboardCommands.Paste(
            state,
            new ClipboardPayload(string.Empty, """<uneditor version="1"><document><page><paragraph/></page></document></uneditor>""")));

        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            state.Selection);
    }
}
