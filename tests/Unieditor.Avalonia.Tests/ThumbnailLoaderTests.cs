using System.Net;
using Avalonia;
using Avalonia.Headless.XUnit;
using Unieditor.Avalonia.Services;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class ThumbnailLoaderTests
{
    private static readonly IPAddress PublicAddress = IPAddress.Parse("93.184.216.34");

    private static Func<string, CancellationToken, Task<IPAddress[]>> PublicDns()
    {
        return (_, _) => Task.FromResult(new[] { PublicAddress });
    }

    [AvaloniaFact]
    public async Task LoadsDecodesAndCachesThumbnailByUrlAndWidth()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            TestHttpResponses.Bytes(TestImages.Png64x32, "image/png"));
        using var loader = new ThumbnailLoader(handler, PublicDns());
        var ct = TestContext.Current.CancellationToken;

        var first = await loader.LoadAsync("https://images.example/cover.png", 16, ct);

        Assert.NotNull(first);
        Assert.Equal(new PixelSize(16, 8), first!.PixelSize);
        Assert.Equal(1, handler.RequestCount);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("Unieditor/1.0", request.UserAgent);
        Assert.Contains("image/", request.Accept);

        var second = await loader.LoadAsync("https://images.example/cover.png", 16, ct);
        Assert.Same(first, second);
        Assert.Equal(1, handler.RequestCount);

        await loader.LoadAsync("https://images.example/cover.png", 32, ct);
        Assert.Equal(2, handler.RequestCount);
    }

    [AvaloniaFact]
    public async Task CacheIsBoundedAndEvictsLeastRecentlyUsedEntry()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            TestHttpResponses.Bytes(TestImages.Png64x32, "image/png"));
        using var loader = new ThumbnailLoader(handler, PublicDns(), cacheCapacity: 2);
        var ct = TestContext.Current.CancellationToken;

        Assert.NotNull(await loader.LoadAsync("https://images.example/1.png", 16, ct));
        Assert.NotNull(await loader.LoadAsync("https://images.example/2.png", 16, ct));
        Assert.Equal(2, handler.RequestCount);

        Assert.NotNull(await loader.LoadAsync("https://images.example/1.png", 16, ct));
        Assert.Equal(2, handler.RequestCount);

        Assert.NotNull(await loader.LoadAsync("https://images.example/3.png", 16, ct));
        Assert.Equal(3, handler.RequestCount);

        Assert.NotNull(await loader.LoadAsync("https://images.example/2.png", 16, ct));
        Assert.Equal(4, handler.RequestCount);
    }

    [AvaloniaFact]
    public async Task RejectsUnsafeUrlsAndPrivateDnsWithoutCallingHandler()
    {
        string?[] unsafeUrls =
        [
            null,
            "",
            "   ",
            "not a url",
            "ftp://images.example/a.png",
            "http://localhost/a.png",
            "http://127.0.0.1/a.png",
            "http://192.168.1.2/a.png",
            "http://user:pass@images.example/a.png",
        ];
        var handler = new FakeHttpMessageHandler(_ =>
            throw new InvalidOperationException("Handler must not be called."));
        using var loader = new ThumbnailLoader(handler, PublicDns());
        var ct = TestContext.Current.CancellationToken;

        foreach (var url in unsafeUrls)
        {
            Assert.Null(await loader.LoadAsync(url!, 16, ct));
        }

        Assert.Equal(0, handler.RequestCount);

        var privateHandler = new FakeHttpMessageHandler(_ =>
            throw new InvalidOperationException("Handler must not be called."));
        using var privateLoader = new ThumbnailLoader(
            privateHandler,
            (_, _) => Task.FromResult(new[] { IPAddress.Parse("10.0.0.7") }));
        Assert.Null(await privateLoader.LoadAsync("https://internal.example/a.png", 16, ct));
        Assert.Equal(0, privateHandler.RequestCount);
    }

    [AvaloniaFact]
    public async Task RejectsNonImageOversizedAndMalformedResponses()
    {
        var ct = TestContext.Current.CancellationToken;

        var htmlHandler = new FakeHttpMessageHandler(_ =>
            TestHttpResponses.Bytes(TestImages.Png64x32, "text/html"));
        using var htmlLoader = new ThumbnailLoader(htmlHandler, PublicDns());
        Assert.Null(await htmlLoader.LoadAsync("https://images.example/a.png", 16, ct));
        Assert.Equal(1, htmlHandler.RequestCount);

        var oversized = new byte[ThumbnailLoader.MaxResponseBytes + 1];
        var largeHandler = new FakeHttpMessageHandler(_ =>
            TestHttpResponses.Bytes(oversized, "image/png", includeContentLength: false));
        using var largeLoader = new ThumbnailLoader(largeHandler, PublicDns());
        Assert.Null(await largeLoader.LoadAsync("https://images.example/large.png", 16, ct));
        Assert.Equal(1, largeHandler.RequestCount);

        var malformedHandler = new FakeHttpMessageHandler(_ =>
            TestHttpResponses.Bytes(new byte[] { 1, 2, 3, 4 }, "image/png"));
        using var malformedLoader = new ThumbnailLoader(malformedHandler, PublicDns());
        Assert.Null(await malformedLoader.LoadAsync("https://images.example/bad.png", 16, ct));
        Assert.Null(await malformedLoader.LoadAsync("https://images.example/bad.png", 16, ct));
        Assert.Equal(2, malformedHandler.RequestCount);
    }

    [AvaloniaFact]
    public async Task CancellationEmptyInputsAndFailuresReturnNull()
    {
        var ct = TestContext.Current.CancellationToken;
        var handler = new FakeHttpMessageHandler(_ =>
            throw new InvalidOperationException("Handler must not be called."));
        using var loader = new ThumbnailLoader(handler, PublicDns());

        Assert.Null(await loader.LoadAsync("", 16, ct));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Null(await loader.LoadAsync("https://images.example/a.png", 16, canceled.Token));
        Assert.Equal(0, handler.RequestCount);

        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var slowHandler = new FakeHttpMessageHandler(async (_, token) =>
        {
            started.TrySetResult(true);
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var slowLoader = new ThumbnailLoader(slowHandler, PublicDns());
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var loadTask = slowLoader.LoadAsync("https://images.example/slow.png", 16, cts.Token);
        await started.Task.WaitAsync(ct);
        cts.Cancel();
        Assert.Null(await loadTask);

        var throwingHandler = new FakeHttpMessageHandler(_ =>
            throw new HttpRequestException("network failure"));
        using var throwingLoader = new ThumbnailLoader(throwingHandler, PublicDns());
        Assert.Null(await throwingLoader.LoadAsync("https://images.example/a.png", 16, ct));
    }

    [AvaloniaFact]
    public async Task FollowsSafeRedirectsAndRejectsUnsafeRedirectTargets()
    {
        var ct = TestContext.Current.CancellationToken;
        var redirectHandler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsoluteUri == "https://images.example/start.png")
            {
                return TestHttpResponses.Redirect("/final.png");
            }

            return TestHttpResponses.Bytes(TestImages.Png64x32, "image/png");
        });
        using var redirectLoader = new ThumbnailLoader(redirectHandler, PublicDns());

        var bitmap = await redirectLoader.LoadAsync("https://images.example/start.png", 16, ct);

        Assert.NotNull(bitmap);
        Assert.Equal(2, redirectHandler.RequestCount);
        Assert.Equal(
            new[] { "https://images.example/start.png", "https://images.example/final.png" },
            redirectHandler.Requests.Select(request => request.Uri!.AbsoluteUri).ToArray());

        var unsafeRedirectHandler = new FakeHttpMessageHandler(_ =>
            TestHttpResponses.Redirect("http://127.0.0.1/secret.png"));
        using var unsafeRedirectLoader = new ThumbnailLoader(unsafeRedirectHandler, PublicDns());
        Assert.Null(await unsafeRedirectLoader.LoadAsync("https://images.example/start.png", 16, ct));
        Assert.Equal(1, unsafeRedirectHandler.RequestCount);
    }
}
