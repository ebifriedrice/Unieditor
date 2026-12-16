using System.Net;
using Unieditor.Avalonia.Services;
using Unieditor.Demo;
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
}
