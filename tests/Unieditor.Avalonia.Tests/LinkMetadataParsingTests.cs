using Unieditor.Avalonia.Services;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class LinkMetadataParsingTests
{
    [Fact]
    public void ExtractsOpenGraphFieldsAndPrefersSecureImageUrl()
    {
        const string html = """
            <!doctype html>
            <html>
              <head>
                <title>Fallback title</title>
                <meta property="og:title" content="  Open Graph title  " />
                <meta property="og:description" content="  Open Graph description  " />
                <meta property="og:site_name" content="  Example Site  " />
                <meta property="og:image" content="https://cdn.example/regular.png" />
                <meta property="og:image:secure_url" content="https://cdn.example/secure.png" />
                <meta name="description" content="Fallback description" />
              </head>
              <body></body>
            </html>
            """;
        var baseUri = new Uri("https://example.com/page");

        var metadata = LinkMetadataService.ParseHtmlMetadata(html, baseUri);

        Assert.NotNull(metadata);
        Assert.Equal("https://example.com/page", metadata!.Url);
        Assert.Equal("Open Graph title", metadata.Title);
        Assert.Equal("Open Graph description", metadata.Description);
        Assert.Equal("Example Site", metadata.SiteName);
        Assert.Equal("https://cdn.example/secure.png", metadata.ImageUrl);
        Assert.Null(metadata.Provider);
        Assert.Null(metadata.FileName);
    }

    [Fact]
    public void ResolvesRelativeOpenGraphImageAgainstBaseUri()
    {
        const string html = """
            <html><head>
              <meta property="og:title" content="Relative image" />
              <meta property="og:image" content="/images/cover.png" />
            </head></html>
            """;

        var metadata = LinkMetadataService.ParseHtmlMetadata(html, new Uri("https://example.com/articles/one"));

        Assert.NotNull(metadata);
        Assert.Equal("https://example.com/images/cover.png", metadata!.ImageUrl);
    }

    [Fact]
    public void FallsBackToTwitterCardThenHtmlTitleAndDescription()
    {
        const string twitterHtml = """
            <html><head>
              <title>HTML title</title>
              <meta name="description" content="HTML description" />
              <meta name="twitter:title" content="Twitter title" />
              <meta name="twitter:description" content="Twitter description" />
              <meta name="twitter:image" content="https://cdn.example/twitter.png" />
            </head></html>
            """;
        var twitter = LinkMetadataService.ParseHtmlMetadata(twitterHtml, new Uri("https://example.com/"));
        Assert.NotNull(twitter);
        Assert.Equal("Twitter title", twitter!.Title);
        Assert.Equal("Twitter description", twitter.Description);
        Assert.Equal("https://cdn.example/twitter.png", twitter.ImageUrl);

        const string plainHtml = """
            <html><head>
              <title>  Plain title  </title>
              <meta name="description" content="  Plain description  " />
            </head></html>
            """;
        var plain = LinkMetadataService.ParseHtmlMetadata(plainHtml, new Uri("https://example.com/plain"));
        Assert.NotNull(plain);
        Assert.Equal("Plain title", plain!.Title);
        Assert.Equal("Plain description", plain.Description);
        Assert.Null(plain.SiteName);
        Assert.Null(plain.ImageUrl);
    }

    [Fact]
    public void IgnoresUnsafeImageUrlsAndFallsBackToNextSafeCandidate()
    {
        const string onlyUnsafeHtml = """
            <html><head>
              <meta property="og:title" content="Unsafe image" />
              <meta property="og:image" content="http://127.0.0.1/private.png" />
            </head></html>
            """;
        var unsafeOnly = LinkMetadataService.ParseHtmlMetadata(onlyUnsafeHtml, new Uri("https://example.com/"));
        Assert.NotNull(unsafeOnly);
        Assert.Null(unsafeOnly!.ImageUrl);

        const string fallbackHtml = """
            <html><head>
              <meta property="og:image" content="http://localhost/private.png" />
              <meta name="twitter:image" content="//cdn.example/fallback.png" />
            </head></html>
            """;
        var fallback = LinkMetadataService.ParseHtmlMetadata(fallbackHtml, new Uri("https://example.com/"));
        Assert.NotNull(fallback);
        Assert.Equal("https://cdn.example/fallback.png", fallback!.ImageUrl);
    }

    [Fact]
    public void TrimsValuesAndReturnsNullForMissingOrBlankFields()
    {
        const string html = """
            <html><head>
              <meta property="og:title" content="   " />
              <meta property="og:description" content="&#10;  description with spaces  &#9;" />
              <meta property="og:site_name" content=" " />
              <title>   </title>
            </head></html>
            """;

        var metadata = LinkMetadataService.ParseHtmlMetadata(html, new Uri("https://example.com/x"));

        Assert.NotNull(metadata);
        Assert.Null(metadata!.Title);
        Assert.Equal("description with spaces", metadata.Description);
        Assert.Null(metadata.SiteName);
        Assert.Null(metadata.ImageUrl);
    }

    [Fact]
    public void MalformedMarkupAndInvalidArgumentsNeverThrow()
    {
        Assert.Null(LinkMetadataService.ParseHtmlMetadata(null, new Uri("https://example.com/")));
        Assert.Null(LinkMetadataService.ParseHtmlMetadata("<html></html>", null));

        const string malformed = "<html><head><title>Broken<meta property=\"og:title\" content=\"Unclosed";
        var metadata = LinkMetadataService.ParseHtmlMetadata(malformed, new Uri("https://example.com/"));

        Assert.NotNull(metadata);
        Assert.Equal("https://example.com/", metadata!.Url);
    }
}
