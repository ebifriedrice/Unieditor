using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ClipboardCutTests
{
    [Fact]
    public void CutRemovesSelectionInOneStructuralStepAndMatchesCopyPayload()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello"),
            ClipboardTestHelpers.Paragraph("World"));
        var cutState = ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            2,
            new NodePath(1),
            3);
        var copyState = ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            2,
            new NodePath(1),
            3);

        var expected = ClipboardCommands.Copy(copyState);
        var payload = ClipboardCommands.Cut(cutState);

        Assert.NotNull(expected);
        Assert.NotNull(payload);
        Assert.Equal(expected.PlainText, payload.PlainText);
        Assert.NotNull(expected.RichDocument);
        Assert.NotNull(payload.RichDocument);
        Assert.Equal(expected.RichDocument.Root.Type, payload.RichDocument.Root.Type);
        Assert.Equal(expected.RichDocument.Root.Children, payload.RichDocument.Root.Children);
        Assert.Equal("llo\nWor", payload.PlainText);

        Assert.Single(cutState.Document.Root.Children);
        Assert.Equal("Held", cutState.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            cutState.Selection);
        Assert.Equal(1, cutState.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, cutState.History.UndoEntries[^1].Kind);

        Assert.True(cutState.Undo());
        Assert.Equal("Hello", cutState.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("World", cutState.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 2), cutState.Selection!.Start);
        Assert.Equal(new DocumentPosition(new NodePath(1), 3), cutState.Selection.End);

        Assert.True(cutState.Redo());
        Assert.Single(cutState.Document.Root.Children);
        Assert.Equal("Held", cutState.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            cutState.Selection);
    }

    [Fact]
    public void CutRemovesCoveredNonTextBlocksAndReturnsTheirRichPayload()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello"),
            new Node(BlockTypes.Divider),
            ClipboardTestHelpers.Paragraph("World"));
        var state = ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            2,
            new NodePath(2),
            1);

        var payload = ClipboardCommands.Cut(state);

        Assert.NotNull(payload);
        Assert.Equal("llo\nW", payload.PlainText);
        var rich = ClipboardTestHelpers.Rich(payload);
        Assert.Equal(3, rich.Root.Children.Count);
        Assert.Equal(BlockTypes.Divider, rich.Root.Children[1].Type);
        Assert.Single(state.Document.Root.Children);
        Assert.Equal("Heorld", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void CutReturnsNullAndLeavesHistoryUntouchedWhenNothingIsSelected()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello"),
            ClipboardTestHelpers.Paragraph("World"));

        var collapsed = ClipboardTestHelpers.Caret(document, new NodePath(0), 1);
        Assert.Null(ClipboardCommands.Cut(collapsed));
        Assert.Same(document, collapsed.Document);
        Assert.Equal(0, collapsed.History.UndoCount);

        var unselected = new EditorState(document);
        Assert.Null(ClipboardCommands.Cut(unselected));
        Assert.Equal(0, unselected.History.UndoCount);

        var zeroWidth = ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            5,
            new NodePath(1),
            0);
        Assert.Null(ClipboardCommands.Cut(zeroWidth));
        Assert.Same(document, zeroWidth.Document);
        Assert.Equal(0, zeroWidth.History.UndoCount);
    }
}
