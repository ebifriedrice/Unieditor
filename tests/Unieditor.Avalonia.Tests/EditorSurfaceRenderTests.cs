using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfaceRenderTests
{
    [AvaloniaFact]
    public void SurfaceRendersComplexDocumentFrame()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.CreateComplexDocument(),
            new NodePath(0),
            4);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Assert.True(surface.EnumerateRealizedLines().Any());

            var frame = window.CaptureRenderedFrame();

            Assert.NotNull(frame);
            try
            {
                Assert.True(frame.PixelSize.Width > 0);
                Assert.True(frame.PixelSize.Height > 0);
            }
            finally
            {
                frame.Dispose();
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PageColumnUsesNotionWidthPaddingAndStretchingBlockViews()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.CreateComplexDocument(),
            new NodePath(0),
            0);
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var background = Assert.IsAssignableFrom<ISolidColorBrush>(surface.Background);
            Assert.Equal(Color.Parse("#FFFFFFFF"), background.Color);

            var page = Assert.Single(
                surface.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_Page");
            Assert.Equal(720d, page.MaxWidth);
            Assert.Equal(new Thickness(0), page.Padding);
            Assert.Equal(720d, page.Bounds.Width, precision: 1);
            var pageBlocks = Assert.Single(
                surface.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_PageBlocks");
            Assert.Equal(new Thickness(24, 32, 24, 80), pageBlocks.Padding);
            Assert.Equal(720d, pageBlocks.Bounds.Width, precision: 1);

            var paragraph = Assert.IsType<ParagraphBlockViewModel>(
                BlockTestSupport.FindBlock(editor, "plain bolditaliccodelinkdecorated\uFFFC"));
            var paragraphView = Assert.IsType<ParagraphBlockView>(surface.FindBlockView(paragraph));
            Assert.True(surface.RootBlockList is not null);
            Assert.Equal(surface.RootBlockList!.Bounds.Width, paragraphView.Bounds.Width, precision: 1);
            Assert.Equal(672d, paragraphView.Bounds.Width, precision: 1);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PhoneWidthKeepsPageAndBlocksInsideViewport()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "A phone-width paragraph that should wrap cleanly."),
            BlockTestSupport.TextBlock(BlockTypes.BulletedList, "phone list item"));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var window = TestThemeSupport.ShowEditor(editor, width: 320, height: 480);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            surface.UpdateLayout();

            var page = Assert.Single(
                surface.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_Page");
            Assert.True(page.Bounds.Width <= 320.5d);
            Assert.True(page.Bounds.Width > 0d);

            var paragraph = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var paragraphView = Assert.IsType<ParagraphBlockView>(surface.FindBlockView(paragraph));
            Assert.True(paragraphView.Bounds.Width > 0d);
            Assert.True(paragraphView.Bounds.Right <= surface.Bounds.Width + 0.5d);
            var line = Assert.IsType<RichTextLine>(surface.FindLine(paragraph));
            Assert.True(line.LineCount > 1);
            Assert.True(line.Bounds.Width <= paragraphView.Bounds.Width);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
