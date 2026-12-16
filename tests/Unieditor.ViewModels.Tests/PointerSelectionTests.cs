using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class PointerSelectionTests
{
    [Fact]
    public void SetCaretClampsOffsetsAndFallsBackForInvalidPaths()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("abc"), TestHelpers.Paragraph("de")),
            new NodePath(1),
            0);
        var editor = new EditorViewModel(state);

        editor.SetCaret(new DocumentPosition(new NodePath(1), 99));

        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 2)), state.Selection);
        var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
        Assert.True(second.HasCaret);
        Assert.Equal(2, second.CaretOffset);
        Assert.Equal(2, second.SelectionStart);
        Assert.Equal(2, second.SelectionEnd);

        editor.SetCaret(new DocumentPosition(new NodePath(99), 5));

        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)), state.Selection);
        var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        Assert.True(first.HasCaret);
        Assert.Equal(0, first.CaretOffset);
        Assert.False(second.HasCaret);
        Assert.Equal(-1, second.CaretOffset);
    }

    [Fact]
    public void SetSelectionNormalizesRangesAndNullClearsOverlays()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("abcdef")),
            new NodePath(0),
            0);
        var editor = new EditorViewModel(state);
        var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);

        editor.SetSelection(new DocumentSelection(new NodePath(0), 4, 1));

        Assert.Equal(new DocumentSelection(new NodePath(0), 1, 4), state.Selection);
        Assert.Equal(1, block.SelectionStart);
        Assert.Equal(4, block.SelectionEnd);
        Assert.False(block.HasCaret);
        Assert.Equal(-1, block.CaretOffset);

        editor.SetSelection(null);

        Assert.Null(state.Selection);
        Assert.Equal(-1, block.SelectionStart);
        Assert.Equal(-1, block.SelectionEnd);
        Assert.False(block.HasCaret);
        Assert.Equal(-1, block.CaretOffset);
    }

    [Fact]
    public void BeginSelectionAndExtendSelectionToTrackAnchorAndFocus()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("abcdef")),
            new NodePath(0),
            0);
        var editor = new EditorViewModel(state);

        editor.BeginSelection(new DocumentPosition(new NodePath(0), 1));
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)), state.Selection);

        editor.ExtendSelectionTo(new DocumentPosition(new NodePath(0), 4));
        Assert.Equal(new DocumentSelection(new NodePath(0), 1, 4), state.Selection);
        Assert.Equal(new DocumentPosition(new NodePath(0), 1), state.SelectionAnchor);

        editor.ExtendSelectionTo(new DocumentPosition(new NodePath(0), 0));
        Assert.Equal(new DocumentSelection(new NodePath(0), 0, 1), state.Selection);
        Assert.Equal(new DocumentPosition(new NodePath(0), 1), state.SelectionAnchor);
    }

    [Fact]
    public void SelectWordAtSelectsWordOrGraphemeAndIgnoresNonText()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(
                TestHelpers.Paragraph("hello world"),
                TestHelpers.NonTextBlock(BlockTypes.Divider)),
            new NodePath(0),
            0);
        var editor = new EditorViewModel(state);

        editor.SelectWordAt(new DocumentPosition(new NodePath(0), 8));

        Assert.Equal(new DocumentSelection(new NodePath(0), 6, 11), state.Selection);

        editor.SelectWordAt(new DocumentPosition(new NodePath(0), 2));

        Assert.Equal(new DocumentSelection(new NodePath(0), 0, 5), state.Selection);

        editor.SelectWordAt(new DocumentPosition(new NodePath(0), 5));

        Assert.Equal(new DocumentSelection(new NodePath(0), 5, 6), state.Selection);

        editor.SetCaret(new DocumentPosition(new NodePath(0), 2));
        editor.SelectWordAt(new DocumentPosition(new NodePath(1), 0));

        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)), state.Selection);
    }

    [Fact]
    public void SelectWordAtReturnsSingleGraphemeForPunctuation()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("a-b")),
            new NodePath(0),
            0);
        var editor = new EditorViewModel(state);

        editor.SelectWordAt(new DocumentPosition(new NodePath(0), 1));

        Assert.Equal(new DocumentSelection(new NodePath(0), 1, 2), state.Selection);
    }

    [Fact]
    public void SelectBlockAtSelectsWholeBlockTextAndIgnoresNonText()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(
                TestHelpers.Paragraph("abc"),
                TestHelpers.NonTextBlock(BlockTypes.Divider),
                TestHelpers.Paragraph(string.Empty)),
            new NodePath(0),
            2);
        var editor = new EditorViewModel(state);

        editor.SelectBlockAt(new DocumentPosition(new NodePath(0), 2));

        Assert.Equal(new DocumentSelection(new NodePath(0), 0, 3), state.Selection);
        var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        Assert.Equal(0, block.SelectionStart);
        Assert.Equal(3, block.SelectionEnd);
        Assert.False(block.HasCaret);

        editor.SelectBlockAt(new DocumentPosition(new NodePath(1), 0));

        Assert.Equal(new DocumentSelection(new NodePath(0), 0, 3), state.Selection);

        editor.SelectBlockAt(new DocumentPosition(new NodePath(2), 0));

        Assert.Equal(new DocumentSelection(new NodePath(2), 0, 0), state.Selection);
        Assert.True(state.Selection!.IsCollapsed);
    }

    [Fact]
    public void SelectionOperationsOnDocumentWithoutTextBlocksClearSelection()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.NonTextBlock(BlockTypes.Divider)),
            new NodePath(0),
            0);
        Assert.Null(state.Selection);
        var editor = new EditorViewModel(state);

        editor.SetCaret(new DocumentPosition(new NodePath(0), 0));

        Assert.Null(state.Selection);
    }
}
