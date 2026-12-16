using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfaceBindingTests
{
    private sealed class CustomParagraphView : UserControl
    {
        public CustomParagraphView()
        {
            var list = new BlockListView { Classes = { "block-children" } };
            DataContextChanged += (_, _) =>
            {
                if (DataContext is BlockViewModel block)
                {
                    list.Blocks = block.Children;
                }
            };
            Content = list;
        }
    }

    [AvaloniaFact]
    public void ReplacingOrClearingEditorRefreshesRootBlockList()
    {
        var firstEditor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "first")),
            new NodePath(0),
            0);
        var secondEditor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "second")),
            new NodePath(0),
            0);
        var surface = new EditorSurface { Editor = firstEditor };
        var window = TestThemeSupport.ShowSurface(surface);
        try
        {
            Assert.Single(surface.EnumerateRealizedLines());
            Assert.Equal("first", Assert.Single(surface.EnumerateRealizedLines()).Line.Content?.Text);
            Assert.Same(firstEditor.Blocks, surface.RootBlockList?.Blocks);

            surface.Editor = secondEditor;
            surface.UpdateLayout();

            Assert.Same(secondEditor.Blocks, surface.RootBlockList?.Blocks);
            var secondLine = Assert.Single(surface.EnumerateRealizedLines());
            Assert.Equal("second", secondLine.Line.Content?.Text);

            surface.Editor = null;
            surface.UpdateLayout();

            Assert.Null(surface.RootBlockList?.Blocks);
            Assert.Empty(surface.EnumerateRealizedLines());
        }
        finally
        {
            window.Close();
            firstEditor.Dispose();
            secondEditor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SurfaceViewRegistryFlowsIntoNestedChildLists()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.Paragraph,
                "parent",
                children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "child")]));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var registry = BlockViewRegistry.CreateDefault();
        registry.Register<ParagraphBlockViewModel, CustomParagraphView>();
        var surface = new EditorSurface
        {
            Editor = editor,
            ViewRegistry = registry,
        };
        var window = TestThemeSupport.ShowSurface(surface);
        try
        {
            var paragraph = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var child = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(paragraph.Children));
            Assert.IsType<CustomParagraphView>(surface.FindBlockView(paragraph));
            Assert.IsType<CustomParagraphView>(surface.FindBlockView(child));
            Assert.Equal(2, surface.GetVisualDescendants().OfType<CustomParagraphView>().Count());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ChangingSurfaceViewRegistryRebuildsRealizedViews()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "parent")),
            new NodePath(0),
            0);
        var surface = new EditorSurface { Editor = editor };
        var window = TestThemeSupport.ShowSurface(surface);
        try
        {
            var paragraph = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            Assert.IsType<ParagraphBlockView>(surface.FindBlockView(paragraph));

            var registry = BlockViewRegistry.CreateDefault();
            registry.Register<ParagraphBlockViewModel, CustomParagraphView>();
            surface.ViewRegistry = registry;
            surface.UpdateLayout();

            Assert.IsType<CustomParagraphView>(surface.FindBlockView(paragraph));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
