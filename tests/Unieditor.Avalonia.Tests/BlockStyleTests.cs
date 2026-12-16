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
    public void DefaultBlockStylesFollowNotionTypographyAndRhythm()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.CreateComplexDocument(),
            new NodePath(0),
            0);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);

            var paragraph = Assert.IsType<ParagraphBlockViewModel>(BlockTestSupport.FindBlock(editor, "plain bolditaliccodelinkdecorated\uFFFC"));
            var paragraphView = Assert.IsType<ParagraphBlockView>(surface.FindBlockView(paragraph));
            Assert.Equal(new Thickness(6), paragraphView.Padding);
            Assert.Equal(new Thickness(0), paragraphView.Margin);
            var paragraphLine = Assert.IsType<RichTextLine>(surface.FindLine(paragraph));
            Assert.Equal(16d, paragraphLine.FontSize);
            Assert.Equal(24d, paragraphLine.LineHeight);
            Assert.Equal(FontWeight.Normal, paragraphLine.FontWeight);
            var lineOrigin = paragraphLine.TranslatePoint(default, paragraphView);
            Assert.NotNull(lineOrigin);
            Assert.Equal(6d, lineOrigin.Value.X, precision: 1);
            Assert.Equal(6d, lineOrigin.Value.Y, precision: 1);
            var foreground = Assert.IsAssignableFrom<ISolidColorBrush>(paragraphLine.Foreground);
            Assert.Equal(Color.Parse("#FF2C2C2B"), foreground.Color);

            double[] headingSizes = [30d, 24d, 20d, 18d, 16d, 14d];
            double[] headingLineHeights = [39d, 31.2d, 26d, 24d, 24d, 21d];
            double[] headingTopPaddings = [30d, 26d, 22d, 18d, 16d, 14d];
            for (var level = 1; level <= 6; level++)
            {
                var heading = editor.EnumerateBlocks()
                    .OfType<HeadingBlockViewModel>()
                    .Single(block => block.Level == level);
                var headingView = Assert.IsType<HeadingBlockView>(surface.FindBlockView(heading));
                var headingLine = Assert.IsType<RichTextLine>(surface.FindLine(heading));
                Assert.Equal(new Thickness(6, headingTopPaddings[level - 1], 6, 6), headingView.Padding);
                Assert.Equal(headingSizes[level - 1], headingLine.FontSize);
                Assert.Equal(headingLineHeights[level - 1], headingLine.LineHeight, precision: 1);
                Assert.Equal(FontWeight.SemiBold, headingLine.FontWeight);
            }

            var bullet = editor.EnumerateBlocks()
                .OfType<BulletedListBlockViewModel>()
                .Single(block => block.Content.Text == "bullet item");
            var bulletView = Assert.IsType<BulletedListBlockView>(surface.FindBlockView(bullet));
            var bulletMarker = Assert.Single(
                bulletView.GetVisualDescendants().OfType<TextBlock>(),
                marker => marker.Classes.Contains("bullet-marker") && ReferenceEquals(marker.DataContext, bullet));
            Assert.Equal(16d, bulletMarker.FontSize);
            Assert.Equal(24d, bulletMarker.LineHeight);
            Assert.Equal(24d, bulletMarker.Width);
            Assert.Equal(new Thickness(2, 0, 0, 0), bulletMarker.Margin);
            Assert.Equal("•", bulletMarker.Text);

            var numberedOne = Assert.IsType<NumberedListBlockViewModel>(BlockTestSupport.FindBlock(editor, "numbered one"));
            var numberedTwo = Assert.IsType<NumberedListBlockViewModel>(BlockTestSupport.FindBlock(editor, "numbered two"));
            var numberedOneView = Assert.IsType<NumberedListBlockView>(surface.FindBlockView(numberedOne));
            var numberedTwoView = Assert.IsType<NumberedListBlockView>(surface.FindBlockView(numberedTwo));
            Assert.Equal(new Thickness(6, 1, 6, 1), numberedOneView.Padding);
            Assert.Equal(new Thickness(6, 1, 6, 1), numberedTwoView.Padding);
            Assert.Equal(new Thickness(32, 0, 0, 0), bulletView.GetVisualDescendants()
                .OfType<BlockListView>()
                .Single(list => ReferenceEquals(list.DataContext, bullet))
                .Margin);

            var checkedTodo = editor.EnumerateBlocks()
                .OfType<TodoBlockViewModel>()
                .Single(block => block.Content.Text == "checked task");
            var checkedTodoView = Assert.IsType<TodoBlockView>(surface.FindBlockView(checkedTodo));
            var checkBox = Assert.Single(checkedTodoView.GetVisualDescendants().OfType<CheckBox>());
            Assert.Equal(16d, checkBox.Width);
            Assert.Equal(16d, checkBox.Height);
            Assert.Equal(new Thickness(6, 4, 4, 0), checkBox.Margin);
            Assert.Equal(16d, checkBox.Bounds.Width, precision: 1);
            Assert.Equal(16d, checkBox.Bounds.Height, precision: 1);
            Assert.Equal(Color.Parse("#FF2383E2"), Assert.IsAssignableFrom<ISolidColorBrush>(checkBox.Background).Color);
            Assert.Equal(Color.Parse("#FF2383E2"), Assert.IsAssignableFrom<ISolidColorBrush>(checkBox.BorderBrush).Color);
            var checkedBorder = Assert.Single(
                checkedTodoView.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_CheckBoxBorder");
            Assert.Equal(16d, checkedBorder.Bounds.Width, precision: 1);
            Assert.Equal(16d, checkedBorder.Bounds.Height, precision: 1);
            var checkedGlyph = Assert.IsType<Icon>(Assert.Single(
                checkedTodoView.GetVisualDescendants().OfType<Icon>(),
                icon => icon.Classes.Contains("todo-check-glyph")));
            Assert.True(checkedGlyph.IsVisible);
            Assert.NotNull(checkedGlyph.ResolvedGeometry);
            Assert.Equal(14d, checkedGlyph.Size);
            Assert.Equal(Color.Parse("#FFFFFFFF"), Assert.IsAssignableFrom<ISolidColorBrush>(checkedGlyph.Foreground).Color);
            var glyphCenter = checkedGlyph.TranslatePoint(
                new Point(checkedGlyph.Bounds.Width / 2d, checkedGlyph.Bounds.Height / 2d),
                checkedBorder);
            Assert.NotNull(glyphCenter);
            Assert.Equal(8d, glyphCenter.Value.X, precision: 1);
            Assert.Equal(8d, glyphCenter.Value.Y, precision: 1);

            var openTodo = editor.EnumerateBlocks()
                .OfType<TodoBlockViewModel>()
                .Single(block => block.Content.Text == "open task");
            var openTodoView = Assert.IsType<TodoBlockView>(surface.FindBlockView(openTodo));
            var openGlyph = Assert.IsType<Icon>(Assert.Single(
                openTodoView.GetVisualDescendants().OfType<Icon>(),
                icon => icon.Classes.Contains("todo-check-glyph")));
            Assert.False(openGlyph.IsVisible);

            var quote = editor.EnumerateBlocks().OfType<QuoteBlockViewModel>().Single();
            var quoteView = Assert.IsType<QuoteBlockView>(surface.FindBlockView(quote));
            var quoteChrome = Assert.Single(
                quoteView.GetVisualDescendants().OfType<Border>(),
                border => border.Classes.Contains("quote-chrome"));
            Assert.Equal(new Thickness(3, 0, 0, 0), quoteChrome.BorderThickness);
            Assert.Equal(new Thickness(14, 6, 14, 6), quoteChrome.Padding);
            Assert.Equal(Color.Parse("#00000000"), Assert.IsAssignableFrom<ISolidColorBrush>(quoteChrome.Background).Color);

            var divider = editor.EnumerateBlocks().OfType<DividerBlockViewModel>().Single();
            var dividerView = Assert.IsType<DividerBlockView>(surface.FindBlockView(divider));
            var dividerRule = Assert.Single(
                dividerView.GetVisualDescendants().OfType<Border>(),
                border => border.Classes.Contains("divider-rule"));
            Assert.Equal(1d, dividerRule.Height);
            Assert.Equal(new Thickness(0, 4), dividerRule.Margin);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void FirstListItemKeepsTopRhythmWhileFollowingItemsCluster()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.BulletedList, "first"),
            BlockTestSupport.TextBlock(BlockTypes.BulletedList, "second"),
            BlockTestSupport.TextBlock(BlockTypes.BulletedList, "third"));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var blocks = editor.Blocks.Cast<BulletedListBlockViewModel>().ToList();
            var views = blocks
                .Select(block => Assert.IsType<BulletedListBlockView>(surface.FindBlockView(block)))
                .ToList();
            Assert.Equal(new Thickness(6, 6, 6, 1), views[0].Padding);
            Assert.Equal(new Thickness(6, 1, 6, 1), views[1].Padding);
            Assert.Equal(new Thickness(6, 1, 6, 1), views[2].Padding);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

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
            ["UnieditorHeading1LineHeight"] = 60d,
            ["UnieditorBodyLineHeight"] = 30d,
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
            Assert.Equal(60d, headingLine.LineHeight);
            var headingForeground = Assert.IsAssignableFrom<ISolidColorBrush>(headingLine.Foreground);
            Assert.Equal(Color.Parse("#FF00AA00"), headingForeground.Color);

            var paragraph = Assert.IsType<ParagraphBlockViewModel>(BlockTestSupport.FindBlock(editor, "plain bolditaliccodelinkdecorated\uFFFC"));
            var paragraphView = Assert.IsType<ParagraphBlockView>(surface.FindBlockView(paragraph));
            Assert.Equal(new Thickness(4, 6), paragraphView.Padding);
            Assert.Equal(new Thickness(0), paragraphView.Margin);
            var paragraphLine = Assert.IsType<RichTextLine>(surface.FindLine(paragraph));
            Assert.Equal(16d, paragraphLine.FontSize);
            Assert.Equal(30d, paragraphLine.LineHeight);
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

    [AvaloniaFact]
    public void EmojiSurfacesUseColorEmojiFontFamilyToken()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            BlockTestSupport.Attrs(
                (AttributeKeys.PageTitle, "Emoji"),
                (AttributeKeys.PageIcon, "📔")),
            children:
            [
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body"),
                BlockTestSupport.TextBlock(
                    BlockTypes.Callout,
                    "tip",
                    BlockTestSupport.Attrs((AttributeKeys.Icon, "🔥"))),
            ]));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var callout = Assert.IsType<CalloutBlockViewModel>(editor.Blocks[1]);
            var calloutView = Assert.IsType<CalloutBlockView>(surface.FindBlockView(callout));
            var calloutIcon = Assert.Single(
                calloutView.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("callout-icon"));
            Assert.Contains("Noto Color Emoji", calloutIcon.FontFamily.Name);

            var pageIcon = Assert.Single(
                surface.PageHeader!.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("page-icon"));
            Assert.Contains("Noto Color Emoji", pageIcon.FontFamily.Name);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

}
