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
    private sealed class CalloutBlockViewModel : BlockViewModel
    {
        public CalloutBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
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

    private sealed class CalloutBlockView : UserControl
    {
    }

    [AvaloniaFact]
    public void CreateDefaultMapsEveryBuiltInBlockViewModelToItsView()
    {
        var editor = new EditorViewModel(BlockTestSupport.CreateComplexDocument());
        var registry = BlockViewRegistry.CreateDefault();

        Assert.True(registry.Count >= 8);
        var expected = new Dictionary<Type, Type>
        {
            [typeof(ParagraphBlockViewModel)] = typeof(ParagraphBlockView),
            [typeof(HeadingBlockViewModel)] = typeof(HeadingBlockView),
            [typeof(BulletedListBlockViewModel)] = typeof(BulletedListBlockView),
            [typeof(NumberedListBlockViewModel)] = typeof(NumberedListBlockView),
            [typeof(TodoBlockViewModel)] = typeof(TodoBlockView),
            [typeof(QuoteBlockViewModel)] = typeof(QuoteBlockView),
            [typeof(DividerBlockViewModel)] = typeof(DividerBlockView),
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
    public void CreateViewFallsBackToUnsupportedForUnknownBlockViewModelTypes()
    {
        var editor = new EditorViewModel(BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "seed")));
        var registry = BlockViewRegistry.CreateDefault();
        var vm = new CalloutBlockViewModel(
            editor,
            BlockTestSupport.NonTextBlock("callout"),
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
        var node = BlockTestSupport.NonTextBlock("callout");
        var vm = new CalloutBlockViewModel(editor, node, new NodePath(0), 0);
        var registry = BlockViewRegistry.CreateDefault();

        registry.Register<CalloutBlockViewModel, CalloutBlockView>();
        Assert.IsType<CalloutBlockView>(registry.CreateView(vm));

        CalloutBlockViewModel? seen = null;
        var factoryRegistry = new BlockViewRegistry();
        factoryRegistry.Register<CalloutBlockViewModel>(block =>
        {
            seen = block;
            return new Border();
        });
        Assert.IsType<Border>(factoryRegistry.CreateView(vm));
        Assert.Same(vm, seen);

        var baseRegistry = new BlockViewRegistry();
        baseRegistry.Register<CustomBlockViewModel, CalloutBlockView>();
        var derived = new DerivedCustomBlockViewModel(
            editor,
            BlockTestSupport.NonTextBlock("callout_derived"),
            new NodePath(0),
            0);
        Assert.IsType<CalloutBlockView>(baseRegistry.CreateView(derived));
        editor.Dispose();
    }
}
