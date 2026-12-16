using Unieditor.Avalonia.Services;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class LinkPdfMetadataTests
{
    [Fact]
    public void BuildsPdfMetadataFromUrlPathAndHost()
    {
        var metadata = LinkMetadataService.BuildPdfMetadata(
            "https://example.com/files/guide.pdf");

        Assert.NotNull(metadata);
        Assert.Equal("https://example.com/files/guide.pdf", metadata!.Url);
        Assert.Equal("guide.pdf", metadata.FileName);
        Assert.Equal("example.com", metadata.SiteName);
        Assert.Equal("https://example.com/files/guide.pdf", metadata.Url);
        Assert.Null(metadata.Title);
        Assert.Null(metadata.Description);
        Assert.Null(metadata.ImageUrl);
        Assert.Null(metadata.Provider);
    }

    [Fact]
    public void DecodesFileNameAndStripsWwwFromSiteName()
    {
        var metadata = LinkMetadataService.BuildPdfMetadata(
            "https://www.example.com/docs/Guide%20One%20v2.pdf?download=1#page=2");

        Assert.NotNull(metadata);
        Assert.Equal("Guide One v2.pdf", metadata!.FileName);
        Assert.Equal("example.com", metadata.SiteName);
        Assert.Equal(
            "https://www.example.com/docs/Guide%20One%20v2.pdf?download=1#page=2",
            metadata.Url);
    }

    [Theory]
    [InlineData("https://example.com/", "document.pdf")]
    [InlineData("https://example.com", "document.pdf")]
    [InlineData("https://example.com/files/", "document.pdf")]
    [InlineData("https://example.com/files", "files")]
    [InlineData("https://example.com/files/report.PDF", "report.PDF")]
    public void FallsBackToDocumentPdfForMissingSegment(string url, string expectedFileName)
    {
        var metadata = LinkMetadataService.BuildPdfMetadata(url);

        Assert.NotNull(metadata);
        Assert.Equal(expectedFileName, metadata!.FileName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a url")]
    [InlineData("/files/guide.pdf")]
    [InlineData("ftp://example.com/guide.pdf")]
    [InlineData("file:///tmp/guide.pdf")]
    [InlineData("javascript:alert(1)")]
    [InlineData("http://localhost/guide.pdf")]
    [InlineData("http://127.0.0.1/guide.pdf")]
    [InlineData("http://10.0.0.1/guide.pdf")]
    [InlineData("http://user:pass@example.com/guide.pdf")]
    public void ReturnsNullForInvalidOrUnsafeUrls(string? url)
    {
        Assert.Null(LinkMetadataService.BuildPdfMetadata(url));
    }
}
