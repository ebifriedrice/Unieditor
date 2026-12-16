#pragma warning disable xUnit1051
using Unieditor.Avalonia.Services;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class ImageDecodingTests
{
    private static DecodedImage DecodeFixture(string fileName)
    {
        using var stream = File.OpenRead(TestFixtures.PathOf(fileName));
        return ImageDecoding.Decode(stream);
    }

    [Fact]
    public void StaticPngDecodesToOneOpaqueBgraFrame()
    {
        using var image = DecodeFixture("preview.png");

        Assert.Equal(480, image.Width);
        Assert.Equal(270, image.Height);
        Assert.Equal(1, image.FrameCount);
        Assert.False(image.IsAnimated);
        Assert.False(image.IsDisposed);
        Assert.Equal(480 * 270 * 4, image.FrameAt(0).Length);
        Assert.Equal(DecodedImage.DefaultFrameDuration, image.DurationAt(0));
        Assert.Equal([DecodedImage.DefaultFrameDuration], image.FrameDurations);
    }

    [Theory]
    [InlineData("anim.gif")]
    [InlineData("anim.webp")]
    public void AnimatedImagesDecodeAllFramesWithDurations(string fixture)
    {
        using var image = DecodeFixture(fixture);

        Assert.Equal(240, image.Width);
        Assert.Equal(240, image.Height);
        Assert.Equal(4, image.FrameCount);
        Assert.True(image.IsAnimated);
        Assert.Equal(4, image.Frames.Count);
        Assert.All(image.FrameDurations, duration => Assert.Equal(TimeSpan.FromMilliseconds(250), duration));
        Assert.Equal(4, image.Frames.Select(frame => Convert.ToBase64String(frame)).Distinct().Count());
    }

    [Fact]
    public void InvalidBytesThrowInvalidDataException()
    {
        using var stream = new MemoryStream("not an image"u8.ToArray());

        Assert.Throws<InvalidDataException>(() => ImageDecoding.Decode(stream));
    }

    [Fact]
    public void DecodeHonorsCancellationBeforeReading()
    {
        using var stream = new MemoryStream(TestFixtures.BytesOf("preview.png"));
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => ImageDecoding.Decode(stream, cts.Token));
    }

    [Fact]
    public void DisposedImageReportsDisposedAndDropsFrames()
    {
        var image = DecodeFixture("anim.gif");
        var frame = image.FrameAt(0);
        Assert.NotNull(frame);

        image.Dispose();
        image.Dispose();

        Assert.True(image.IsDisposed);
        Assert.Equal(0, image.FrameCount);
        Assert.Empty(image.Frames);
        Assert.Empty(image.FrameDurations);
        Assert.Throws<ObjectDisposedException>(() => image.FrameAt(0));
    }
}
