using System.Net;
using System.Net.Sockets;
using Avalonia.Media.Imaging;

namespace Unieditor.Avalonia.Services;

/// <summary>
/// Loads remote thumbnails through the same public-URL safety rules as link metadata,
/// bounded to an 8-second request, 5 MB response and requested decode width, with a small
/// thread-safe LRU cache of successfully decoded bitmaps keyed by URL and width. Redirects
/// are followed manually for at most three hops and every target is revalidated. Unsafe
/// URLs, non-image responses, oversized bodies, decoding failures, timeouts and cancellation
/// all return null rather than throwing into the UI.
/// </summary>
public sealed class ThumbnailLoader : IThumbnailLoader, IDisposable
{
    public const int DefaultTargetWidth = 480;
    public const int MaxTargetWidth = 2048;
    public const int MaxResponseBytes = 5 * 1024 * 1024;
    public const int MaxRedirects = 3;
    public const int DefaultCacheCapacity = 48;
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(8);

    private const string UserAgent = "Unieditor/1.0";

    private readonly HttpClient _httpClient;
    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _dnsResolver;
    private readonly int _cacheCapacity;
    private readonly object _cacheLock = new();
    private readonly Dictionary<(string Url, int Width), LinkedListNode<CacheEntry>> _cache = new();
    private readonly LinkedList<CacheEntry> _lru = new();

    public ThumbnailLoader(
        HttpMessageHandler? handler = null,
        Func<string, CancellationToken, Task<IPAddress[]>>? dnsResolver = null,
        int cacheCapacity = DefaultCacheCapacity)
    {
        if (cacheCapacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(cacheCapacity));
        }

