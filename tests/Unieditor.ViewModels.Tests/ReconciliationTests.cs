using System.Collections.Specialized;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class ReconciliationTests
{
    [Fact]
    public void TypingReusesBlockViewModelAndUpdatesContentNodeAndOverlay()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            5);
        var editor = new EditorViewModel(state);
        var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var changedProperties = new List<string?>();
        block.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName);

        editor.InsertText("!");

        Assert.Same(block, editor.Blocks[0]);
        Assert.Equal("hello!", block.Content.Text);
        Assert.Same(state.Document.Root.Children[0], block.Node);
        Assert.Equal(new NodePath(0), block.Path);
        Assert.Equal(0, block.Depth);
        Assert.Equal(6, block.SelectionStart);
        Assert.Equal(6, block.SelectionEnd);
        Assert.Equal(6, block.CaretOffset);
        Assert.True(block.HasCaret);
        Assert.Contains(nameof(ParagraphBlockViewModel.Content), changedProperties);
        Assert.Contains(nameof(BlockViewModel.Node), changedProperties);
    }

    [Fact]
    public void StructuralSplitReusesLeftBlockAndCreatesRightBlock()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            2);
        var editor = new EditorViewModel(state);
        var left = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Enter)));

        Assert.Equal(2, editor.Blocks.Count);
        Assert.Same(left, editor.Blocks[0]);
        Assert.Equal("he", left.Content.Text);
        Assert.Equal(new NodePath(0), left.Path);
        Assert.False(left.HasCaret);
        Assert.Equal(-1, left.SelectionStart);
        Assert.Equal(-1, left.SelectionEnd);

        var right = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
        Assert.NotSame(left, right);
        Assert.Equal("llo", right.Content.Text);
        Assert.Equal(new NodePath(1), right.Path);
        Assert.Equal(state.Document.Root.Children[1].Id, right.Id);
        Assert.True(right.HasCaret);
        Assert.Equal(0, right.CaretOffset);
        Assert.Equal(0, right.SelectionStart);
        Assert.Equal(0, right.SelectionEnd);
    }

    [Fact]
    public void InsertingSiblingUpdatesPathsWithoutReplacingExistingViewModelsOrResettingCollection()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("first"), TestHelpers.Paragraph("second")),
            new NodePath(0),
            0);
        var editor = new EditorViewModel(state);
        var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
        var actions = new List<NotifyCollectionChangedAction>();
        editor.Blocks.CollectionChanged += (_, args) => actions.Add(args.Action);

        var transaction = state.CreateTransaction();
        transaction.InsertChildren(NodePath.Root, 0, TestHelpers.Paragraph("new"));
        transaction.HistoryKind = HistoryKind.Structural;
        Assert.True(state.Apply(transaction));

        Assert.Equal(3, editor.Blocks.Count);
        Assert.Same(first, editor.Blocks[1]);
        Assert.Same(second, editor.Blocks[2]);
        Assert.Equal("new", Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]).Content.Text);
        Assert.Equal(new NodePath(1), first.Path);
        Assert.Equal(new NodePath(2), second.Path);
        Assert.Equal(0, first.Depth);
        Assert.Equal(0, second.Depth);
        Assert.Equal(state.Document.Root.Children[1].Id, first.Id);
        Assert.DoesNotContain(NotifyCollectionChangedAction.Reset, actions);
        Assert.Contains(NotifyCollectionChangedAction.Add, actions);
    }

    [Fact]
    public void RemovingSiblingRemovesItsViewModelAndKeepsRemainingInstance()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("first"), TestHelpers.Paragraph("second")),
            new NodePath(1),
            0);
        var editor = new EditorViewModel(state);
        var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);

        var transaction = state.CreateTransaction();
        transaction.RemoveChildren(NodePath.Root, 0, 1);
        transaction.HistoryKind = HistoryKind.Structural;
        Assert.True(state.Apply(transaction));

        Assert.Same(second, Assert.Single(editor.Blocks));
        Assert.NotSame(first, editor.Blocks[0]);
        Assert.Equal(new NodePath(0), second.Path);
        Assert.Equal("second", second.Content.Text);
    }

    [Fact]
    public void IndentAndOutdentReuseViewModelAcrossParentsAndUpdateDepthAndChildren()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("parent"), TestHelpers.Paragraph("child")),
            new NodePath(1),
            0);
        var editor = new EditorViewModel(state);
        var parent = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var child = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
        var hasChildrenNotifications = 0;
        parent.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(BlockViewModel.HasChildren))
            {
                hasChildrenNotifications++;
            }
        };

        editor.IndentCommand.Execute(null);

        Assert.Same(parent, Assert.Single(editor.Blocks));
        Assert.True(parent.HasChildren);
        Assert.Same(child, Assert.Single(parent.Children));
        Assert.Equal(new NodePath(0), parent.Path);
        Assert.Equal(new NodePath(0, 0), child.Path);
        Assert.Equal(1, child.Depth);
        Assert.Equal(0, parent.Depth);
        Assert.Equal(1, hasChildrenNotifications);
        Assert.Equal(state.Document.Root.Children[0].Children[0].Id, child.Id);

        editor.OutdentCommand.Execute(null);

        Assert.Equal(2, editor.Blocks.Count);
        Assert.Same(parent, editor.Blocks[0]);
        Assert.Same(child, editor.Blocks[1]);
        Assert.False(parent.HasChildren);
        Assert.Empty(parent.Children);
        Assert.Equal(new NodePath(1), child.Path);
        Assert.Equal(0, child.Depth);
        Assert.Equal(2, hasChildrenNotifications);
    }

    [Fact]
    public void TypeConversionReplacesViewModelWithMatchingConcreteTypeAndPreservesIdContent()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("Hello")),
            new NodePath(0),
            2);
        var editor = new EditorViewModel(state);
        var original = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var originalId = original.Id;

        Assert.True(editor.SetHeading(2));

        var converted = Assert.IsType<HeadingBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.NotSame(original, converted);
        Assert.Equal(originalId, converted.Id);
        Assert.Equal(BlockTypes.Heading, converted.Type);
        Assert.Equal(2, converted.Level);
        Assert.Equal("Hello", converted.Content.Text);
        Assert.Equal(new NodePath(0), converted.Path);
        Assert.Equal(0, converted.Depth);
        Assert.True(converted.HasCaret);
        Assert.Equal(2, converted.CaretOffset);
    }

    [Fact]
    public void NumberedOrdinalsRecomputeAndInstancesSurviveSiblingInsertion()
    {
        var state = new EditorState(
            TestHelpers.Page(
                TestHelpers.TextBlock(BlockTypes.NumberedList, "a"),
                TestHelpers.TextBlock(BlockTypes.NumberedList, "b"),
                TestHelpers.Paragraph("p"),
                TestHelpers.TextBlock(BlockTypes.NumberedList, "c")));
        var editor = new EditorViewModel(state);
        var a = Assert.IsType<NumberedListBlockViewModel>(editor.Blocks[0]);
        var b = Assert.IsType<NumberedListBlockViewModel>(editor.Blocks[1]);
        var breakBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
        var c = Assert.IsType<NumberedListBlockViewModel>(editor.Blocks[3]);

        var transaction = state.CreateTransaction();
        transaction.InsertChildren(
            NodePath.Root,
            1,
            TestHelpers.TextBlock(BlockTypes.NumberedList, "new"));
        transaction.HistoryKind = HistoryKind.Structural;
        Assert.True(state.Apply(transaction));

        var inserted = Assert.IsType<NumberedListBlockViewModel>(editor.Blocks[1]);
        Assert.Same(a, editor.Blocks[0]);
        Assert.Same(b, editor.Blocks[2]);
        Assert.Same(breakBlock, editor.Blocks[3]);
        Assert.Same(c, editor.Blocks[4]);
        Assert.NotSame(a, inserted);
        Assert.Equal(1, a.Ordinal);
        Assert.Equal(2, inserted.Ordinal);
        Assert.Equal(3, b.Ordinal);
        Assert.Equal(1, c.Ordinal);
    }

    [Fact]
    public void DuplicateNodeIdsReconcileDefensivelyIntoDistinctViewModels()
    {
        var firstNode = TestHelpers.TextBlock(BlockTypes.Paragraph, "a", id: "duplicate");
        var secondNode = TestHelpers.TextBlock(BlockTypes.Paragraph, "b", id: "duplicate");
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(firstNode, secondNode),
            new NodePath(0),
            1);
        var editor = new EditorViewModel(state);

        Assert.Equal(2, editor.Blocks.Count);
        var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
        Assert.NotSame(first, second);
        Assert.Equal("duplicate", first.Id);
        Assert.Equal("duplicate", second.Id);

        editor.InsertText("!");

        Assert.Equal(2, editor.Blocks.Count);
        Assert.Same(first, editor.Blocks[0]);
        Assert.Same(second, editor.Blocks[1]);
        Assert.Equal("a!", first.Content.Text);
        Assert.Equal("b", second.Content.Text);

        var transaction = state.CreateTransaction();
        transaction.RemoveChildren(NodePath.Root, 1, 1);
        transaction.HistoryKind = HistoryKind.Structural;
        Assert.True(state.Apply(transaction));

        Assert.Single(editor.Blocks);
        Assert.Same(first, editor.Blocks[0]);
    }

    [Fact]
    public void HasChildrenNotifiesWhenNestedChildrenAreAddedAndRemoved()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("parent")),
            new NodePath(0),
            0);
        var editor = new EditorViewModel(state);
        var parent = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var noted = new List<bool>();
        parent.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(BlockViewModel.HasChildren))
            {
                noted.Add(parent.HasChildren);
            }
        };

        var insert = state.CreateTransaction();
        insert.InsertChildren(new NodePath(0), 0, TestHelpers.Paragraph("child"));
        insert.HistoryKind = HistoryKind.Structural;
        Assert.True(state.Apply(insert));

        Assert.True(parent.HasChildren);
        Assert.IsType<ParagraphBlockViewModel>(Assert.Single(parent.Children));
        Assert.Equal([true], noted);

        var remove = state.CreateTransaction();
        remove.RemoveChildren(new NodePath(0), 0, 1);
        remove.HistoryKind = HistoryKind.Structural;
        Assert.True(state.Apply(remove));

        Assert.False(parent.HasChildren);
        Assert.Empty(parent.Children);
        Assert.Equal([true, false], noted);
    }
}
