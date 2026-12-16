using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class SelectionOverlayTests
{
    [Fact]
    public void CollapsedCaretMarksOnlyOwningTextBlock()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(
                TestHelpers.Paragraph("abc"),
                TestHelpers.NonTextBlock(BlockTypes.Divider),
                TestHelpers.Paragraph("def")),
            new NodePath(0),
            1);
        var editor = new EditorViewModel(state);

        var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var divider = Assert.IsType<DividerBlockViewModel>(editor.Blocks[1]);
        var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);

        Assert.Equal(1, first.SelectionStart);
        Assert.Equal(1, first.SelectionEnd);
        Assert.Equal(1, first.CaretOffset);
        Assert.True(first.HasCaret);

        Assert.Equal(-1, second.SelectionStart);
        Assert.Equal(-1, second.SelectionEnd);
        Assert.Equal(-1, second.CaretOffset);
        Assert.False(second.HasCaret);
        Assert.False(divider.IsTextBlock);

        editor.SetCaret(new DocumentPosition(new NodePath(2), 2));

        Assert.Equal(-1, first.SelectionStart);
        Assert.Equal(-1, first.SelectionEnd);
        Assert.False(first.HasCaret);
        Assert.Equal(2, second.SelectionStart);
        Assert.Equal(2, second.SelectionEnd);
        Assert.Equal(2, second.CaretOffset);
        Assert.True(second.HasCaret);
    }

    [Fact]
    public void RangeSelectionProjectsSlicesAcrossNestedBlocksAndSkipsNonText()
    {
        var nested = TestHelpers.Paragraph("xyz");
        var parent = new Node(
            BlockTypes.Paragraph,
            delta: Unieditor.Core.Text.TextDelta.FromPlainText("def"),
            children: [nested]);
        var document = TestHelpers.Page(
            TestHelpers.Paragraph("abc"),
            TestHelpers.NonTextBlock(BlockTypes.Divider),
            TestHelpers.Paragraph(string.Empty),
            parent,
            TestHelpers.Paragraph("outside"));
        var state = TestHelpers.Ranged(
            document,
            new NodePath(0),
            1,
            new NodePath(3, 0),
            2);
        var editor = new EditorViewModel(state);

        var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var empty = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
        var parentBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[3]);
        var nestedBlock = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(parentBlock.Children));
        var outside = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[4]);

        Assert.Equal(1, first.SelectionStart);
        Assert.Equal(3, first.SelectionEnd);
        Assert.False(first.HasCaret);
        Assert.Equal(-1, first.CaretOffset);

        Assert.Equal(0, empty.SelectionStart);
        Assert.Equal(0, empty.SelectionEnd);
        Assert.False(empty.HasCaret);
        Assert.Equal(-1, empty.CaretOffset);

        Assert.Equal(0, parentBlock.SelectionStart);
        Assert.Equal(3, parentBlock.SelectionEnd);
        Assert.False(parentBlock.HasCaret);
        Assert.Equal(-1, parentBlock.CaretOffset);

        Assert.Equal(0, nestedBlock.SelectionStart);
        Assert.Equal(2, nestedBlock.SelectionEnd);
        Assert.False(nestedBlock.HasCaret);
        Assert.Equal(-1, nestedBlock.CaretOffset);

        Assert.Equal(-1, outside.SelectionStart);
        Assert.Equal(-1, outside.SelectionEnd);
        Assert.False(outside.HasCaret);
        Assert.Equal(-1, outside.CaretOffset);
    }

    [Fact]
    public void SelectionOverlaysUpdateOnSelectionChangeAndClearForNullSelection()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("abc"), TestHelpers.Paragraph("def")),
            new NodePath(0),
            1);
        var editor = new EditorViewModel(state);
        var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);

        editor.SetSelection(new DocumentSelection(new NodePath(0), 0, 3));

        Assert.Equal(0, first.SelectionStart);
        Assert.Equal(3, first.SelectionEnd);
        Assert.False(first.HasCaret);
        Assert.Equal(-1, second.SelectionStart);

        editor.SetSelection(null);

        Assert.Equal(-1, first.SelectionStart);
        Assert.Equal(-1, first.SelectionEnd);
        Assert.Equal(-1, first.CaretOffset);
        Assert.False(first.HasCaret);
        Assert.Equal(-1, second.SelectionStart);
        Assert.Equal(-1, second.SelectionEnd);
        Assert.False(second.HasCaret);
    }

    [Fact]
    public void InputPreeditSetsCompositionOnOwningBlockAndCommitClearsIt()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(
                TestHelpers.Paragraph("ab"),
                TestHelpers.Paragraph("cd")),
            new NodePath(0),
            1);
        var editor = new EditorViewModel(state);
        var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);

        Assert.True(editor.Input.Preedit("ni"));

        Assert.Equal("anib", first.Content.Text);
        Assert.Equal(1, first.CompositionStart);
        Assert.Equal(2, first.CompositionLength);
        Assert.Equal(3, first.SelectionStart);
        Assert.Equal(3, first.SelectionEnd);
        Assert.Equal(3, first.CaretOffset);
        Assert.True(first.HasCaret);
        Assert.Equal(-1, second.CompositionStart);
        Assert.Equal(0, second.CompositionLength);

        Assert.True(editor.Input.Commit("你"));

        Assert.Equal("a你b", first.Content.Text);
        Assert.Equal(-1, first.CompositionStart);
        Assert.Equal(0, first.CompositionLength);
        Assert.Equal(2, first.SelectionStart);
        Assert.Equal(2, first.SelectionEnd);
        Assert.Equal(2, first.CaretOffset);
        Assert.True(first.HasCaret);
        Assert.Equal(-1, second.CompositionStart);
        Assert.Equal(0, second.CompositionLength);
    }

    [Fact]
    public void CompositionOverlayMovesBetweenBlocksAndClearsWhenCompositionEnds()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(
                TestHelpers.Paragraph("abc"),
                TestHelpers.Paragraph("def")),
            new NodePath(0),
            0);
        var editor = new EditorViewModel(state);
        var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);

        state.SetComposition(new CompositionRange(new NodePath(1), 1, 2));

        Assert.Equal(-1, first.CompositionStart);
        Assert.Equal(0, first.CompositionLength);
        Assert.Equal(1, second.CompositionStart);
        Assert.Equal(2, second.CompositionLength);

        state.SetComposition(new CompositionRange(new NodePath(0), 0, 1));

        Assert.Equal(0, first.CompositionStart);
        Assert.Equal(1, first.CompositionLength);
        Assert.Equal(-1, second.CompositionStart);
        Assert.Equal(0, second.CompositionLength);

        state.SetComposition(null);

        Assert.Equal(-1, first.CompositionStart);
        Assert.Equal(0, first.CompositionLength);
        Assert.Equal(-1, second.CompositionStart);
        Assert.Equal(0, second.CompositionLength);
    }
}
