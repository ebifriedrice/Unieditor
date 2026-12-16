using Unieditor.Core.Documents;
using Unieditor.Core.Text;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class BlockTreeTests
{
    [Fact]
    public void BlankDocumentBuildsSingleParagraphBlock()
    {
        var document = Document.Blank();
        var editor = new EditorViewModel(document);

        var paragraph = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(document.Root.Children[0].Id, paragraph.Id);
        Assert.Same(document.Root.Children[0], paragraph.Node);
        Assert.Equal(BlockTypes.Paragraph, paragraph.Type);
        Assert.Equal(new NodePath(0), paragraph.Path);
        Assert.Equal(0, paragraph.Depth);
        Assert.True(paragraph.IsTextBlock);
        Assert.True(paragraph.Content.IsEmpty);
        Assert.Empty(paragraph.Children);
        Assert.False(paragraph.HasChildren);
        Assert.Equal(-1, paragraph.SelectionStart);
        Assert.Equal(-1, paragraph.SelectionEnd);
        Assert.Equal(-1, paragraph.CaretOffset);
        Assert.False(paragraph.HasCaret);
        Assert.Equal(-1, paragraph.CompositionStart);
        Assert.Equal(0, paragraph.CompositionLength);
    }

    [Fact]
    public void ComplexDocumentBuildsTypedViewModelsContentChildrenAndOrdinals()
    {
        var nestedParagraph = TestHelpers.Paragraph("child");
        var parentParagraph = new Node(
            BlockTypes.Paragraph,
            delta: TextDelta.FromPlainText("parent"),
            children: [nestedParagraph]);
        var heading = TestHelpers.TextBlock(
            BlockTypes.Heading,
            "Title",
            TestHelpers.Attrs((AttributeKeys.Level, 3)));
        var defaultHeading = TestHelpers.TextBlock(BlockTypes.Heading, "Default");
        var bulleted = TestHelpers.TextBlock(BlockTypes.BulletedList, "bullet");
        var nestedNumbered = TestHelpers.TextBlock(BlockTypes.NumberedList, "sub one");
        var firstNumbered = TestHelpers.TextBlock(
            BlockTypes.NumberedList,
            "one",
            children: [nestedNumbered]);
        var secondNumbered = TestHelpers.TextBlock(BlockTypes.NumberedList, "two");
        var paragraphBreak = TestHelpers.Paragraph("break");
        var resetNumbered = TestHelpers.TextBlock(BlockTypes.NumberedList, "reset");
        var checkedTodo = TestHelpers.TextBlock(
            BlockTypes.TodoList,
            "done",
            TestHelpers.Attrs((AttributeKeys.Checked, true)));
        var openTodo = TestHelpers.TextBlock(BlockTypes.TodoList, "open");
        var quote = TestHelpers.TextBlock(BlockTypes.Quote, "quoted");
        var divider = TestHelpers.NonTextBlock(BlockTypes.Divider);
        var unknownChild = TestHelpers.Paragraph("inside callout");
        var unknown = TestHelpers.NonTextBlock(
            "callout",
            TestHelpers.Attrs(("color", "blue")),
            [unknownChild]);

        var document = TestHelpers.Page(
            parentParagraph,
            heading,
            defaultHeading,
            bulleted,
            firstNumbered,
            secondNumbered,
            paragraphBreak,
            resetNumbered,
            checkedTodo,
            openTodo,
            quote,
            divider,
            unknown);
        var editor = new EditorViewModel(document);

        Assert.Equal(13, editor.Blocks.Count);
        Assert.All(editor.Blocks, block => Assert.Equal(0, block.Depth));

        var parent = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        Assert.Equal("parent", parent.Content.Text);
        Assert.Equal(new NodePath(0), parent.Path);
        Assert.True(parent.HasChildren);
        var child = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(parent.Children));
        Assert.Equal("child", child.Content.Text);
        Assert.Equal(new NodePath(0, 0), child.Path);
        Assert.Equal(1, child.Depth);

        var title = Assert.IsType<HeadingBlockViewModel>(editor.Blocks[1]);
        Assert.Equal(3, title.Level);
        Assert.Equal("Title", title.Content.Text);
        var defaultHeadingViewModel = Assert.IsType<HeadingBlockViewModel>(editor.Blocks[2]);
        Assert.Equal(1, defaultHeadingViewModel.Level);

        var bullet = Assert.IsType<BulletedListBlockViewModel>(editor.Blocks[3]);
        Assert.Equal("bullet", bullet.Content.Text);

        var numberedOne = Assert.IsType<NumberedListBlockViewModel>(editor.Blocks[4]);
        Assert.Equal(1, numberedOne.Ordinal);
        Assert.Equal(new NodePath(4), numberedOne.Path);
        Assert.True(numberedOne.HasChildren);
        var numberedChild = Assert.IsType<NumberedListBlockViewModel>(Assert.Single(numberedOne.Children));
        Assert.Equal(1, numberedChild.Ordinal);
        Assert.Equal(new NodePath(4, 0), numberedChild.Path);
        Assert.Equal(1, numberedChild.Depth);

        var numberedTwo = Assert.IsType<NumberedListBlockViewModel>(editor.Blocks[5]);
        Assert.Equal(2, numberedTwo.Ordinal);
        Assert.Equal(new NodePath(5), numberedTwo.Path);
        Assert.Equal(1, Assert.IsType<NumberedListBlockViewModel>(editor.Blocks[7]).Ordinal);

        Assert.True(Assert.IsType<TodoBlockViewModel>(editor.Blocks[8]).IsChecked);
        Assert.False(Assert.IsType<TodoBlockViewModel>(editor.Blocks[9]).IsChecked);
        Assert.Equal("quoted", Assert.IsType<QuoteBlockViewModel>(editor.Blocks[10]).Content.Text);

        var dividerBlock = Assert.IsType<DividerBlockViewModel>(editor.Blocks[11]);
        Assert.False(dividerBlock.IsTextBlock);

        var unsupported = Assert.IsType<UnsupportedBlockViewModel>(editor.Blocks[12]);
        Assert.Equal("callout", unsupported.Type);
        Assert.False(unsupported.IsTextBlock);
        Assert.True(unsupported.HasChildren);
        var unsupportedChild = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(unsupported.Children));
        Assert.Equal("inside callout", unsupportedChild.Content.Text);
        Assert.Equal(new NodePath(12, 0), unsupportedChild.Path);
        Assert.Equal(1, unsupportedChild.Depth);

        var expectedPaths = new[]
        {
            new NodePath(0),
            new NodePath(0, 0),
            new NodePath(1),
            new NodePath(2),
            new NodePath(3),
            new NodePath(4),
            new NodePath(4, 0),
            new NodePath(5),
            new NodePath(6),
            new NodePath(7),
            new NodePath(8),
            new NodePath(9),
            new NodePath(10),
            new NodePath(11),
            new NodePath(12),
            new NodePath(12, 0),
        };
        Assert.Equal(expectedPaths, editor.EnumerateBlocks().Select(block => block.Path).ToArray());

        Assert.True(editor.TryFindBlock(new NodePath(4, 0), out var found));
        Assert.Same(numberedChild, found);
        Assert.False(editor.TryFindBlock(new NodePath(99), out var missing));
        Assert.Null(missing);
    }

    [Fact]
    public void TextBlockContentProjectsRichRunsMarksLinksColorsAndInlineMath()
    {
        var bold = TestHelpers.Attrs(
            (InlineKeys.Bold, true),
            ("extension", "keep"));
        var italic = TestHelpers.Attrs(
            (InlineKeys.Italic, true),
            (InlineKeys.FontColor, "#ff0000"),
            (InlineKeys.BgColor, "#00ff00"));
        var link = TestHelpers.Attrs((InlineKeys.Href, "https://example.com"));
        var math = TestHelpers.Attrs(("inline_math", "x^2"));
        var delta = new TextDelta(
            new TextInsert("b", bold),
            new TextInsert("i", italic),
            new TextInsert("l", link),
            new TextInsert("\uFFFC", math));
        var node = new Node(BlockTypes.Paragraph, delta: delta);
        var editor = new EditorViewModel(TestHelpers.Page(node));

        var block = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));

        Assert.Equal("bil\uFFFC", block.Content.Text);
        Assert.Equal("bil$x^2$", block.Content.PlainText);
        Assert.Equal(4, block.Content.Length);
        Assert.Equal(4, block.Content.Runs.Count);

        var boldRun = block.Content.Runs[0];
        Assert.Equal("b", boldRun.Text);
        Assert.True(boldRun.Bold);
        Assert.Same(bold, boldRun.RawAttributes);
        Assert.Equal("keep", boldRun.RawAttributes!.GetString("extension"));

        var italicRun = block.Content.Runs[1];
        Assert.True(italicRun.Italic);
        Assert.Equal("#ff0000", italicRun.FontColor);
        Assert.Equal("#00ff00", italicRun.BackgroundColor);

        var linkRun = block.Content.Runs[2];
        Assert.Equal("https://example.com", linkRun.Href);

        var mathRun = block.Content.Runs[3];
        Assert.Equal("\uFFFC", mathRun.Text);
        Assert.Equal("x^2", mathRun.InlineMath);
        Assert.Same(math, mathRun.RawAttributes);
    }
}
