using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class InputSessionReplaceTests
{
    private static EditorState State(params string[] texts)
    {
        var blocks = texts.Select(InputTestHelpers.Paragraph).ToArray();
        return new EditorState(InputTestHelpers.Page(blocks));
    }

    [Fact]
    public void ReplaceInlineRangeUsesStructuralHistoryAndRefreshesText()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("Hello")),
            0);
        var session = new InputSession(state);

        Assert.True(session.Replace(1, 3, "XY", isComposing: false));

        Assert.Equal("HXYo", session.Text);
        Assert.Equal("HXYo", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 3)), state.Selection);
        Assert.Equal(3, session.SelectionStart);
        Assert.Equal(3, session.SelectionEnd);
        Assert.Null(state.Composition);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(session.Replace(1, 2, "ell", isComposing: false));
        Assert.Equal("Hello", session.Text);
        Assert.Equal("Hello", state.Document.Root.Children[0].Delta!.PlainText);
    }

    [Fact]
    public void ReplaceCollapsedInsertionUsesTypingHistory()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("Hello")),
            2);
        var session = new InputSession(state);

        Assert.True(session.Replace(2, 0, "XX", isComposing: false));

        Assert.Equal("HeXXllo", session.Text);
        Assert.Equal("HeXXllo", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 4), state.Selection!.Start);
        Assert.Equal(HistoryKind.Typing, state.History.UndoEntries[^1].Kind);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal("Hello", state.Document.Root.Children[0].Delta!.PlainText);
        session.Refresh();
        Assert.Equal("Hello", session.Text);
    }

    [Fact]
    public void ReplaceCrossBlockRangeDeletesIntermediateTextAndMergesSurvivors()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(
                InputTestHelpers.Paragraph("Hello"),
                InputTestHelpers.Paragraph("World")),
            2);
        var session = new InputSession(state);
        Assert.Equal("Hello\nWorld", session.Text);

        Assert.True(session.Replace(2, 8, "X", isComposing: false));

        Assert.Equal("HeXd", session.Text);
        var block = Assert.Single(state.Document.Root.Children);
        Assert.Equal(BlockTypes.Paragraph, block.Type);
        Assert.Equal("HeXd", block.Delta!.PlainText);
        Assert.Equal("HeXd", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 3), state.Selection!.Start);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal("Hello", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("World", state.Document.Root.Children[1].Delta!.PlainText);
        session.Refresh();
        Assert.Equal("Hello\nWorld", session.Text);
    }

    [Fact]
    public void ReplaceSeparatorOnlyDeletesAcrossBlocksAndMergesIntoOneBlock()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(
                InputTestHelpers.Paragraph("Hello"),
                InputTestHelpers.Paragraph("World")),
            0);
        var session = new InputSession(state);

        Assert.True(session.Replace(5, 1, string.Empty, isComposing: false));

        Assert.Equal("HelloWorld", session.Text);
        var merged = Assert.Single(state.Document.Root.Children);
        Assert.Equal("HelloWorld", merged.Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 5)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal("Hello", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("World", state.Document.Root.Children[1].Delta!.PlainText);
    }

    [Fact]
    public void ReplaceSeparatorWithTextMergesPrefixTextAndSuffix()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(
                InputTestHelpers.Paragraph("Hello"),
                InputTestHelpers.Paragraph("World")),
            0);
        var session = new InputSession(state);

        Assert.True(session.Replace(5, 1, "X", isComposing: false));

        Assert.Equal("HelloXWorld", session.Text);
        var merged = Assert.Single(state.Document.Root.Children);
        Assert.Equal("HelloXWorld", merged.Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 6)),
            state.Selection);
    }

    [Fact]
    public void ReplaceRangeEndingAtNextBlockStartJoinsPrefixWithNextBlock()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(
                InputTestHelpers.Paragraph("Hello"),
                InputTestHelpers.Paragraph("World")),
            0);
        var session = new InputSession(state);

        Assert.True(session.Replace(2, 4, "X", isComposing: false));

        Assert.Equal("HeXWorld", session.Text);
        var merged = Assert.Single(state.Document.Root.Children);
        Assert.Equal("HeXWorld", merged.Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 3)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.True(state.Undo());
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal("Hello", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("World", state.Document.Root.Children[1].Delta!.PlainText);
    }

    [Fact]
    public void ReplaceBoundaryAcrossMiddleBlockMergesFirstAndLastBlocks()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(
                InputTestHelpers.Paragraph("A"),
                InputTestHelpers.Paragraph("B"),
                InputTestHelpers.Paragraph("C")),
            0);
        var session = new InputSession(state);
        Assert.Equal("A\nB\nC", session.Text);

        Assert.True(session.Replace(1, 3, "X", isComposing: false));

        Assert.Equal("AXC", session.Text);
        var merged = Assert.Single(state.Document.Root.Children);
        Assert.Equal("AXC", merged.Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            state.Selection);
    }

    [Fact]
    public void ReplaceBoundaryWithMultilineTextMergesLastInsertedLineWithNextBlock()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(
                InputTestHelpers.Paragraph("Hello"),
                InputTestHelpers.Paragraph("World")),
            0);
        var session = new InputSession(state);

        Assert.True(session.Replace(2, 4, "X\nY", isComposing: false));

        Assert.Equal("HeX\nYWorld", session.Text);
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal("HeX", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("YWorld", state.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 1)),
            state.Selection);
    }

    [Fact]
    public void ReplaceBoundaryBetweenParentAndChildMergesChildIntoParent()
    {
        var child = InputTestHelpers.Paragraph("C");
        var parent = new Node(
            BlockTypes.BulletedList,
            delta: TextDelta.FromPlainText("P"),
            children: [child]);
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(parent, InputTestHelpers.Paragraph("B")),
            0);
        var session = new InputSession(state);
        Assert.Equal("P\nC\nB", session.Text);

        Assert.True(session.Replace(1, 1, "X", isComposing: false));

        Assert.Equal("PXC\nB", session.Text);
        var root = state.Document.Root;
        Assert.Equal(2, root.Children.Count);
        var mergedParent = root.Children[0];
        Assert.Equal(BlockTypes.BulletedList, mergedParent.Type);
        Assert.Equal("PXC", mergedParent.Delta!.PlainText);
        Assert.Empty(mergedParent.Children);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            state.Selection);
    }

    [Fact]
    public void ReplacePreservesAttributesOfNextBlockWhenJoiningAtBoundary()
    {
        var italic = InputTestHelpers.Attrs((InlineKeys.Italic, true));
        var next = InputTestHelpers.Paragraph(("World", italic));
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("Hello"), next),
            0);
        var session = new InputSession(state);

        Assert.True(session.Replace(2, 4, "X", isComposing: false));

        var delta = state.Document.Root.Children[0].Delta!;
        Assert.Equal("HeXWorld", delta.PlainText);
        Assert.Equal("World", delta.Runs[^1].Text);
        Assert.True(delta.Runs[^1].Attributes.GetBool(InlineKeys.Italic));
    }

    [Fact]
    public void InsertionAtSeparatorAndBlockBoundaryKeepsBlocksSeparate()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(
                InputTestHelpers.Paragraph("A"),
                InputTestHelpers.Paragraph("B")),
            0);
        var session = new InputSession(state);
        Assert.Equal("A\nB", session.Text);

        Assert.True(session.Replace(1, 0, "X", isComposing: false));
        Assert.Equal("AX\nB", session.Text);
        Assert.Equal(2, state.Document.Root.Children.Count);

        session.Refresh();
        Assert.Equal("AX\nB", session.Text);
        Assert.True(session.Replace(3, 0, "Y", isComposing: false));
        Assert.Equal("AX\nYB", session.Text);
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal("AX", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("YB", state.Document.Root.Children[1].Delta!.PlainText);
    }

    [Fact]
    public void ReplaceComposingRangeSetsCompositionWithinOneBlockAndClearsOnNonComposingReplace()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("Hello")),
            0);
        var session = new InputSession(state);

        Assert.True(session.Replace(1, 2, "ab", isComposing: true));

        Assert.Equal("Hablo", session.Text);
        Assert.Equal(HistoryKind.Composition, state.History.UndoEntries[^1].Kind);
        Assert.Equal(new CompositionRange(new NodePath(0), 1, 2), state.Composition);
        Assert.True(session.IsComposing);
        Assert.Equal(1, session.PreeditStart);
        Assert.Equal(2, session.PreeditLength);
        Assert.Equal(1, state.History.UndoCount);
        Assert.True(state.History.IsGroupOpen);

        Assert.True(session.Replace(1, 2, "c", isComposing: true));
        Assert.Equal("Hclo", session.Text);
        Assert.Equal(new CompositionRange(new NodePath(0), 1, 1), state.Composition);
        Assert.Equal(1, session.PreeditLength);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(session.Replace(2, 1, "Z", isComposing: false));
        Assert.Equal("HcZo", session.Text);
        Assert.Null(state.Composition);
        Assert.False(session.IsComposing);
        Assert.Equal(-1, session.PreeditStart);
        Assert.Equal(0, session.PreeditLength);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
        Assert.Equal(2, state.History.UndoCount);
    }

    [Fact]
    public void ReplaceComposingMultilineClearsCompositionState()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("Hello")),
            0);
        var session = new InputSession(state);

        Assert.True(session.Replace(2, 0, "A\nB", isComposing: true));

        Assert.Equal("HeA\nBllo", session.Text);
        Assert.Null(state.Composition);
        Assert.True(session.IsComposing);
        Assert.Equal(2, session.PreeditStart);
        Assert.Equal(3, session.PreeditLength);
        Assert.Equal(HistoryKind.Composition, state.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void ReplaceHandlesSurrogatePairsByUtf16Offsets()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("a😀b")),
            0);
        var session = new InputSession(state);
        Assert.Equal(4, session.Text.Length);

        Assert.True(session.Replace(1, 2, "X", isComposing: false));
        Assert.Equal("aXb", session.Text);
        Assert.Equal(2, state.Selection!.Start.Offset);

        Assert.True(session.Replace(1, 0, "😀", isComposing: true));
        Assert.Equal("a😀Xb", session.Text);
        Assert.Equal(new CompositionRange(new NodePath(0), 1, 2), state.Composition);
        Assert.Equal(1, session.PreeditStart);
        Assert.Equal(2, session.PreeditLength);
    }

    [Fact]
    public void ReplaceNoOpsSafelyWithoutHistoryOrTextBlocks()
    {
        var document = new Document(new Node(BlockTypes.Page, children: [new Node(BlockTypes.Divider)]));
        var state = new EditorState(document);
        var session = new InputSession(state);

        Assert.False(session.Replace(0, 0, "x", isComposing: false));
        Assert.False(session.Replace(0, 0, "x", isComposing: true));
        Assert.False(session.Replace(0, 5, string.Empty, isComposing: false));
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal(string.Empty, session.Text);

        var normal = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("Hello")),
            0);
        var normalSession = new InputSession(normal);
        Assert.False(normalSession.Replace(0, 0, string.Empty, isComposing: false));
        Assert.Equal(0, normal.History.UndoCount);
        Assert.Equal("Hello", normalSession.Text);
    }

    [Fact]
    public void ReplaceEmptyComposingTextClearsActiveCompositionRange()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("Hello")),
            0);
        var session = new InputSession(state);
        Assert.True(session.Replace(1, 0, "n", isComposing: true));
        Assert.NotNull(state.Composition);
        Assert.True(session.IsComposing);
        Assert.Equal(1, state.History.UndoCount);

        Assert.False(session.Replace(2, 0, string.Empty, isComposing: true));
        Assert.Null(state.Composition);
        Assert.False(session.IsComposing);
        Assert.Equal("Hnello", session.Text);
        Assert.Equal(1, state.History.UndoCount);
    }
}
