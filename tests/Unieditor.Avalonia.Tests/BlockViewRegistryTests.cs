using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class BlockViewRegistryTests
{
    private sealed class CustomCustomCalloutViewModel : BlockViewModel
    {
        public CustomCustomCalloutViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
            : base(editor, node, path, depth)
        {
        }
    }

    private class CustomBlockViewModel : BlockViewModel
    {
        public CustomBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
            : base(editor, node, path, depth)
        {
        }
    }

    private sealed class DerivedCustomBlockViewModel : CustomBlockViewModel
    {
        public DerivedCustomBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
            : base(editor, node, path, depth)
        {
        }
    }

    private sealed class CustomCalloutView : UserControl
    {
    }

    [AvaloniaFact]
    public void CreateDefaultMapsEveryBuiltInBlockViewModelToItsView()
    {
        var editor = new EditorViewModel(BlockTestSupport.CreateComplexDocument());
        var registry = BlockViewRegistry.CreateDefault();

        Assert.Equal(16, registry.Count);
        var expected = new Dictionary<Type, Type>
        {
            [typeof(ParagraphBlockViewModel)] = typeof(ParagraphBlockView),
            [typeof(HeadingBlockViewModel)] = typeof(HeadingBlockView),
            [typeof(BulletedListBlockViewModel)] = typeof(BulletedListBlockView),
            [typeof(NumberedListBlockViewModel)] = typeof(NumberedListBlockView),
            [typeof(TodoBlockViewModel)] = typeof(TodoBlockView),
            [typeof(QuoteBlockViewModel)] = typeof(QuoteBlockView),
            [typeof(DividerBlockViewModel)] = typeof(DividerBlockView),
            [typeof(ImageBlockViewModel)] = typeof(ImageBlockView),
            [typeof(FileBlockViewModel)] = typeof(FileBlockView),
            [typeof(MathBlockViewModel)] = typeof(MathBlockView),
            [typeof(TableBlockViewModel)] = typeof(TableBlockView),
            [typeof(TableCellBlockViewModel)] = typeof(TableCellView),
            [typeof(UnsupportedBlockViewModel)] = typeof(UnsupportedBlockView),
        };

        foreach (var block in editor.EnumerateBlocks())
        {
            var view = registry.CreateView(block);
            Assert.True(
                expected.TryGetValue(block.GetType(), out var expectedView),
                $"Unexpected block view model {block.GetType().Name}");
            Assert.IsType(expectedView, view);
        }

        editor.Dispose();
    }

    [AvaloniaFact]
    public void CreateDefaultMapsExtensionBlockViewModelsToTheirViews()
    {
        var editor = new EditorViewModel(BlockTestSupport.CreateComplexDocument());
        var registry = BlockViewRegistry.CreateDefault();
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Code, "var x = 1;", BlockTestSupport.Attrs((AttributeKeys.Language, "csharp"))),
            BlockTestSupport.TextBlock(BlockTypes.Callout, "Note"),
            BlockTestSupport.NonTextBlock(
                BlockTypes.ColumnList,
                children:
                [
                    BlockTestSupport.NonTextBlock(
                        BlockTypes.Column,
                        children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "left")]),
                    BlockTestSupport.NonTextBlock(
                        BlockTypes.Column,
                        children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "right")]),
                ]),
            BlockTestSupport.NonTextBlock(
                BlockTypes.Math,
                BlockTestSupport.Attrs((AttributeKeys.Latex, "x^2"))));
        var extensionEditor = new EditorViewModel(document);
        try
        {
            Assert.IsType<CodeBlockView>(registry.CreateView(extensionEditor.Blocks[0]));
            Assert.IsType<CalloutBlockView>(registry.CreateView(extensionEditor.Blocks[1]));
            Assert.IsType<ColumnListBlockView>(registry.CreateView(extensionEditor.Blocks[2]));
            var list = Assert.IsType<ColumnListBlockViewModel>(extensionEditor.Blocks[2]);
            Assert.IsType<ColumnBlockView>(registry.CreateView(list.Columns[0]));
            Assert.IsType<ColumnBlockView>(registry.CreateView(list.Columns[1]));
            Assert.IsType<MathBlockView>(registry.CreateView(extensionEditor.Blocks[3]));
        }
        finally
        {
            extensionEditor.Dispose();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CreateDefaultMapsAllLinkCardTypesToLinkCardView()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.NonTextBlock(BlockTypes.Bookmark, BlockTestSupport.Attrs((AttributeKeys.Url, "https://example.com"))),
            BlockTestSupport.NonTextBlock(BlockTypes.Video, BlockTestSupport.Attrs((AttributeKeys.Url, "https://example.com/video"))),
            BlockTestSupport.NonTextBlock(BlockTypes.Pdf, BlockTestSupport.Attrs((AttributeKeys.Url, "https://example.com/file.pdf"))));
        var editor = new EditorViewModel(document);
        var registry = BlockViewRegistry.CreateDefault();
        try
        {
            Assert.Equal(3, editor.Blocks.Count);
            foreach (var block in editor.Blocks)
            {
                Assert.IsType<LinkCardBlockViewModel>(block);
                Assert.IsType<LinkCardBlockView>(registry.CreateView(block));
            }
        }
        finally
        {
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CreateViewFallsBackToUnsupportedForUnknownBlockViewModelTypes()
    {
        var editor = new EditorViewModel(BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "seed")));
        var registry = BlockViewRegistry.CreateDefault();
        var vm = new CustomCustomCalloutViewModel(
            editor,
            BlockTestSupport.NonTextBlock("card"),
            new NodePath(0),
            0);

        var view = registry.CreateView(vm);

        Assert.IsType<UnsupportedBlockView>(view);
        editor.Dispose();
    }

    [AvaloniaFact]
    public void RegisterSupportsCustomViewTypesFactoryOverloadsAndBaseTypeLookup()
    {
        var editor = new EditorViewModel(BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "seed")));
        var node = BlockTestSupport.NonTextBlock("card");
        var vm = new CustomCustomCalloutViewModel(editor, node, new NodePath(0), 0);
        var registry = BlockViewRegistry.CreateDefault();

        registry.Register<CustomCustomCalloutViewModel, CustomCalloutView>();
        Assert.IsType<CustomCalloutView>(registry.CreateView(vm));

        CustomCustomCalloutViewModel? seen = null;
        var factoryRegistry = new BlockViewRegistry();
        factoryRegistry.Register<CustomCustomCalloutViewModel>(block =>
        {
            seen = block;
            return new Border();
        });
        Assert.IsType<Border>(factoryRegistry.CreateView(vm));
        Assert.Same(vm, seen);

        var baseRegistry = new BlockViewRegistry();
        baseRegistry.Register<CustomBlockViewModel, CustomCalloutView>();
        var derived = new DerivedCustomBlockViewModel(
            editor,
            BlockTestSupport.NonTextBlock("callout_derived"),
            new NodePath(0),
            0);
        Assert.IsType<CustomCalloutView>(baseRegistry.CreateView(derived));
        editor.Dispose();
    }
}