        _cacheCapacity = cacheCapacity;
        _dnsResolver = dnsResolver ?? ResolveDnsAsync;
        if (handler is null)
        {
            var defaultHandler = new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                AutomaticDecompression = DecompressionMethods.None,
            };
            _httpClient = new HttpClient(defaultHandler, disposeHandler: true)
            {
                Timeout = Timeout.InfiniteTimeSpan,
            };
        }
        else
        {
            if (handler is HttpClientHandler configuredHandler)
            {
                configuredHandler.AllowAutoRedirect = false;
                configuredHandler.UseCookies = false;
            }

            _httpClient = new HttpClient(handler, disposeHandler: false)
            {
                Timeout = Timeout.InfiniteTimeSpan,
            };
        }
    }

    /// <summary>
    /// Shared loader used by link card views in the running application. Tests inject their
    /// own loader or handler and resolver pair.
    /// </summary>
    public static ThumbnailLoader Default { get; } = new();

    public void Dispose()
    {
        _httpClient.Dispose();
    }

    public async Task<Bitmap?> LoadAsync(
        string url,
        int targetWidth = DefaultTargetWidth,
        CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested || string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        var trimmedUrl = url.Trim();
        if (!LinkMetadataService.TryGetSafePublicUri(trimmedUrl, out var initialUri))
        {
            return null;
        }

        if (targetWidth <= 0)
        {
            targetWidth = DefaultTargetWidth;
        }
        else if (targetWidth > MaxTargetWidth)
        {
            targetWidth = MaxTargetWidth;
        }

        var key = (trimmedUrl, targetWidth);
        if (TryGetCached(key, out var cached))
        {
            return cached;
        }

        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(RequestTimeout);
            var token = timeoutCts.Token;

            var bytes = await DownloadImageBytesAsync(initialUri, token).ConfigureAwait(false);
            if (bytes is null || bytes.Length == 0 || token.IsCancellationRequested)
            {
                return null;
            }

            var bitmap = await DecodeAsync(bytes, targetWidth, token).ConfigureAwait(false);
            if (bitmap is null)
            {
                return null;
            }

            if (ct.IsCancellationRequested)
            {
                bitmap.Dispose();
                return null;
            }

            return AddToCache(key, bitmap);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task<byte[]?> DownloadImageBytesAsync(
        Uri initialUri,
        CancellationToken cancellationToken)
    {
        var currentUri = initialUri;
        for (var redirects = 0; ; redirects++)
        {
            if (!await IsSafeResolvedUriAsync(currentUri, cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, currentUri);
            request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
            request.Headers.TryAddWithoutValidation("Accept", "image/*,*/*;q=0.8");
            using var response = await _httpClient
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            if (IsRedirectStatus(response.StatusCode))
            {
                if (redirects >= MaxRedirects)
                {
                    return null;
                }

                var location = response.Headers.Location;
                if (location is null)
                {
                    return null;
                }

                Uri target;
                try
                {
                    target = location.IsAbsoluteUri
                        ? location
                        : new Uri(currentUri, location);
                }
                catch (UriFormatException)
                {
                    return null;
                }

                if (!LinkMetadataService.TryGetSafePublicUri(target.AbsoluteUri, out var nextUri))
                {
                    return null;
                }

                currentUri = nextUri;
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var content = response.Content;
            var mediaType = content?.Headers.ContentType?.MediaType;
            if (string.IsNullOrWhiteSpace(mediaType) ||
                !mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (content!.Headers.ContentLength is long contentLength &&
                contentLength > MaxResponseBytes)
            {
                return null;
            }

            return await ReadLimitedBytesAsync(content, MaxResponseBytes, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task<bool> IsSafeResolvedUriAsync(Uri uri, CancellationToken cancellationToken)
    {
        if (!LinkMetadataService.TryGetSafePublicUri(uri.AbsoluteUri, out var safeUri))
        {
            return false;
        }

        if (safeUri.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6)
        {
            return true;
        }

        try
        {
            var addresses = await _dnsResolver(safeUri.DnsSafeHost, cancellationToken)
                .ConfigureAwait(false);
            if (addresses is null || addresses.Length == 0)
            {
                return false;
            }

            foreach (var address in addresses)
            {
                if (!LinkMetadataService.IsSafePublicAddress(address))
                {
                    return false;
                }
            }

            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool IsRedirectStatus(HttpStatusCode statusCode)
    {
        return statusCode is
            HttpStatusCode.MovedPermanently or
            HttpStatusCode.Found or
            HttpStatusCode.SeeOther or
            HttpStatusCode.TemporaryRedirect or
            HttpStatusCode.PermanentRedirect;
    }

    private static async Task<byte[]?> ReadLimitedBytesAsync(
        HttpContent content,
        int maxBytes,
        CancellationToken cancellationToken)
    {
        using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[16384];
        var total = 0;
        while (true)
        {
            var read = await stream
                .ReadAsync(chunk.AsMemory(0, chunk.Length), cancellationToken)
                .ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            total += read;
            if (total > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static Task<Bitmap?> DecodeAsync(byte[] bytes, int targetWidth, CancellationToken token)
    {
        return Task.Run(() =>
        {
            try
            {
                token.ThrowIfCancellationRequested();
                using var stream = new MemoryStream(bytes, writable: false);
                return Bitmap.DecodeToWidth(
                    stream,
                    targetWidth,
                    BitmapInterpolationMode.HighQuality);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                return null;
            }
        }, token);
    }

    private bool TryGetCached((string Url, int Width) key, out Bitmap? bitmap)
    {
        lock (_cacheLock)
        {
            if (_cache.TryGetValue(key, out var node))
            {
                _lru.Remove(node);
                _lru.AddFirst(node);
                bitmap = node.Value.Bitmap;
                return true;
            }
        }

        bitmap = null;
        return false;
    }

    private Bitmap AddToCache((string Url, int Width) key, Bitmap bitmap)
    {
        lock (_cacheLock)
        {
            if (_cache.TryGetValue(key, out var existing))
            {
                _lru.Remove(existing);
                _lru.AddFirst(existing);
                bitmap.Dispose();
                return existing.Value.Bitmap;
            }

            var node = new LinkedListNode<CacheEntry>(new CacheEntry(key, bitmap));
            _lru.AddFirst(node);
            _cache[key] = node;
            while (_lru.Count > _cacheCapacity)
            {
                var last = _lru.Last!;
                _lru.RemoveLast();
                _cache.Remove(last.Value.Key);
                // Evicted bitmaps may still be referenced by a visible Image control, so
                // they are left for the GC/finalizer rather than disposed underneath the UI.
            }

            return bitmap;
        }
    }

    private static Task<IPAddress[]> ResolveDnsAsync(
        string host,
        CancellationToken cancellationToken)
    {
        return Dns.GetHostAddressesAsync(host, cancellationToken);
    }

    private sealed record CacheEntry((string Url, int Width) Key, Bitmap Bitmap);
}
