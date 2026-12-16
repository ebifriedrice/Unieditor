#pragma warning disable xUnit1051
using Unieditor.Avalonia.Services;
using Unieditor.Core.Files;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class PdfPreviewServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "unieditor-pdf-" + Guid.NewGuid().ToString("N"));
    private readonly FileAttachmentStore _store;
    private readonly FileAttachmentReader _reader;

    public PdfPreviewServiceTests()
    {
        _store = new FileAttachmentStore(_root);
        _reader = new FileAttachmentReader(_store);
    }

    public void Dispose()
    {
        _reader.Dispose();
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch
        {
        }
    }

    private async Task<StoredFileAttachment> SaveFixtureAsync(string fixture, string? name = null)
    {
        var bytes = TestFixtures.BytesOf(fixture);
        return await _store.SaveAsync(new MemoryStream(bytes), name ?? fixture, "application/pdf");
    }

    [Fact]
    public async Task RendersFirstPageIntoDecodedBgraImageWithPageCount()
    {
        var attachment = await SaveFixtureAsync("doc.pdf");
        var service = new PdfPreviewService(_reader);

        var result = await service.RenderAsync(attachment.Url);

        Assert.Equal(1, result.PageCount);
        var image = result.Image;
        Assert.False(image.IsAnimated);
        Assert.Equal(1, image.FrameCount);
        Assert.Equal(PdfPreviewService.PreviewWidth, image.Width);
        Assert.True(image.Height > 0);
        Assert.True(image.Height < image.Width);
        Assert.Equal(image.Width * image.Height * 4, image.FrameAt(0).Length);
        var pixels = image.FrameAt(0);
        Assert.Contains(pixels, value => value != 0);
        Assert.Equal(1, service.CachedCount);
        image.Dispose();
    }

    [Fact]
    public async Task CachesByUrlAndInvalidateForcesFreshRender()
    {
        var attachment = await SaveFixtureAsync("doc.pdf");
        var service = new PdfPreviewService(_reader);

        var first = await service.RenderAsync(attachment.Url);
        var second = await service.RenderAsync("  " + attachment.Url + "  ");

        Assert.Same(first, second);
        Assert.Equal(1, service.CachedCount);

        service.Invalidate(attachment.Url);
        Assert.Equal(0, service.CachedCount);
        var third = await service.RenderAsync(attachment.Url);
        Assert.NotSame(first, third);
        first.Image.Dispose();
        third.Image.Dispose();
    }

    [Fact]
    public async Task CacheEvictsLeastRecentlyUsedEntriesBeyondCapacity()
    {
        var service = new PdfPreviewService(_reader, cacheCapacity: 2);
        var pdf1 = await SaveFixtureAsync("doc.pdf", "one.pdf");
        var pdf2 = await SaveFixtureAsync("doc.pdf", "two.pdf");
        var pdf3 = await SaveFixtureAsync("doc.pdf", "three.pdf");

        var first = await service.RenderAsync(pdf1.Url);
        var second = await service.RenderAsync(pdf2.Url);
        Assert.Same(first, await service.RenderAsync(pdf1.Url));
        var third = await service.RenderAsync(pdf3.Url);

        Assert.Equal(2, service.CachedCount);
        Assert.NotSame(second, await service.RenderAsync(pdf2.Url));
        Assert.Same(third, await service.RenderAsync(pdf3.Url));
        first.Image.Dispose();
        second.Image.Dispose();
        third.Image.Dispose();
    }

    [Fact]
    public async Task CorruptPdfThrowsInvalidDataExceptionAndMissingFileThrowsFileNotFound()
    {
        var corrupt = await _store.SaveAsync(
            new MemoryStream("this is not a pdf"u8.ToArray()),
            "broken.pdf",
            "application/pdf");
        var service = new PdfPreviewService(_reader);

        await Assert.ThrowsAsync<InvalidDataException>(() => service.RenderAsync(corrupt.Url));
        Assert.Equal(0, service.CachedCount);

        var missingUrl = new Uri(Path.Combine(_store.RootDirectory, "missing.pdf")).AbsoluteUri;
        await Assert.ThrowsAsync<FileNotFoundException>(() => service.RenderAsync(missingUrl));
    }

    [Fact]
    public async Task RenderHonorsCancellationAndRejectsBlankUrl()
    {
        var attachment = await SaveFixtureAsync("doc.pdf");
        var service = new PdfPreviewService(_reader);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.RenderAsync(attachment.Url, cts.Token));
        await Assert.ThrowsAsync<ArgumentException>(() => service.RenderAsync("  "));
    }

    [Fact]
    public async Task ClearCacheDropsAllEntriesAndInvalidateHandlesUnknownUrl()
    {
        var attachment = await SaveFixtureAsync("doc.pdf");
        var service = new PdfPreviewService(_reader);
        var result = await service.RenderAsync(attachment.Url);

        service.Invalidate("https://example.com/unknown.pdf");
        service.Invalidate(null);
        Assert.Equal(1, service.CachedCount);

        service.ClearCache();
        Assert.Equal(0, service.CachedCount);
        result.Image.Dispose();
    }
}
