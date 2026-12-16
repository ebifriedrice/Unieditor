using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class BlockViewModelRegistryTests
{
    private sealed class CalloutBlockViewModel : BlockViewModel
    {
        public CalloutBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
            : base(editor, node, path, depth)
        {
        }
    }

    private sealed class ColumnsBlockViewModel : BlockViewModel
    {
        public ColumnsBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
            : base(editor, node, path, depth)
        {
        }
    }

    [Fact]
    public void CreateDefaultMapsBuiltInTypesAndFallsBackForUnknownTypes()
    {
        var editor = TestHelpers.Editor(TestHelpers.Paragraph("seed"));
        var registry = BlockViewModelRegistry.CreateDefault();
        var path = new NodePath(0);
        const int depth = 0;

        Assert.IsType<ParagraphBlockViewModel>(
            registry.Create(editor, TestHelpers.TextBlock(BlockTypes.Paragraph), path, depth));
        Assert.IsType<HeadingBlockViewModel>(
            registry.Create(editor, TestHelpers.TextBlock(BlockTypes.Heading), path, depth));
        Assert.IsType<BulletedListBlockViewModel>(
            registry.Create(editor, TestHelpers.TextBlock(BlockTypes.BulletedList), path, depth));
        Assert.IsType<NumberedListBlockViewModel>(
            registry.Create(editor, TestHelpers.TextBlock(BlockTypes.NumberedList), path, depth));
        Assert.IsType<TodoBlockViewModel>(
            registry.Create(editor, TestHelpers.TextBlock(BlockTypes.TodoList), path, depth));
        Assert.IsType<QuoteBlockViewModel>(
            registry.Create(editor, TestHelpers.TextBlock(BlockTypes.Quote), path, depth));
        Assert.IsType<DividerBlockViewModel>(
            registry.Create(editor, TestHelpers.NonTextBlock(BlockTypes.Divider), path, depth));

        var unsupportedNode = TestHelpers.NonTextBlock("future_block");
        var unsupported = Assert.IsType<UnsupportedBlockViewModel>(
            registry.Create(editor, unsupportedNode, path, depth));
        Assert.Equal("future_block", unsupported.Type);
        Assert.Equal("future_block", unsupported.Node.Type);
        Assert.Same(editor, unsupported.Editor);
        Assert.Equal(path, unsupported.Path);
        Assert.Equal(depth, unsupported.Depth);
    }

    [Fact]
    public void RegisterRejectsDuplicatesAndInvalidArguments()
    {
        var registry = BlockViewModelRegistry.CreateDefault();

        Assert.Throws<ArgumentException>(() =>
            registry.Register(BlockTypes.Paragraph, (editor, node, path, depth) =>
                new ParagraphBlockViewModel(editor, node, path, depth)));
        Assert.ThrowsAny<ArgumentException>(() =>
            registry.Register(" ", (editor, node, path, depth) =>
                new ParagraphBlockViewModel(editor, node, path, depth)));
        Assert.Throws<ArgumentNullException>(() => registry.Register("callout", null!));
    }

    [Fact]
    public void RegisterAddsCustomFactoryThroughInterface()
    {
        var registry = BlockViewModelRegistry.CreateDefault();
        IBlockViewModelRegistry contract = registry;

        contract.Register("columns", (editor, node, path, depth) =>
            new ColumnsBlockViewModel(editor, node, path, depth));

        var editor = TestHelpers.Editor(TestHelpers.Paragraph("seed"));
        var node = TestHelpers.NonTextBlock("columns");
        var path = new NodePath(3);

        var created = registry.Create(editor, node, path, 2);

        var columns = Assert.IsType<ColumnsBlockViewModel>(created);
        Assert.Same(editor, columns.Editor);
        Assert.Equal("columns", columns.Type);
        Assert.Equal(path, columns.Path);
        Assert.Equal(2, columns.Depth);
        Assert.True(registry.TryGetFactory("columns", out var factory));
        Assert.NotNull(factory);
        Assert.False(registry.TryGetFactory("missing", out _));
    }

    [Fact]
    public void ExtensionRegisteredAfterEditorConstructionIsUsedOnNextReconcile()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("existing")),
            new NodePath(0),
            8);
        var registry = BlockViewModelRegistry.CreateDefault();
        var editor = new EditorViewModel(state, registry);
        var original = editor.Blocks[0];

        registry.Register("callout", (owner, node, path, depth) =>
            new CalloutBlockViewModel(owner, node, path, depth));

        var transaction = state.CreateTransaction();
        transaction.InsertChildren(
            NodePath.Root,
            1,
            new Node("callout", children: [TestHelpers.Paragraph("inside")]));
        transaction.HistoryKind = HistoryKind.Structural;
        Assert.True(state.Apply(transaction));

        Assert.Equal(2, editor.Blocks.Count);
        Assert.Same(original, editor.Blocks[0]);
        var callout = Assert.IsType<CalloutBlockViewModel>(editor.Blocks[1]);
        Assert.Equal("callout", callout.Type);
        var child = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(callout.Children));
        Assert.Equal("inside", child.Content.Text);
        Assert.Equal(new NodePath(1, 0), child.Path);
        Assert.Equal(1, child.Depth);
    }
}
