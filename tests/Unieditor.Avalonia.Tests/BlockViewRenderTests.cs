using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class BlockViewRenderTests
{
    [AvaloniaFact]
    public void SurfaceRendersAllBuiltInBlocksNestedChildrenAndInlineMarks()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.CreateComplexDocument(),
            new NodePath(0),
            4);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var expectedBlocks = editor.EnumerateBlocks().OfType<TextBlockViewModel>().ToList();
            var realized = surface.EnumerateRealizedLines().ToList();
            Assert.Equal(expectedBlocks.Count, realized.Count);

            foreach (var block in expectedBlocks)
            {
                var line = surface.FindLine(block);
                Assert.NotNull(line);
                Assert.Same(block, line.DataContext);
                Assert.Same(block.Content, line.Content);
                Assert.Equal(block.SelectionStart, line.SelectionStart);
                Assert.Equal(block.SelectionEnd, line.SelectionEnd);
                Assert.Equal(block.HasCaret, line.HasCaret);
                Assert.Equal(block.CaretOffset, line.CaretOffset);
                Assert.Equal(block.CompositionStart, line.CompositionStart);
                Assert.Equal(block.CompositionLength, line.CompositionLength);
            }

            var paragraph = Assert.IsType<ParagraphBlockViewModel>(BlockTestSupport.FindBlock(editor, "plain bolditaliccodelinkdecorated\uFFFC"));
            var paragraphLine = Assert.IsType<RichTextLine>(surface.FindLine(paragraph));
            Assert.True(paragraphLine.HasCaret);
            Assert.Equal(4, paragraphLine.CaretOffset);
            Assert.Equal(4, paragraphLine.SelectionStart);
            Assert.Equal(4, paragraphLine.SelectionEnd);
            Assert.Same(paragraph.Content, paragraphLine.Content);
            Assert.Equal(7, paragraphLine.Content!.Runs.Count);
            Assert.True(paragraphLine.Content.Runs.Single(run => run.Text == "bold").Bold);
            Assert.True(paragraphLine.Content.Runs.Single(run => run.Text == "italic").Italic);
            Assert.True(paragraphLine.Content.Runs.Single(run => run.Text == "code").Code);
            Assert.Equal(
                "https://example.com",
                paragraphLine.Content.Runs.Single(run => run.Text == "link").Href);
            var decorated = paragraphLine.Content.Runs.Single(run => run.Text == "decorated");
            Assert.True(decorated.Underline);
            Assert.True(decorated.Strikethrough);
            var math = paragraphLine.Content.Runs.Single(run => run.Text == "\uFFFC");
            Assert.Equal("x^2", math.InlineMath);

            var expectedSizes = new[] { 30d, 24d, 20d, 18d, 16d, 14d };
            var expectedLineHeights = new[] { 39d, 31.2d, 26d, 24d, 24d, 21d };
            for (var level = 1; level <= 6; level++)
            {
                var heading = editor.EnumerateBlocks()
                    .OfType<HeadingBlockViewModel>()
                    .Single(block => block.Level == level);
                var headingView = Assert.IsType<HeadingBlockView>(surface.FindBlockView(heading));
                Assert.Contains($"heading-{level}", headingView.Classes);
                var headingLine = Assert.IsType<RichTextLine>(surface.FindLine(heading));
                Assert.Equal(expectedSizes[level - 1], headingLine.FontSize);
                Assert.Equal(expectedLineHeights[level - 1], headingLine.LineHeight, precision: 1);
                Assert.Equal(FontWeight.SemiBold, headingLine.FontWeight);
            }

            var bulletMarkers = surface.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(text => text.Classes.Contains("bullet-marker"))
                .ToList();
            Assert.Equal(2, bulletMarkers.Count);
            Assert.All(bulletMarkers, marker =>
            {
                Assert.Equal("•", marker.Text);
                Assert.IsType<BulletedListBlockViewModel>(marker.DataContext);
                Assert.Equal(16d, marker.FontSize);
            });

            var numberedMarkers = surface.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(text => text.Classes.Contains("numbered-marker"))
                .ToList();
            Assert.Equal(3, numberedMarkers.Count);
            var numberedTwo = editor.EnumerateBlocks()
                .OfType<NumberedListBlockViewModel>()
                .Single(block => block.Content.Text == "numbered two");
            Assert.Equal(2, numberedTwo.Ordinal);
            var numberedTwoMarker = Assert.Single(numberedMarkers, marker => ReferenceEquals(marker.DataContext, numberedTwo));
            Assert.Equal("2.", numberedTwoMarker.Text);
            Assert.All(numberedMarkers, marker =>
            {
                var block = Assert.IsType<NumberedListBlockViewModel>(marker.DataContext);
                Assert.Equal($"{block.Ordinal}.", marker.Text);
            });

            var checkBoxes = surface.GetVisualDescendants().OfType<CheckBox>().ToList();
            Assert.Equal(2, checkBoxes.Count);
            var checkedTodo = editor.EnumerateBlocks()
                .OfType<TodoBlockViewModel>()
                .Single(block => block.Content.Text == "checked task");
            var openTodo = editor.EnumerateBlocks()
                .OfType<TodoBlockViewModel>()
                .Single(block => block.Content.Text == "open task");
            Assert.True(checkedTodo.IsChecked);
            Assert.False(openTodo.IsChecked);
            var checkedBox = Assert.Single(checkBoxes, box => ReferenceEquals(box.DataContext, checkedTodo));
            var openBox = Assert.Single(checkBoxes, box => ReferenceEquals(box.DataContext, openTodo));
            Assert.True(checkedBox.IsChecked);
            Assert.False(openBox.IsChecked);
            Assert.NotNull(checkedBox.Command);
            Assert.NotNull(openBox.Command);

            var divider = editor.EnumerateBlocks().OfType<DividerBlockViewModel>().Single();
            var dividerView = Assert.IsType<DividerBlockView>(surface.FindBlockView(divider));
            Assert.Empty(dividerView.GetVisualDescendants().OfType<RichTextLine>());
            var dividerRule = Assert.Single(dividerView.GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("divider-rule"));
            Assert.NotNull(dividerRule.Background);
            Assert.Equal(1d, dividerRule.Height);

            var quote = editor.EnumerateBlocks().OfType<QuoteBlockViewModel>().Single();
            var quoteView = Assert.IsType<QuoteBlockView>(surface.FindBlockView(quote));
            var quoteChrome = Assert.Single(quoteView.GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("quote-chrome"));
            Assert.NotNull(quoteChrome.BorderBrush);
            Assert.NotNull(quoteChrome.Background);
            Assert.Equal(new Thickness(3, 0, 0, 0), quoteChrome.BorderThickness);
            Assert.NotNull(surface.FindLine(Assert.IsType<ParagraphBlockViewModel>(Assert.Single(quote.Children))));

            var unsupported = editor.EnumerateBlocks().OfType<UnsupportedBlockViewModel>().Single();
            var unsupportedView = Assert.IsType<UnsupportedBlockView>(surface.FindBlockView(unsupported));
            var unsupportedLabel = Assert.Single(unsupportedView.GetVisualDescendants().OfType<TextBlock>(), text => text.Classes.Contains("unsupported-label"));
            Assert.Equal("card", unsupportedLabel.Text);
            var calloutChild = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(unsupported.Children));
            Assert.NotNull(surface.FindLine(calloutChild));
            Assert.IsType<ParagraphBlockView>(surface.FindBlockView(calloutChild));

            foreach (var parent in editor.EnumerateBlocks().Where(block => block.HasChildren))
            {
                Assert.NotNull(surface.FindBlockView(parent));
                foreach (var child in parent.Children)
                {
                    if (child is TextBlockViewModel textChild)
                    {
                        Assert.NotNull(surface.FindLine(textChild));
                    }

                    Assert.NotNull(surface.FindBlockView(child));
                }
            }

            var parentParagraphView = Assert.IsType<ParagraphBlockView>(surface.FindBlockView(paragraph));
            var childList = Assert.Single(parentParagraphView.GetVisualDescendants().OfType<BlockListView>(), list => ReferenceEquals(list.DataContext, paragraph));
            Assert.Equal(new Thickness(32, 0, 0, 0), childList.Margin);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TodoCheckBoxCommandTogglesCheckedStateThroughDocument()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.CreateComplexDocument(),
            new NodePath(0),
            0);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var todo = editor.EnumerateBlocks()
                .OfType<TodoBlockViewModel>()
                .Single(block => block.Content.Text == "checked task");
            var box = surface.GetVisualDescendants()
                .OfType<CheckBox>()
                .Single(candidate => ReferenceEquals(candidate.DataContext, todo));
            Assert.True(box.IsChecked);

            Assert.NotNull(box.Command);
            Assert.True(box.Command.CanExecute(null));
            box.Command.Execute(null);

            Assert.False(todo.IsChecked);
            Assert.False(box.IsChecked);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SelectionAndCaretBindingsFollowEditorViewModelChanges()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "beta"));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 2);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var firstLine = Assert.IsType<RichTextLine>(surface.FindLine(first));
            var secondLine = Assert.IsType<RichTextLine>(surface.FindLine(second));

            Assert.True(firstLine.HasCaret);
            Assert.Equal(2, firstLine.CaretOffset);
            Assert.Equal(2, firstLine.SelectionStart);
            Assert.Equal(2, firstLine.SelectionEnd);
            Assert.False(secondLine.HasCaret);
            Assert.Equal(-1, secondLine.CaretOffset);

            editor.SetSelection(new DocumentSelection(new NodePath(0), 1, 4));

            Assert.Equal(1, firstLine.SelectionStart);
            Assert.Equal(4, firstLine.SelectionEnd);
            Assert.False(firstLine.HasCaret);
            Assert.Equal(-1, firstLine.CaretOffset);
            Assert.Equal(-1, secondLine.SelectionStart);

            editor.SetCaret(new DocumentPosition(new NodePath(1), 2));

            Assert.Equal(-1, firstLine.SelectionStart);
            Assert.Equal(-1, firstLine.SelectionEnd);
            Assert.False(firstLine.HasCaret);
            Assert.True(secondLine.HasCaret);
            Assert.Equal(2, secondLine.CaretOffset);
            Assert.Equal(2, secondLine.SelectionStart);

            editor.SetCaret(new DocumentPosition(new NodePath(0), 5));
            editor.InsertText("!");

            Assert.Equal("alpha!", first.Content.Text);
            Assert.Equal("alpha!", firstLine.Content?.Text);
            Assert.True(firstLine.HasCaret);
            Assert.Equal(6, firstLine.CaretOffset);
            Assert.Equal(6, firstLine.SelectionStart);
            Assert.Equal(6, firstLine.SelectionEnd);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
