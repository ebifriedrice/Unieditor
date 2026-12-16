using System.Net;
using Unieditor.Avalonia.Services;
using Unieditor.Core.Documents;
using Unieditor.Demo;
using Unieditor.ViewModels;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class LinkCardInsertionTests
{
    private static readonly IPAddress PublicAddress = IPAddress.Parse("93.184.216.34");

    private static Func<string, CancellationToken, Task<IPAddress[]>> PublicDns()
    {
        return (_, _) => Task.FromResult(new[] { PublicAddress });
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("ftp://example.com/file.pdf")]
    [InlineData("javascript:alert(1)")]
    [InlineData("http://localhost/page")]
    [InlineData("http://127.0.0.1/page")]
    public async Task CreateAsyncRejectsInvalidOrUnsafeUrlsWithoutFetching(string rawUrl)
    {
        var handler = new FakeHttpMessageHandler(_ =>
            throw new InvalidOperationException("Handler must not be called."));
        using var service = new LinkMetadataService(handler, PublicDns());
        LinkCardKind[] kinds = [LinkCardKind.Bookmark, LinkCardKind.Video, LinkCardKind.Pdf];

        foreach (var kind in kinds)
        {
            var result = await LinkCardInsertion.CreateAsync(
                service,
                kind,
                rawUrl,
                TestContext.Current.CancellationToken);

            Assert.False(result.Success);
            Assert.Null(result.Data);
            Assert.False(string.IsNullOrWhiteSpace(result.Error));
            Assert.Contains("URL", result.Error);
        }

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task CreateAsyncBuildsCanonicalVideoCardForYouTubeUrl()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            throw new InvalidOperationException("Handler must not be called."));
        using var service = new LinkMetadataService(handler, PublicDns());

        var result = await LinkCardInsertion.CreateAsync(
            service,
            LinkCardKind.Video,
            " https://youtu.be/6Z9pQ4y1k2M ",
            TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.False(result.IsFallback);
        var data = Assert.IsType<LinkCardData>(result.Data);
        Assert.Equal("https://www.youtube.com/watch?v=6Z9pQ4y1k2M", data.Url);
        Assert.Null(data.Title);
        Assert.Null(data.Description);
        Assert.Equal("YouTube", data.SiteName);
        Assert.Equal("https://i.ytimg.com/vi/6Z9pQ4y1k2M/hqdefault.jpg", data.ThumbnailUrl);
        Assert.Equal("youtube", data.Provider);
        Assert.Null(data.FileName);
        Assert.Equal("Inserted video card.", result.StatusMessage);
        Assert.Equal(BlockTypes.Video, LinkCardInsertion.BlockTypeFor(LinkCardKind.Video));
        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task CreateAsyncBuildsPdfCardWithFileNameAndSiteName()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            throw new InvalidOperationException("Handler must not be called."));
        using var service = new LinkMetadataService(handler, PublicDns());

        var result = await LinkCardInsertion.CreateAsync(
            service,
            LinkCardKind.Pdf,
            "https://www.example.com/files/guide.pdf",
            TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.False(result.IsFallback);
        var data = Assert.IsType<LinkCardData>(result.Data);
        Assert.Equal("https://www.example.com/files/guide.pdf", data.Url);
        Assert.Null(data.Title);
        Assert.Null(data.Description);
        Assert.Equal("example.com", data.SiteName);
        Assert.Null(data.ThumbnailUrl);
        Assert.Null(data.Provider);
        Assert.Equal("guide.pdf", data.FileName);
        Assert.Equal("Inserted PDF card.", result.StatusMessage);
        Assert.Equal(BlockTypes.Pdf, LinkCardInsertion.BlockTypeFor(LinkCardKind.Pdf));
        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task CreateAsyncMapsFetchedBookmarkMetadata()
    {
        const string html = """
            <html><head>
              <title>Ignored title</title>
              <meta property="og:title" content="Fetched title" />
              <meta property="og:description" content="Fetched description" />
              <meta property="og:site_name" content="Example Site" />
              <meta property="og:image" content="/cover.png" />
            </head></html>
            """;
        var handler = new FakeHttpMessageHandler(_ => TestHttpResponses.Html(html));
        using var service = new LinkMetadataService(handler, PublicDns());

        var result = await LinkCardInsertion.CreateAsync(
            service,
            LinkCardKind.Bookmark,
            "https://example.com/article",
            TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.False(result.IsFallback);
        var data = Assert.IsType<LinkCardData>(result.Data);
        Assert.Equal("https://example.com/article", data.Url);
        Assert.Equal("Fetched title", data.Title);
        Assert.Equal("Fetched description", data.Description);
        Assert.Equal("Example Site", data.SiteName);
        Assert.Equal("https://example.com/cover.png", data.ThumbnailUrl);
        Assert.Null(data.Provider);
        Assert.Null(data.FileName);
        Assert.Equal("Inserted bookmark card.", result.StatusMessage);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(new Uri("https://example.com/article"), request.Uri);
    }

    [Fact]
    public async Task CreateAsyncFallsBackToUrlBookmarkWhenFetchFails()
    {
        var handler = new FakeHttpMessageHandler(_ => TestHttpResponses.Status(HttpStatusCode.NotFound));
        using var service = new LinkMetadataService(handler, PublicDns());

        var result = await LinkCardInsertion.CreateAsync(
            service,
            LinkCardKind.Bookmark,
            "  https://www.example.com/missing  ",
            TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.True(result.IsFallback);
        var data = Assert.IsType<LinkCardData>(result.Data);
        Assert.Equal("https://www.example.com/missing", data.Url);
        Assert.Null(data.Title);
        Assert.Null(data.Description);
        Assert.Equal("example.com", data.SiteName);
        Assert.Null(data.ThumbnailUrl);
        Assert.Null(data.Provider);
        Assert.Null(data.FileName);
        Assert.Contains("Could not fetch", result.StatusMessage);
        Assert.Contains("preview", result.StatusMessage);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task CreateAsyncHonorsPreCancelledTokenBeforeFetching()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var handler = new FakeHttpMessageHandler(_ =>
            throw new InvalidOperationException("Handler must not be called."));
        using var service = new LinkMetadataService(handler, PublicDns());

        var result = await LinkCardInsertion.CreateAsync(
            service,
            LinkCardKind.Bookmark,
            "https://example.com/article",
            cts.Token);

        Assert.False(result.Success);
        Assert.True(result.IsCancelled);
        Assert.Null(result.Data);
        Assert.Equal(0, handler.RequestCount);
    }
}
