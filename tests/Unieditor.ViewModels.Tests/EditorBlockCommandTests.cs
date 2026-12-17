using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class EditorBlockCommandTests
{
    private static EditorViewModel EditorAt(Document document, NodePath path, int offset)
    {
        return new EditorViewModel(TestHelpers.Collapsed(document, path, offset));
    }

    [Fact]
    public void MoveBlockUpAndDownReorderSiblingsUpdatesOrdinalsPathsAndSelection()
    {
        var document = TestHelpers.Page(
            TestHelpers.Paragraph("A"),
            TestHelpers.TextBlock(BlockTypes.NumberedList, "one"),
            TestHelpers.TextBlock(BlockTypes.NumberedList, "two"),
            TestHelpers.TextBlock(BlockTypes.NumberedList, "three"),
            TestHelpers.Paragraph("End"));
        var state = TestHelpers.Collapsed(document, new NodePath(0), 0);
        var editor = new EditorViewModel(state);
        var paragraphA = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var firstNumbered = Assert.IsType<NumberedListBlockViewModel>(editor.Blocks[1]);
        var secondNumbered = Assert.IsType<NumberedListBlockViewModel>(editor.Blocks[2]);
        var thirdNumbered = Assert.IsType<NumberedListBlockViewModel>(editor.Blocks[3]);
        Assert.Equal([1, 2, 3], new[] { firstNumbered.Ordinal, secondNumbered.Ordinal, thirdNumbered.Ordinal });

        Assert.False(editor.MoveBlockUp(new NodePath(0)));
        Assert.False(editor.MoveBlockDown(new NodePath(4)));
        Assert.False(editor.MoveBlockUp(NodePath.Root));
        Assert.False(editor.MoveBlockDown(new NodePath(9)));
        Assert.False(editor.CanUndo);

        Assert.True(editor.MoveBlockDown(new NodePath(1)));

        Assert.Equal(
            ["A", "two", "one", "three", "End"],
            editor.Blocks.Select(block => ((TextBlockViewModel)block).Content.Text));
        Assert.Same(paragraphA, editor.Blocks[0]);
        Assert.Same(secondNumbered, editor.Blocks[1]);
        Assert.Same(firstNumbered, editor.Blocks[2]);
        Assert.Same(thirdNumbered, editor.Blocks[3]);
        Assert.Equal(new NodePath(1), secondNumbered.Path);
        Assert.Equal(new NodePath(2), firstNumbered.Path);
        Assert.Equal([1, 2, 3], new[] { secondNumbered.Ordinal, firstNumbered.Ordinal, thirdNumbered.Ordinal });
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            state.Selection);
        Assert.True(firstNumbered.HasCaret);
        Assert.Equal(0, firstNumbered.CaretOffset);
        Assert.Equal(0, firstNumbered.SelectionStart);
        Assert.Equal(0, firstNumbered.SelectionEnd);
        Assert.False(secondNumbered.HasCaret);
        Assert.True(state.CanUndo);

        editor.UndoCommand.Execute(null);

        Assert.Equal(
            ["A", "one", "two", "three", "End"],
            editor.Blocks.Select(block => ((TextBlockViewModel)block).Content.Text));
        Assert.Equal([1, 2, 3], new[] { firstNumbered.Ordinal, secondNumbered.Ordinal, thirdNumbered.Ordinal });
        Assert.Equal(new NodePath(1), firstNumbered.Path);
        Assert.True(paragraphA.HasCaret);
        Assert.Equal(0, paragraphA.CaretOffset);
        Assert.False(firstNumbered.HasCaret);

        editor.RedoCommand.Execute(null);

        Assert.Equal(
            ["A", "two", "one", "three", "End"],
            editor.Blocks.Select(block => ((TextBlockViewModel)block).Content.Text));
        Assert.Equal([1, 2, 3], new[] { secondNumbered.Ordinal, firstNumbered.Ordinal, thirdNumbered.Ordinal });
        Assert.True(firstNumbered.HasCaret);

        Assert.True(editor.MoveBlockUp(new NodePath(3)));

        Assert.Equal(
            ["A", "two", "three", "one", "End"],
            editor.Blocks.Select(block => ((TextBlockViewModel)block).Content.Text));
        Assert.Equal(new NodePath(2), thirdNumbered.Path);
        Assert.Equal(new NodePath(3), firstNumbered.Path);
        Assert.Equal([1, 2, 3], new[] { secondNumbered.Ordinal, thirdNumbered.Ordinal, firstNumbered.Ordinal });
        Assert.True(thirdNumbered.HasCaret);
        Assert.Equal(0, thirdNumbered.CaretOffset);
        Assert.False(firstNumbered.HasCaret);
    }

    [Fact]
    public void MoveBlockWrapperMovesAcrossParentsUpdatesNestedPathsAndRepairsColumn()
    {
        var cell = TestHelpers.Paragraph("cell");
        var column = TestHelpers.NonTextBlock(BlockTypes.Column, children: [cell]);
        var list = TestHelpers.NonTextBlock(BlockTypes.ColumnList, children: [column]);
        var tail = TestHelpers.Paragraph("tail");
        var editor = EditorAt(TestHelpers.Page(list, tail), new NodePath(0, 0, 0), 2);
        var listBlock = Assert.IsType<ColumnListBlockViewModel>(editor.Blocks[0]);
        var tailBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
        var cellBlock = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(Assert.Single(listBlock.Children).Children));
        Assert.True(cellBlock.HasCaret);
        Assert.Equal(2, cellBlock.CaretOffset);

        Assert.True(editor.MoveBlock(new NodePath(0, 0, 0), new NodePath(1), before: false));

        Assert.Equal(3, editor.Blocks.Count);
        Assert.Same(listBlock, editor.Blocks[0]);
        Assert.Same(tailBlock, editor.Blocks[1]);
        Assert.Same(cellBlock, editor.Blocks[2]);
        Assert.Equal(new NodePath(0), listBlock.Path);
        Assert.Equal(new NodePath(1), tailBlock.Path);
        Assert.Equal(new NodePath(2), cellBlock.Path);
        Assert.Equal(0, cellBlock.Depth);
        var columnBlock = Assert.Single(listBlock.Children);
        Assert.Equal(new NodePath(0, 0), columnBlock.Path);
        var replacement = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(columnBlock.Children));
        Assert.NotSame(cellBlock, replacement);
        Assert.Equal(new NodePath(0, 0, 0), replacement.Path);
        Assert.Equal(2, replacement.Depth);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            editor.State.Selection);
        Assert.True(cellBlock.HasCaret);
        Assert.Equal(0, cellBlock.CaretOffset);
        Assert.False(tailBlock.HasCaret);
        Assert.False(replacement.HasCaret);
        Assert.True(editor.CanUndo);

        editor.UndoCommand.Execute(null);

        Assert.Equal(2, editor.Blocks.Count);
        Assert.True(cellBlock.HasCaret);
        Assert.Equal(2, cellBlock.CaretOffset);
        Assert.Equal(new NodePath(0, 0, 0), cellBlock.Path);
    }

    [Fact]
    public void DuplicateDeleteAndConvertRefreshTreePathsOrdinalsAndOverlays()
    {
        var editor = EditorAt(
            TestHelpers.Page(
                TestHelpers.Paragraph("A"),
                TestHelpers.TextBlock(BlockTypes.NumberedList, "one"),
                TestHelpers.TextBlock(BlockTypes.NumberedList, "two"),
                TestHelpers.Paragraph("End")),
            new NodePath(0),
            1);
        var originalA = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var one = Assert.IsType<NumberedListBlockViewModel>(editor.Blocks[1]);
        var two = Assert.IsType<NumberedListBlockViewModel>(editor.Blocks[2]);
        var end = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[3]);

        Assert.True(editor.DuplicateBlock(new NodePath(0)));

        Assert.Equal(5, editor.Blocks.Count);
        var clone = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
        Assert.NotSame(originalA, clone);
        Assert.Equal("A", clone.Content.Text);
        Assert.Equal(new NodePath(1), clone.Path);
        Assert.Equal(new NodePath(0), originalA.Path);
        Assert.Equal(new NodePath(2), one.Path);
        Assert.Equal(new NodePath(3), two.Path);
        Assert.Equal(new NodePath(4), end.Path);
        Assert.Equal(new NodePath(1), editor.State.Selection!.Start.Path);
        Assert.Equal(0, editor.State.Selection.Start.Offset);
        Assert.True(clone.HasCaret);
        Assert.Equal(0, clone.CaretOffset);
        Assert.False(originalA.HasCaret);
        Assert.False(one.HasCaret);

        Assert.True(editor.DuplicateBlock(new NodePath(3)));

        Assert.Equal(6, editor.Blocks.Count);
        var clonedTwo = Assert.IsType<NumberedListBlockViewModel>(editor.Blocks[4]);
        Assert.NotSame(two, clonedTwo);
        Assert.Equal("two", clonedTwo.Content.Text);
        Assert.Equal([1, 2, 3], new[] { one.Ordinal, two.Ordinal, clonedTwo.Ordinal });
        Assert.Equal(new NodePath(4), clonedTwo.Path);
        Assert.Equal(new NodePath(5), end.Path);
        Assert.True(clonedTwo.HasCaret);
        Assert.Equal(0, clonedTwo.CaretOffset);
        Assert.False(two.HasCaret);

        Assert.True(editor.DeleteBlock(new NodePath(0)));

        Assert.Equal(5, editor.Blocks.Count);
        Assert.Same(clone, editor.Blocks[0]);
        Assert.Equal(new NodePath(0), clone.Path);
        Assert.Equal(new NodePath(1), one.Path);
        Assert.Equal(new NodePath(2), two.Path);
        Assert.Equal(new NodePath(3), clonedTwo.Path);
        Assert.Equal(new NodePath(4), end.Path);
        Assert.True(clone.HasCaret);
        Assert.Equal(0, clone.CaretOffset);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            editor.State.Selection);

        Assert.True(editor.ConvertBlock(new NodePath(0), BlockTypes.Heading, 2));

        Assert.Equal(5, editor.Blocks.Count);
        var heading = Assert.IsType<HeadingBlockViewModel>(editor.Blocks[0]);
        Assert.NotSame(clone, heading);
        Assert.Equal("A", heading.Content.Text);
        Assert.Equal(2, heading.Level);
        Assert.Equal(new NodePath(0), heading.Path);
        Assert.True(heading.HasCaret);
        Assert.Equal(0, heading.CaretOffset);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)), editor.State.Selection);
        Assert.False(editor.ConvertBlock(new NodePath(0), BlockTypes.Divider));
        Assert.False(editor.ConvertBlock(new NodePath(99), BlockTypes.Paragraph));

        editor.UndoCommand.Execute(null);
        Assert.Equal(5, editor.Blocks.Count);
        Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        Assert.Equal("A", Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]).Content.Text);
        editor.UndoCommand.Execute(null);
        Assert.Equal(6, editor.Blocks.Count);
        Assert.Equal("A", Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]).Content.Text);
        editor.RedoCommand.Execute(null);
        Assert.Equal(5, editor.Blocks.Count);
        Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        editor.RedoCommand.Execute(null);
        Assert.Equal(5, editor.Blocks.Count);
        Assert.IsType<HeadingBlockViewModel>(editor.Blocks[0]);
    }

    [Fact]
    public void MoveDuplicateDeleteAndConvertRespectIsEditable()
    {
        var document = TestHelpers.Page(
            TestHelpers.Paragraph("A"),
            TestHelpers.TextBlock(BlockTypes.NumberedList, "one"));
        var state = TestHelpers.Collapsed(document, new NodePath(0), 1);
        var editor = new EditorViewModel(state) { IsEditable = false };

        Assert.False(editor.MoveBlock(new NodePath(0), new NodePath(1), before: false));
        Assert.False(editor.MoveBlockInto(new NodePath(0), new NodePath(1)));
        Assert.False(editor.MoveBlockToParent(new NodePath(0), new NodePath(1), index: 0));
        Assert.False(editor.MoveBlockUp(new NodePath(1)));
        Assert.False(editor.MoveBlockDown(new NodePath(0)));
        Assert.False(editor.DuplicateBlock(new NodePath(0)));
        Assert.False(editor.DeleteBlock(new NodePath(0)));
        Assert.False(editor.ConvertBlock(new NodePath(0), BlockTypes.Heading, 2));
        Assert.False(editor.ConvertBlock(new NodePath(0), BlockTypes.Divider));
        Assert.Same(document, state.Document);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)), state.Selection);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal(2, editor.Blocks.Count);
    }

    [Fact]
    public void MoveBlockIntoAndToParentReconcileTreeUpdatePathsDepthsAndSelection()
    {
        var parent = TestHelpers.Paragraph("parent");
        var existing = TestHelpers.Paragraph("existing");
        parent = TestHelpers.TextBlock(BlockTypes.Paragraph, "parent", children: [existing]);
        var sourceChild = TestHelpers.Paragraph("source child");
        var source = TestHelpers.TextBlock(BlockTypes.Paragraph, "source", children: [sourceChild]);
        var tail = TestHelpers.Paragraph("tail");
        var editor = EditorAt(
            TestHelpers.Page(parent, source, tail),
            new NodePath(1, 0),
            3);
        try
        {
            var sourceBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var sourceChildBlock = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(sourceBlock.Children));
            var parentBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var tailBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            Assert.Equal(new NodePath(1), sourceBlock.Path);
            Assert.Equal(0, sourceBlock.Depth);
            Assert.Equal(new NodePath(1, 0), sourceChildBlock.Path);
            Assert.Equal(1, sourceChildBlock.Depth);

            Assert.True(editor.MoveBlockInto(new NodePath(1), new NodePath(0)));

            Assert.Equal(2, editor.Blocks.Count);
            Assert.Same(parentBlock, editor.Blocks[0]);
            Assert.Same(tailBlock, editor.Blocks[1]);
            Assert.Equal(new NodePath(0), parentBlock.Path);
            Assert.Equal(2, parentBlock.Children.Count);
            Assert.Same(sourceBlock, parentBlock.Children[1]);
            Assert.Equal(new NodePath(0, 1), sourceBlock.Path);
            Assert.Equal(1, sourceBlock.Depth);
            Assert.Same(sourceChildBlock, Assert.Single(sourceBlock.Children));
            Assert.Equal(new NodePath(0, 1, 0), sourceChildBlock.Path);
            Assert.Equal(2, sourceChildBlock.Depth);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1), 0)),
                editor.State.Selection);
            Assert.Equal(new NodePath(0, 1), editor.Selection!.Start.Path);

            // Move the direct child back out and then into the tail parent at explicit index 0.
            Assert.True(editor.MoveBlockToParent(new NodePath(0, 1), new NodePath(1), index: 0));
            Assert.Equal(new NodePath(1, 0), sourceBlock.Path);
            Assert.Equal(1, sourceBlock.Depth);
            Assert.Equal(new NodePath(1), tailBlock.Path);
            Assert.Equal(0, tailBlock.Depth);
            Assert.Equal(new NodePath(0), parentBlock.Path);
            Assert.Single(parentBlock.Children);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0), 0)),
                editor.State.Selection);
            Assert.True(editor.CanUndo);

            editor.UndoCommand.Execute(null);
            Assert.Equal(new NodePath(0, 1), sourceBlock.Path);
            Assert.Equal(new NodePath(1), tailBlock.Path);
            Assert.Equal(2, parentBlock.Children.Count);

            editor.RedoCommand.Execute(null);
            Assert.Equal(new NodePath(1, 0), sourceBlock.Path);
            Assert.Same(sourceBlock, Assert.Single(tailBlock.Children));
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void MoveBlockIntoRespectsNonEditableSourceAndTargetParents()
    {
        var source = new Node(
            BlockTypes.Paragraph,
            attributes: TestHelpers.Attrs((AttributeKeys.ContentEditable, false)),
            delta: TextDelta.FromPlainText("source"));
        var nonEditableTarget = new Node(
            BlockTypes.Paragraph,
            attributes: TestHelpers.Attrs((AttributeKeys.ContentEditable, false)),
            delta: TextDelta.FromPlainText("target"));
        var nonEditableParent = new Node(
            BlockTypes.Column,
            attributes: TestHelpers.Attrs((AttributeKeys.ContentEditable, false)),
            children: [TestHelpers.Paragraph("island")]);
        var target = TestHelpers.Paragraph("editable parent");
        var document = TestHelpers.Page(source, nonEditableTarget, nonEditableParent, target);
        var editor = EditorAt(document, new NodePath(3), 0);
        try
        {
            Assert.False(editor.MoveBlockInto(new NodePath(0), new NodePath(3)));
            Assert.False(editor.MoveBlockInto(new NodePath(3), new NodePath(1)));
            Assert.False(editor.MoveBlockInto(new NodePath(3), new NodePath(2)));
            Assert.False(editor.MoveBlockToParent(new NodePath(3), new NodePath(2, 0), index: 0));
            Assert.Same(document, editor.State.Document);
            Assert.Equal(0, editor.State.History.UndoCount);

            editor.IsEditable = false;
            Assert.False(editor.MoveBlockInto(new NodePath(3), new NodePath(0)));
            Assert.Same(document, editor.State.Document);
        }
        finally
        {
            editor.Dispose();
        }
    }
}
