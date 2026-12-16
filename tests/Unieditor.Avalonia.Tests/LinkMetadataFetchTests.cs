using System.Net;
using Unieditor.Avalonia.Services;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class LinkMetadataFetchTests
{
    private static readonly IPAddress PublicAddress = IPAddress.Parse("93.184.216.34");

    private static Func<string, CancellationToken, Task<IPAddress[]>> PublicDns()
    {
        return (_, _) => Task.FromResult(new[] { PublicAddress });
    }

    [Fact]
    public async Task FetchAsyncExtractsMetadataAndSendsSafeFixedRequestHeaders()
    {
        const string html = """
            <html><head>
              <title>Ignored</title>
              <meta property="og:title" content="Example title" />
              <meta property="og:description" content="Example description" />
              <meta property="og:site_name" content="Example" />
              <meta property="og:image" content="/thumb.png" />
            </head></html>
            """;
        var handler = new FakeHttpMessageHandler(_ => TestHttpResponses.Html(html));
        using var service = new LinkMetadataService(handler, PublicDns());

        var metadata = await service.FetchAsync("https://example.com/page", TestContext.Current.CancellationToken);

        Assert.NotNull(metadata);
        Assert.Equal("https://example.com/page", metadata!.Url);
        Assert.Equal("Example title", metadata.Title);
        Assert.Equal("Example description", metadata.Description);
        Assert.Equal("Example", metadata.SiteName);
        Assert.Equal("https://example.com/thumb.png", metadata.ImageUrl);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(new Uri("https://example.com/page"), request.Uri);
        Assert.Equal("Unieditor/1.0", request.UserAgent);
        Assert.Contains("text/html", request.Accept);
        Assert.False(request.HasCookie);
        Assert.False(request.HasAuthorization);
    }

    [Fact]
    public async Task FetchAsyncFollowsRedirectsAndResolvesMetadataAgainstFinalUrl()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            var uri = request.RequestUri!.AbsoluteUri;
            if (uri == "https://start.example/a")
            {
                return TestHttpResponses.Redirect("/next");
            }

            return TestHttpResponses.Html(
                "<html><head><meta property=\"og:title\" content=\"Final\">" +
                "<meta property=\"og:image\" content=\"image.png\"></head></html>");
        });
        using var service = new LinkMetadataService(handler, PublicDns());

        var metadata = await service.FetchAsync("https://start.example/a", TestContext.Current.CancellationToken);

        Assert.NotNull(metadata);
        Assert.Equal("https://start.example/next", metadata!.Url);
        Assert.Equal("Final", metadata.Title);
        Assert.Equal("https://start.example/image.png", metadata.ImageUrl);
        Assert.Equal(2, handler.RequestCount);
        Assert.Equal(
            new[] { "https://start.example/a", "https://start.example/next" },
            handler.Requests.Select(request => request.Uri!.AbsoluteUri).ToArray());
    }

    [Fact]
    public async Task FetchAsyncRejectsUnsafeUrlsWithoutCallingHandler()
    {
        string[] unsafeUrls =
        [
            "",
            "not a url",
            "ftp://example.com/page",
            "javascript:alert(1)",
            "http://localhost/page",
            "http://127.0.0.1/page",
            "http://10.0.0.5/page",
            "http://user:pass@example.com/page",
            "http://[::1]/page",
            "http://[fd00::1]/page",
        ];
        foreach (var url in unsafeUrls)
        {
            var handler = new FakeHttpMessageHandler(_ =>
                throw new InvalidOperationException("Handler must not be called."));
            using var service = new LinkMetadataService(handler, PublicDns());

            Assert.Null(await service.FetchAsync(url, TestContext.Current.CancellationToken));
            Assert.Equal(0, handler.RequestCount);
        }
    }

    [Fact]
    public async Task FetchAsyncRejectsHostsThatResolveToNonPublicAddresses()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            throw new InvalidOperationException("Handler must not be called."));
        var resolver = new Func<string, CancellationToken, Task<IPAddress[]>>((host, _) =>
            Task.FromResult(new[]
            {
                PublicAddress,
                IPAddress.Parse(host == "mixed.example" ? "192.168.1.5" : "127.0.0.1"),
            }));
        using var service = new LinkMetadataService(handler, resolver);

        Assert.Null(await service.FetchAsync("https://blocked.example/", TestContext.Current.CancellationToken));
        Assert.Null(await service.FetchAsync("https://mixed.example/", TestContext.Current.CancellationToken));
        Assert.Null(await service.FetchAsync("https://unknown.example/", TestContext.Current.CancellationToken));
        Assert.Equal(0, handler.RequestCount);

        var emptyHandler = new FakeHttpMessageHandler(_ =>
            throw new InvalidOperationException("Handler must not be called."));
        using var emptyService = new LinkMetadataService(
            emptyHandler,
            (_, _) => Task.FromResult(Array.Empty<IPAddress>()));
        Assert.Null(await emptyService.FetchAsync("https://empty.example/", TestContext.Current.CancellationToken));
        Assert.Equal(0, emptyHandler.RequestCount);
    }

    [Fact]
    public async Task FetchAsyncRevalidatesRedirectTargetsAndRejectsUnsafeHops()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            Assert.Equal("https://public.example/start", request.RequestUri!.AbsoluteUri);
            return TestHttpResponses.Redirect("https://blocked.example/final");
        });
        var resolver = new Func<string, CancellationToken, Task<IPAddress[]>>((host, _) =>
            Task.FromResult(new[]
            {
                host == "blocked.example" ? IPAddress.Parse("10.1.2.3") : PublicAddress,
            }));
        using var service = new LinkMetadataService(handler, resolver);

        Assert.Null(await service.FetchAsync("https://public.example/start", TestContext.Current.CancellationToken));
        Assert.Equal(1, handler.RequestCount);

        var syntacticHandler = new FakeHttpMessageHandler(_ =>
            TestHttpResponses.Redirect("http://127.0.0.1/secret"));
        using var syntacticService = new LinkMetadataService(syntacticHandler, PublicDns());

        Assert.Null(await syntacticService.FetchAsync("https://public.example/start", TestContext.Current.CancellationToken));
        Assert.Equal(1, syntacticHandler.RequestCount);
    }

    [Fact]
    public async Task FetchAsyncStopsAfterMaximumRedirectHops()
    {
        var handlerCount = 0;
        var handler = new FakeHttpMessageHandler(request =>
            TestHttpResponses.Redirect($"/hop{handlerCount++}"));
        using var service = new LinkMetadataService(handler, PublicDns());

        Assert.Null(await service.FetchAsync("https://example.com/start", TestContext.Current.CancellationToken));
        Assert.Equal(LinkMetadataService.MaxRedirects + 1, handler.RequestCount);
    }

    [Fact]
    public async Task FetchAsyncRejectsNonHtmlAndOversizedBodies()
    {
        var jsonHandler = new FakeHttpMessageHandler(_ =>
            TestHttpResponses.Bytes("{\"title\":\"no\"}"u8.ToArray(), "application/json"));
        using var jsonService = new LinkMetadataService(jsonHandler, PublicDns());

        Assert.Null(await jsonService.FetchAsync("https://example.com/data", TestContext.Current.CancellationToken));

        var oversized = new byte[LinkMetadataService.MaxResponseBytes + 1];
        Array.Fill(oversized, (byte)' ');
        var largeHandler = new FakeHttpMessageHandler(_ =>
            TestHttpResponses.Bytes(oversized, "text/html", includeContentLength: false));
        using var largeService = new LinkMetadataService(largeHandler, PublicDns());

        Assert.Null(await largeService.FetchAsync("https://example.com/large", TestContext.Current.CancellationToken));
        Assert.Equal(1, largeHandler.RequestCount);
    }

    [Fact]
    public async Task FetchAsyncDecodesCharsetAndToleratesMalformedHtml()
    {
        const string latin1Html =
            "<html><head><title>Caf\u00e9</title></head></html>";
        var latin1Bytes = System.Text.Encoding.Latin1.GetBytes(latin1Html);
        var latin1Handler = new FakeHttpMessageHandler(_ =>
            TestHttpResponses.Bytes(latin1Bytes, "text/html; charset=iso-8859-1"));
        using var latin1Service = new LinkMetadataService(latin1Handler, PublicDns());

        var latin1 = await latin1Service.FetchAsync("https://example.com/cafe", TestContext.Current.CancellationToken);

        Assert.NotNull(latin1);
        Assert.Equal("Caf\u00e9", latin1!.Title);

        var malformedHandler = new FakeHttpMessageHandler(_ =>
            TestHttpResponses.Html("<html><head><title>Unclosed<meta property=\"og:title\" content=\"Broken"));
        using var malformedService = new LinkMetadataService(malformedHandler, PublicDns());

        var malformed = await malformedService.FetchAsync("https://example.com/broken", TestContext.Current.CancellationToken);

        Assert.NotNull(malformed);
        Assert.Equal("https://example.com/broken", malformed!.Url);
    }

    [Fact]
    public async Task FetchAsyncSwallowsHttpFailuresAndCancellation()
    {
        var throwingHandler = new FakeHttpMessageHandler(_ =>
            throw new HttpRequestException("network failure"));
        using var throwingService = new LinkMetadataService(throwingHandler, PublicDns());
        Assert.Null(await throwingService.FetchAsync("https://example.com/", TestContext.Current.CancellationToken));

        var serverErrorHandler = new FakeHttpMessageHandler(_ =>
            TestHttpResponses.Status(HttpStatusCode.InternalServerError));
        using var serverErrorService = new LinkMetadataService(serverErrorHandler, PublicDns());
        Assert.Null(await serverErrorService.FetchAsync("https://example.com/", TestContext.Current.CancellationToken));

        var cancelHandler = new FakeHttpMessageHandler(_ =>
            throw new InvalidOperationException("Handler must not be called."));
        using var cancelService = new LinkMetadataService(cancelHandler, PublicDns());
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Null(await cancelService.FetchAsync("https://example.com/", cts.Token));
        Assert.Equal(0, cancelHandler.RequestCount);
    }
}
