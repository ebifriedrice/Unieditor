using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class EditorLinkCardTests
{
    private static EditorViewModel BlankEditor()
    {
        return TestHelpers.EditorAt(
            TestHelpers.Page(TestHelpers.Paragraph(string.Empty)),
            new NodePath(0),
            0);
    }

    [Fact]
    public void InsertLinkCardCreatesBookmarkAndMovesCaretToFollowingParagraph()
    {
        var editor = BlankEditor();
        var data = new LinkCardData(
            Url: "https://avaloniaui.net",
            Title: "Avalonia UI",
            Description: "Cross-platform .NET UI",
            SiteName: "Avalonia",
            ThumbnailUrl: "https://avaloniaui.net/thumb.png",
            Provider: "Avalonia",
            FileName: "avalonia.pdf");

        Assert.True(editor.InsertLinkCard(BlockTypes.Bookmark, data));

        Assert.Equal(2, editor.Blocks.Count);
        var card = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[0]);
        Assert.Equal(BlockTypes.Bookmark, card.Type);
        Assert.True(card.IsBookmark);
        Assert.Equal("https://avaloniaui.net", card.Url);
        Assert.Equal("Avalonia UI", card.Title);
        Assert.Equal("Cross-platform .NET UI", card.Description);
        Assert.Equal("Avalonia", card.SiteName);
        Assert.Equal("https://avaloniaui.net/thumb.png", card.ThumbnailUrl);
        Assert.Equal("Avalonia", card.Provider);
        Assert.Equal("avalonia.pdf", card.FileName);
        Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            editor.Selection);
        Assert.Equal(1, editor.State.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, editor.State.History.UndoEntries[^1].Kind);

        editor.UndoCommand.Execute(null);
        var restored = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(string.Empty, restored.Content.Text);
        Assert.False(editor.CanUndo);
        editor.RedoCommand.Execute(null);
        Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[0]);
    }

    [Fact]
    public void InsertLinkCardInsertsVideoAndPdfAfterNonEmptyParagraph()
    {
        var editor = TestHelpers.EditorAt(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            2);

        Assert.True(editor.InsertLinkCard(
            BlockTypes.Video,
            new LinkCardData(
                "https://www.youtube.com/watch?v=example",
                Title: "Talk",
                Provider: "YouTube",
                ThumbnailUrl: "https://i.ytimg.com/vi/example/hqdefault.jpg")));

        Assert.Equal(3, editor.Blocks.Count);
        Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var video = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[1]);
        Assert.Equal(BlockTypes.Video, video.Type);
        Assert.True(video.IsVideo);
        Assert.Equal("Talk", video.Title);
        Assert.Equal("YouTube", video.Provider);
        Assert.Equal("youtube.com", video.DisplaySiteName);
        Assert.Equal("https://i.ytimg.com/vi/example/hqdefault.jpg", video.ThumbnailUrl);
        Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
        Assert.Equal(new NodePath(2), editor.Selection!.Start.Path);

        var pdfEditor = BlankEditor();
        Assert.True(pdfEditor.InsertLinkCard(
            BlockTypes.Pdf,
            new LinkCardData(
                "https://example.com/files/guide.pdf",
                FileName: "guide.pdf")));
        var pdf = Assert.IsType<LinkCardBlockViewModel>(pdfEditor.Blocks[0]);
        Assert.Equal(BlockTypes.Pdf, pdf.Type);
        Assert.True(pdf.IsPdf);
        Assert.Equal("guide.pdf", pdf.DisplayTitle);
        Assert.Equal("example.com", pdf.DisplayDomain);
    }

    [Fact]
    public void InsertLinkCardTrimsUrlAndSkipsBlankMetadataFields()
    {
        var editor = BlankEditor();

        Assert.True(editor.InsertLinkCard(
            BlockTypes.Bookmark,
            new LinkCardData(
                "  https://example.com/page  ",
                Title: "   ",
                Description: "  A description  ",
                SiteName: null,
                ThumbnailUrl: "",
                Provider: "  ",
                FileName: "  ")));

        var node = Assert.Single(editor.State.Document.Root.Children, n => n.Type == BlockTypes.Bookmark);
        Assert.Equal("https://example.com/page", node.Attributes.GetString(AttributeKeys.Url));
        Assert.Equal("A description", node.Attributes.GetString(AttributeKeys.Description));
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.Title));
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.SiteName));
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.ThumbnailUrl));
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.Provider));
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.FileName));
    }

    [Theory]
    [InlineData(BlockTypes.Paragraph)]
    [InlineData(BlockTypes.Heading)]
    [InlineData(BlockTypes.Callout)]
    [InlineData(BlockTypes.Math)]
    [InlineData("link")]
    [InlineData("")]
    public void InsertLinkCardRejectsNonCardBlockTypes(string blockType)
    {
        var editor = BlankEditor();
        var document = editor.State.Document;

        Assert.False(editor.InsertLinkCard(
            blockType,
            new LinkCardData("https://example.com")));

        Assert.Same(document, editor.State.Document);
        Assert.Equal(0, editor.State.History.UndoCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("ftp://example.com/file")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///tmp/card")]
    [InlineData("mailto:someone@example.com")]
    [InlineData("http://[")]
    public void InsertLinkCardRejectsInvalidUrls(string? url)
    {
        var editor = BlankEditor();
        var document = editor.State.Document;

        Assert.False(editor.InsertLinkCard(
            BlockTypes.Bookmark,
            new LinkCardData(url!)));

        Assert.Same(document, editor.State.Document);
        Assert.Equal(0, editor.State.History.UndoCount);
    }

    [Fact]
    public void InsertLinkCardRespectsReadOnlyAndMissingSelection()
    {
        var readOnly = BlankEditor();
        readOnly.IsEditable = false;
        var document = readOnly.State.Document;

        Assert.False(readOnly.InsertLinkCard(
            BlockTypes.Bookmark,
            new LinkCardData("https://example.com")));
        Assert.Same(document, readOnly.State.Document);
        Assert.Equal(0, readOnly.State.History.UndoCount);

        var noSelection = new EditorViewModel(TestHelpers.Page(TestHelpers.Paragraph("text")));
        Assert.Null(noSelection.Selection);
        Assert.False(noSelection.InsertLinkCard(
            BlockTypes.Video,
            new LinkCardData("https://example.com/video")));
        Assert.Equal(0, noSelection.State.History.UndoCount);
    }
}
