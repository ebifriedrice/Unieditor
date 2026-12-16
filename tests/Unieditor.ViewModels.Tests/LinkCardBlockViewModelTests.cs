using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class LinkCardBlockViewModelTests
{
    private static EditorViewModel EditorWith(Node node)
    {
        return new EditorViewModel(TestHelpers.Page(node));
    }

    [Fact]
    public void BookmarkMirrorsNodeAttributesAndFlags()
    {
        var node = TestHelpers.NonTextBlock(
            BlockTypes.Bookmark,
            TestHelpers.Attrs(
                (AttributeKeys.Url, "https://avaloniaui.net/docs"),
                (AttributeKeys.Title, "Avalonia Docs"),
                (AttributeKeys.Description, "Cross-platform .NET UI"),
                (AttributeKeys.SiteName, "Avalonia UI"),
                (AttributeKeys.ThumbnailUrl, "https://avaloniaui.net/thumb.png"),
                (AttributeKeys.Provider, "Avalonia"),
                (AttributeKeys.FileName, "docs.pdf")));
        var editor = EditorWith(node);

        var block = Assert.IsType<LinkCardBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(BlockTypes.Bookmark, block.Kind);
        Assert.Equal("https://avaloniaui.net/docs", block.Url);
        Assert.Equal("Avalonia Docs", block.Title);
        Assert.Equal("Cross-platform .NET UI", block.Description);
        Assert.Equal("Avalonia UI", block.SiteName);
        Assert.Equal("https://avaloniaui.net/thumb.png", block.ThumbnailUrl);
        Assert.Equal("Avalonia", block.Provider);
        Assert.Equal("docs.pdf", block.FileName);
        Assert.Equal("Avalonia Docs", block.DisplayTitle);
        Assert.Equal("Avalonia UI", block.DisplaySiteName);
        Assert.Equal("avaloniaui.net", block.DisplayDomain);
        Assert.True(block.HasDescription);
        Assert.True(block.IsBookmark);
        Assert.False(block.IsVideo);
        Assert.False(block.IsPdf);
        Assert.False(block.IsTextBlock);
    }

    [Fact]
    public void VideoAndPdfFlagsFollowKind()
    {
        var videoEditor = EditorWith(TestHelpers.NonTextBlock(BlockTypes.Video));
        var video = Assert.IsType<LinkCardBlockViewModel>(Assert.Single(videoEditor.Blocks));
        Assert.True(video.IsVideo);
        Assert.False(video.IsPdf);
        Assert.False(video.IsBookmark);

        var pdfEditor = EditorWith(TestHelpers.NonTextBlock(BlockTypes.Pdf));
        var pdf = Assert.IsType<LinkCardBlockViewModel>(Assert.Single(pdfEditor.Blocks));
        Assert.True(pdf.IsPdf);
        Assert.False(pdf.IsVideo);
        Assert.False(pdf.IsBookmark);
    }

    [Fact]
    public void DisplayFallbacksPreferTitleThenFileNameThenDomainThenRawUrl()
    {
        var filenameEditor = EditorWith(TestHelpers.NonTextBlock(
            BlockTypes.Pdf,
            TestHelpers.Attrs(
                (AttributeKeys.Url, "https://example.com/files/guide.pdf"),
                (AttributeKeys.FileName, "guide.pdf"))));
        var filename = Assert.IsType<LinkCardBlockViewModel>(Assert.Single(filenameEditor.Blocks));
        Assert.Equal("guide.pdf", filename.DisplayTitle);
        Assert.Equal("example.com", filename.DisplaySiteName);
        Assert.Equal("example.com", filename.DisplayDomain);
        Assert.False(filename.HasDescription);

        var domainEditor = EditorWith(TestHelpers.NonTextBlock(
            BlockTypes.Bookmark,
            TestHelpers.Attrs(
                (AttributeKeys.Url, "https://www.example.org/a/b"),
                (AttributeKeys.Title, "   "))));
        var domain = Assert.IsType<LinkCardBlockViewModel>(Assert.Single(domainEditor.Blocks));
        Assert.Equal("example.org", domain.DisplayTitle);
        Assert.Equal("example.org", domain.DisplaySiteName);
        Assert.Equal("example.org", domain.DisplayDomain);

        var rawUrlEditor = EditorWith(TestHelpers.NonTextBlock(
            BlockTypes.Video,
            TestHelpers.Attrs(
                (AttributeKeys.Url, "not a valid url"),
                (AttributeKeys.SiteName, "   "))));
        var rawUrl = Assert.IsType<LinkCardBlockViewModel>(Assert.Single(rawUrlEditor.Blocks));
        Assert.Equal("not a valid url", rawUrl.DisplayTitle);
        Assert.Equal(string.Empty, rawUrl.DisplayDomain);
        Assert.Equal(string.Empty, rawUrl.DisplaySiteName);
        Assert.Equal(string.Empty, rawUrl.ThumbnailUrl);
        Assert.Equal(string.Empty, rawUrl.Provider);
        Assert.False(rawUrl.HasDescription);
    }

    [Fact]
    public void MissingOrMalformedUrlsNeverThrowAndYieldEmptyDerivedText()
    {
        string[] urls =
        [
            string.Empty,
            "   ",
            "://",
            "http://[",
            "ftp://example.com/file",
            "mailto:someone@example.com",
            "not a url",
        ];
        foreach (var url in urls)
        {
            var attributes = string.IsNullOrEmpty(url)
                ? Attributes.Empty
                : TestHelpers.Attrs((AttributeKeys.Url, url));
            var editor = EditorWith(TestHelpers.NonTextBlock(BlockTypes.Bookmark, attributes));
            var block = Assert.IsType<LinkCardBlockViewModel>(Assert.Single(editor.Blocks));

            var domain = block.DisplayDomain;
            var siteName = block.DisplaySiteName;
            var title = block.DisplayTitle;

            if (!string.IsNullOrWhiteSpace(url) &&
                Uri.TryCreate(url.Trim(), UriKind.Absolute, out var parsed) &&
                parsed.Host.Length > 0)
            {
                Assert.Equal("example.com", domain);
                Assert.Equal("example.com", siteName);
                Assert.Equal("example.com", title);
            }
            else
            {
                Assert.Equal(string.Empty, domain);
                Assert.Equal(string.Empty, siteName);
                Assert.Equal(string.IsNullOrWhiteSpace(url) ? string.Empty : url, title);
            }
        }
    }

    [Fact]
    public void ReconciliationRefreshesMetadataAndComputedProperties()
    {
        var node = TestHelpers.NonTextBlock(
            BlockTypes.Bookmark,
            TestHelpers.Attrs(
                (AttributeKeys.Url, "https://example.com/old"),
                (AttributeKeys.Title, "Old title"),
                (AttributeKeys.Description, "Old description")),
            id: "card-id");
        var editor = EditorWith(node);
        var block = Assert.IsType<LinkCardBlockViewModel>(Assert.Single(editor.Blocks));
        var changed = new List<string?>();
        block.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        var updatedAttributes = Attributes.Empty
            .Set(AttributeKeys.Url, "https://www.new.example/path")
            .Set(AttributeKeys.Title, string.Empty)
            .Set(AttributeKeys.FileName, "new.pdf")
            .Set(AttributeKeys.ThumbnailUrl, "https://www.new.example/thumb.png")
            .Set(AttributeKeys.Provider, "Example")
            .Set(AttributeKeys.SiteName, "New Site");
        Assert.True(BlockCommands.SetBlockAttributes(editor.State, new NodePath(0), updatedAttributes, replace: true));

        Assert.Same(block, Assert.Single(editor.Blocks));
        Assert.Equal("https://www.new.example/path", block.Url);
        Assert.Equal(string.Empty, block.Title);
        Assert.Equal("new.pdf", block.FileName);
        Assert.Equal("new.pdf", block.DisplayTitle);
        Assert.Equal("new.example", block.DisplayDomain);
        Assert.Equal("New Site", block.DisplaySiteName);
        Assert.Equal("https://www.new.example/thumb.png", block.ThumbnailUrl);
        Assert.Equal("Example", block.Provider);
        Assert.False(block.HasDescription);
        Assert.Contains(nameof(LinkCardBlockViewModel.DisplayTitle), changed);
        Assert.Contains(nameof(LinkCardBlockViewModel.DisplaySiteName), changed);
        Assert.Contains(nameof(LinkCardBlockViewModel.DisplayDomain), changed);
        Assert.Contains(nameof(LinkCardBlockViewModel.HasDescription), changed);
    }
}
