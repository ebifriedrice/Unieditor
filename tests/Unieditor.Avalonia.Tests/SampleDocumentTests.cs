using Unieditor.Core.Documents;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class SampleDocumentTests
{
    [Fact]
    public void SampleDocumentCarriesPageTitleIconAndCoverAttributes()
    {
        var model = new Unieditor.Demo.DemoViewModel();
        try
        {
            Assert.Equal("Welcome to Unieditor", model.Editor.PageTitle);
            Assert.Equal("📔", model.Editor.PageIcon);
            Assert.Equal("violet", model.Editor.PageCover);
            Assert.True(model.Editor.HasPageIcon);
            Assert.True(model.Editor.HasPageCover);

            var root = model.Editor.State.Document.Root;
            Assert.Equal(BlockTypes.Page, root.Type);
            Assert.Equal("Welcome to Unieditor", root.Attributes.GetString(AttributeKeys.PageTitle));
            Assert.Equal("📔", root.Attributes.GetString(AttributeKeys.PageIcon));
            Assert.Equal("violet", root.Attributes.GetString(AttributeKeys.PageCover));

            var json = model.SaveJson();
            Assert.Contains("\"title\": \"Welcome to Unieditor\"", json);
            Assert.Contains("\"cover\": \"violet\"", json);
            Assert.Equal(
                "📔",
                DocumentJson.Deserialize(json).Root.Attributes.GetString(AttributeKeys.PageIcon));

            model.NewDocument();
            Assert.Equal(string.Empty, model.Editor.PageTitle);
            Assert.False(model.Editor.HasPageIcon);
            Assert.False(model.Editor.HasPageCover);

            model.ResetSample();
            Assert.Equal("Welcome to Unieditor", model.Editor.PageTitle);
            Assert.Equal("📔", model.Editor.PageIcon);
            Assert.Equal("violet", model.Editor.PageCover);
            Assert.True(model.Editor.HasPageIcon);
            Assert.True(model.Editor.HasPageCover);

            Assert.True(model.LoadJson(json));
            Assert.Equal("Welcome to Unieditor", model.Editor.PageTitle);
            Assert.Equal("📔", model.Editor.PageIcon);
            Assert.Equal("violet", model.Editor.PageCover);
        }
        finally
        {
            model.Dispose();
        }
    }

    [Fact]
    public void SampleDocumentIsAPageWithCuratedSectionsAndCopy()
    {
        var model = new Unieditor.Demo.DemoViewModel();
        try
        {
            var editor = model.Editor;
            var blocks = editor.Blocks;
            Assert.Equal(25, blocks.Count);
            Assert.Equal(32, editor.EnumerateBlocks().Count());
            Assert.Equal(BlockTypes.Page, editor.State.Document.Root.Type);
            Assert.Equal(new NodePath(0), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);

            Assert.DoesNotContain(blocks.OfType<HeadingBlockViewModel>(), heading => heading.Level == 1);
            Assert.Equal(
                ["Text and formatting", "Lists and structure", "Columns", "Math", "Link cards"],
                blocks.OfType<HeadingBlockViewModel>().Select(heading => heading.Content.Text).ToArray());

            var intro = Assert.IsType<ParagraphBlockViewModel>(blocks[0]);
            Assert.Equal(
                "Unieditor is a quiet, block-based editor. Everything on this page is editable, so click into any line and start typing.",
                intro.Content.Text);
            var hint = Assert.IsType<CalloutBlockViewModel>(blocks[1]);
            Assert.Equal("Type '/' to insert blocks. Select text for formatting.", hint.Content.Text);
            Assert.Equal("💡", hint.Icon);
            Assert.Null(hint.BackgroundColor);

            var rich = Assert.IsType<ParagraphBlockViewModel>(blocks[3]);
            Assert.Contains(rich.Content.Runs, run => run.Text == "bold" && run.Bold);
            Assert.Contains(rich.Content.Runs, run => run.Text == "italic" && run.Italic);
            Assert.Contains(rich.Content.Runs, run => run.Text == "underline" && run.Underline);
            Assert.Contains(rich.Content.Runs, run => run.Text == "strikethrough" && run.Strikethrough);
            Assert.Contains(rich.Content.Runs, run => run.Text == "inline code" && run.Code);
            Assert.Contains(rich.Content.Runs, run => run.Text == "a link" && run.Href == "https://example.com/docs");
            Assert.Contains(rich.Content.Runs, run => run.Text == "colored text" && run.FontColor == "#0F766E");
            Assert.Contains(rich.Content.Runs, run => run.Text == "highlighted text" && run.BackgroundColor == "#FDE68A");

            var bullet = Assert.IsType<BulletedListBlockViewModel>(blocks[5]);
            Assert.Equal("Plan the editor surface", bullet.Content.Text);
            var nestedBullet = Assert.IsType<BulletedListBlockViewModel>(Assert.Single(bullet.Children));
            Assert.Equal("Nested items stay under their parent", nestedBullet.Content.Text);
            Assert.Equal(
                ["Type to edit blocks", "Select text to open the toolbar"],
                blocks.OfType<NumberedListBlockViewModel>().Select(item => item.Content.Text).ToArray());
            Assert.Equal(
                new[] { true, false },
                blocks.OfType<TodoBlockViewModel>().Select(todo => todo.IsChecked).ToArray());
            var quote = Assert.IsType<QuoteBlockViewModel>(blocks[10]);
            Assert.Equal("Good tools get out of the way of the writing.", quote.Content.PlainText);

            var code = Assert.IsType<CodeBlockViewModel>(blocks[11]);
            Assert.Equal("csharp", code.Language);
            Assert.Contains("Console.WriteLine", code.Content.Text);

            var columnList = Assert.IsType<ColumnListBlockViewModel>(blocks[13]);
            Assert.Equal(2, columnList.Columns.Count);
            Assert.All(
                columnList.Columns,
                column => Assert.Equal(2, Assert.IsType<ColumnBlockViewModel>(column).Blocks.Count));

            var math = Assert.IsType<MathBlockViewModel>(blocks[16]);
            Assert.Equal("\\int_{-\\infty}^{\\infty} e^{-x^2}\\,dx = \\sqrt{\\pi}", math.Latex);
            var inlineMath = Assert.IsType<ParagraphBlockViewModel>(blocks[17]);
            Assert.Contains(inlineMath.Content.Runs, run => run.InlineMath == "E = mc^2");

            Assert.IsType<DividerBlockViewModel>(blocks[18]);
            var bookmark = Assert.IsType<LinkCardBlockViewModel>(blocks[21]);
            Assert.True(bookmark.IsBookmark);
            Assert.Equal("Avalonia UI", bookmark.Title);
            Assert.Equal("https://avaloniaui.net", bookmark.Url);
            var video = Assert.IsType<LinkCardBlockViewModel>(blocks[22]);
            Assert.True(video.IsVideo);
            Assert.Equal("Getting Started with Avalonia", video.Title);
            Assert.Equal("YouTube", video.Provider);
            Assert.Equal("https://i.ytimg.com/vi/6Z9pQ4y1k2M/hqdefault.jpg", video.ThumbnailUrl);
            var pdf = Assert.IsType<LinkCardBlockViewModel>(blocks[23]);
            Assert.True(pdf.IsPdf);
            Assert.Equal("unieditor-guide.pdf", pdf.FileName);
            Assert.Equal("https://example.com/files/unieditor-guide.pdf", pdf.Url);

            var trailing = Assert.IsType<ParagraphBlockViewModel>(blocks[24]);
            Assert.Equal(string.Empty, trailing.Content.Text);

            var textBlocks = editor.EnumerateBlocks().OfType<TextBlockViewModel>().ToList();
            Assert.Equal(24, textBlocks.Count);
            Assert.Equal(988, textBlocks.Sum(block => block.Content.Length));
        }
        finally
        {
            model.Dispose();
        }
    }
}
