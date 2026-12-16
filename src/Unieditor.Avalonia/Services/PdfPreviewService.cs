using PDFtoImage;
using Unieditor.Core.Files;

namespace Unieditor.Avalonia.Services;

public sealed record PdfPreviewResult(DecodedImage Image, int PageCount);

/// <summary>
/// Renders the first page of a PDF attachment into a decoded image with PDFtoImage on a
/// background thread. Successful renders are cached per URL in a bounded LRU so revisiting a
/// block or reattaching a view does not rasterize the page again; replacing an attachment
/// produces a new stored URL, and callers can also invalidate an old URL explicitly. The
/// service checks page count before rasterizing so the metadata footer can show it when
/// available, and wraps rendering failures in <see cref="InvalidDataException"/> while letting
/// missing-file and cancellation signals pass through.
/// </summary>
public sealed class PdfPreviewService
{
    public const int DefaultCacheCapacity = 16;
    public const int PreviewWidth = 1000;
    public const int PreviewDpi = 144;

    private readonly IFileAttachmentReader _reader;
    private readonly int _cacheCapacity;
    private readonly object _cacheLock = new();
    private readonly Dictionary<string, LinkedListNode<CacheEntry>> _cache = new(StringComparer.Ordinal);
    private readonly LinkedList<CacheEntry> _lru = new();

    public PdfPreviewService(IFileAttachmentReader? reader = null, int cacheCapacity = DefaultCacheCapacity)
    {
        if (cacheCapacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(cacheCapacity));
        }

        _reader = reader ?? FileAttachmentRuntime.Reader;
        _cacheCapacity = cacheCapacity;
    }

    public static PdfPreviewService Default { get; } = new();

    public async Task<PdfPreviewResult> RenderAsync(string url, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new ArgumentException("A PDF URL is required.", nameof(url));
        }

        var key = url.Trim();
        cancellationToken.ThrowIfCancellationRequested();
        if (TryGetCached(key, out var cached))
        {
            return cached;
        }

        byte[] bytes;
        await using (var source = await _reader.OpenAsync(key, cancellationToken))
        using (var memory = new MemoryStream())
        {
            await source.CopyToAsync(memory, 81920, cancellationToken);
            bytes = memory.ToArray();
        }

        cancellationToken.ThrowIfCancellationRequested();
        var result = await Task.Run(() => RenderCore(bytes, cancellationToken), cancellationToken);
        return AddToCache(key, result);
    }

    /// <summary>Drops any cached preview for <paramref name="url"/>.</summary>
    public void Invalidate(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        lock (_cacheLock)
        {
            if (_cache.TryGetValue(url.Trim(), out var node))
            {
                _lru.Remove(node);
                _cache.Remove(node.Value.Key);
            }
        }
    }

    public void ClearCache()
    {
        lock (_cacheLock)
        {
            _cache.Clear();
            _lru.Clear();
        }
    }

    internal int CachedCount
    {
        get
        {
            lock (_cacheLock)
            {
                return _cache.Count;
            }
        }
    }

    private static PdfPreviewResult RenderCore(byte[] bytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!(OperatingSystem.IsWindows() ||
              OperatingSystem.IsLinux() ||
              OperatingSystem.IsMacOS() ||
              OperatingSystem.IsAndroidVersionAtLeast(31) ||
              OperatingSystem.IsIOSVersionAtLeast(13, 6) ||
              OperatingSystem.IsMacCatalystVersionAtLeast(13, 5)))
        {
            throw new PlatformNotSupportedException("PDF previews are not supported on this platform.");
        }

        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            var pageCount = 0;
            try
            {
                // The platform guard above narrows this path to the platforms PDFtoImage
                // supports; the analyzer cannot track the combined early throw.
#pragma warning disable CA1416
                pageCount = Conversion.GetPageCount(stream, leaveOpen: true, null);
#pragma warning restore CA1416
                stream.Position = 0;
            }
            catch
            {
                pageCount = 0;
                stream.Position = 0;
            }

            var options = new RenderOptions
            {
                Dpi = PreviewDpi,
                Width = PreviewWidth,
                WithAspectRatio = true,
            };
#pragma warning disable CA1416
            using var bitmap = Conversion.ToImage(stream, 0, leaveOpen: true, null, options);
#pragma warning restore CA1416
            cancellationToken.ThrowIfCancellationRequested();
            var image = DecodedImage.FromSkBitmap(bitmap);
            return new PdfPreviewResult(image, pageCount);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidDataException("The PDF preview could not be rendered.", ex);
        }
    }

    private bool TryGetCached(string key, out PdfPreviewResult result)
    {
        lock (_cacheLock)
        {
            if (_cache.TryGetValue(key, out var node))
            {
                _lru.Remove(node);
                _lru.AddFirst(node);
                result = node.Value.Result;
                return true;
            }
        }

        result = null!;
        return false;
    }

    private PdfPreviewResult AddToCache(string key, PdfPreviewResult result)
    {
        lock (_cacheLock)
        {
            if (_cache.TryGetValue(key, out var existing))
            {
                _lru.Remove(existing);
                _lru.AddFirst(existing);
                return existing.Value.Result;
            }

            var node = new LinkedListNode<CacheEntry>(new CacheEntry(key, result));
            _lru.AddFirst(node);
            _cache[key] = node;
            while (_lru.Count > _cacheCapacity)
            {
                var last = _lru.Last!;
                _lru.RemoveLast();
                _cache.Remove(last.Value.Key);
                // A visible AnimatedImageControl may still hold this decoded image, so evicted
                // entries are left for the GC instead of being disposed underneath the UI.
            }

            return result;
        }
    }

    private sealed record CacheEntry(string Key, PdfPreviewResult Result);
}
