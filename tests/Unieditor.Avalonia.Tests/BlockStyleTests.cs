using Avalonia;
using Avalonia.Controls;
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

public sealed class BlockStyleTests
{
    [AvaloniaFact]
    public void ResourceOverridesRestyleBlockViewsWithoutCodeChanges()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.CreateComplexDocument(),
            new NodePath(0),
            0);
        var overrides = new ResourceDictionary
        {
            ["UnieditorHeading1FontSize"] = 52d,
            ["UnieditorTextBrush"] = new SolidColorBrush(Color.Parse("#FF00AA00")),
            ["UnieditorBlockMarkerBrush"] = new SolidColorBrush(Color.Parse("#FFFF0000")),
            ["UnieditorListIndent"] = new Thickness(10, 0, 0, 0),
            ["UnieditorDividerThickness"] = 3d,
            ["UnieditorDividerBrush"] = new SolidColorBrush(Color.Parse("#FF0000FF")),
            ["UnieditorBlockPadding"] = new Thickness(4, 6),
        };
        var window = TestThemeSupport.ShowEditor(editor, overrides: overrides);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var heading = editor.EnumerateBlocks()
                .OfType<HeadingBlockViewModel>()
                .Single(block => block.Level == 1);
            var headingView = Assert.IsType<HeadingBlockView>(surface.FindBlockView(heading));
            var headingLine = Assert.Single(headingView.GetVisualDescendants().OfType<RichTextLine>());
            Assert.Equal(52d, headingLine.FontSize);
            var headingForeground = Assert.IsAssignableFrom<ISolidColorBrush>(headingLine.Foreground);
            Assert.Equal(Color.Parse("#FF00AA00"), headingForeground.Color);

            var paragraph = Assert.IsType<ParagraphBlockViewModel>(BlockTestSupport.FindBlock(editor, "plain bolditaliccodelinkdecorated\uFFFC"));
            var paragraphView = Assert.IsType<ParagraphBlockView>(surface.FindBlockView(paragraph));
            Assert.Equal(new Thickness(4, 6), paragraphView.Margin);
            var paragraphLine = Assert.IsType<RichTextLine>(surface.FindLine(paragraph));
            Assert.Equal(16d, paragraphLine.FontSize);
            var paragraphForeground = Assert.IsAssignableFrom<ISolidColorBrush>(paragraphLine.Foreground);
            Assert.Equal(Color.Parse("#FF00AA00"), paragraphForeground.Color);

            var bulletMarker = surface.GetVisualDescendants()
                .OfType<TextBlock>()
                .First(marker => marker.Classes.Contains("bullet-marker"));
            var markerForeground = Assert.IsAssignableFrom<ISolidColorBrush>(bulletMarker.Foreground);
            Assert.Equal(Color.Parse("#FFFF0000"), markerForeground.Color);

            var childList = Assert.Single(
                paragraphView.GetVisualDescendants().OfType<BlockListView>(),
                list => ReferenceEquals(list.DataContext, paragraph));
            Assert.Equal(new Thickness(10, 0, 0, 0), childList.Margin);

            var divider = editor.EnumerateBlocks().OfType<DividerBlockViewModel>().Single();
            var dividerView = Assert.IsType<DividerBlockView>(surface.FindBlockView(divider));
            var dividerRule = Assert.Single(
                dividerView.GetVisualDescendants().OfType<Border>(),
                border => border.Classes.Contains("divider-rule"));
            Assert.Equal(3d, dividerRule.Height);
            var dividerBrush = Assert.IsAssignableFrom<ISolidColorBrush>(dividerRule.Background);
            Assert.Equal(Color.Parse("#FF0000FF"), dividerBrush.Color);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
