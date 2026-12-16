using Unieditor.Avalonia.Services;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class LinkVideoMetadataTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://m.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://music.youtube.com/watch?v=dQw4w9WgXcQ&t=30s")]
    [InlineData("https://www.youtube.com/watch?feature=share&v=dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ?t=42")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/live/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ")]
    public void RecognizesAndCanonicalizesYouTubeVariants(string url)
    {
        Assert.True(LinkMetadataService.TryBuildVideoMetadata(url, out var metadata));
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", metadata!.Url);
        Assert.Equal("youtube", metadata.Provider);
        Assert.Equal("YouTube", metadata.SiteName);
        Assert.Equal(
            "https://i.ytimg.com/vi/dQw4w9WgXcQ/hqdefault.jpg",
            metadata.ImageUrl);
        Assert.Null(metadata.Title);
        Assert.Null(metadata.Description);
        Assert.Null(metadata.FileName);
    }

    [Theory]
    [InlineData("https://vimeo.com/76979871")]
    [InlineData("https://www.vimeo.com/76979871")]
    [InlineData("https://player.vimeo.com/video/76979871")]
    [InlineData("https://player.vimeo.com/video/76979871?h=abc")]
    public void RecognizesAndCanonicalizesVimeoVariants(string url)
    {
        Assert.True(LinkMetadataService.TryBuildVideoMetadata(url, out var metadata));
        Assert.Equal("https://vimeo.com/76979871", metadata!.Url);
        Assert.Equal("vimeo", metadata.Provider);
        Assert.Equal("Vimeo", metadata.SiteName);
        Assert.Null(metadata.ImageUrl);
    }

    [Fact]
    public void AcceptsOtherPublicHttpUrlsAsGenericVideoCards()
    {
        Assert.True(LinkMetadataService.TryBuildVideoMetadata(
            "https://example.com/videos/talk",
            out var metadata));
        Assert.Equal("https://example.com/videos/talk", metadata!.Url);
        Assert.Null(metadata.Provider);
        Assert.Null(metadata.SiteName);
        Assert.Null(metadata.ImageUrl);
        Assert.Null(metadata.FileName);

        Assert.True(LinkMetadataService.TryBuildVideoMetadata(
            "https://www.youtube.com/channel/not-a-video",
            out var youtubePage));
        Assert.Equal("https://www.youtube.com/channel/not-a-video", youtubePage!.Url);
        Assert.Null(youtubePage.Provider);
        Assert.Null(youtubePage.ImageUrl);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a url")]
    [InlineData("/relative/video")]
    [InlineData("ftp://example.com/video")]
    [InlineData("javascript:alert(1)")]
    [InlineData("http://localhost/video")]
    [InlineData("http://127.0.0.1/video")]
    [InlineData("http://192.168.1.10/video")]
    public void RejectsInvalidNonHttpAndUnsafeUrls(string? url)
    {
        Assert.False(LinkMetadataService.TryBuildVideoMetadata(url, out var metadata));
        Assert.Null(metadata);
    }
}
