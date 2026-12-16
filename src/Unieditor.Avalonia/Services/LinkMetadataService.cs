using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace Unieditor.Avalonia.Services;

/// <summary>
/// Fetches and parses link metadata from public web pages and builds offline metadata for
/// video and PDF links. Every network entry point validates the target syntactically and
/// refuses loopback, private, link-local, carrier-grade, multicast and otherwise non-public
/// addresses, including IPv4-mapped IPv6 forms. During a fetch the host is resolved through
/// an injectable resolver and every redirect target is revalidated before it is requested.
/// Failures of any kind, including malformed input and timeouts, yield null rather than
/// throwing into the UI.
/// </summary>
public sealed class LinkMetadataService : IDisposable
{
    public const int MaxRedirects = 3;
    public const int MaxResponseBytes = 256 * 1024;
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(8);

    private const string UserAgent = "Unieditor/1.0";

    private readonly HttpClient _httpClient;
    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _dnsResolver;

    public LinkMetadataService(
        HttpMessageHandler? handler = null,
        Func<string, CancellationToken, Task<IPAddress[]>>? dnsResolver = null)
    {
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
    /// Shared instance used by app code that does not need to inject a handler or resolver.
    /// Tests construct their own instance with a fake handler and resolver.
    /// </summary>
    public static LinkMetadataService Default { get; } = new();

    public void Dispose()
    {
        _httpClient.Dispose();
    }

    /// <summary>
    /// Fetches an HTML page and returns its extracted link metadata, or null when the URL is
    /// unsafe, DNS resolves to a non-public address, the request fails or times out, the
    /// response is not HTML, the body exceeds 256 KB, or a redirect leaves the safe public
    /// http/https space. Redirects are handled manually up to three hops and every target is
    /// revalidated before it is requested. No cookies, credentials or caller headers are sent,
    /// and no failure escapes as an exception.
    /// </summary>
    public async Task<LinkMetadata?> FetchAsync(string url, CancellationToken ct = default)
    {
        if (!TryGetSafePublicUri(url, out var currentUri) || ct.IsCancellationRequested)
        {
            return null;
        }

        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(RequestTimeout);
            var token = timeoutCts.Token;

            for (var redirects = 0; ; redirects++)
            {
                if (!await IsSafeResolvedUriAsync(currentUri, token).ConfigureAwait(false))
                {
                    return null;
                }

                using var request = new HttpRequestMessage(HttpMethod.Get, currentUri);
                request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
                request.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml");
                using var response = await _httpClient
                    .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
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
                        target = location.IsAbsoluteUri ? location : new Uri(currentUri, location);
                    }
                    catch (UriFormatException)
                    {
                        return null;
                    }

                    if (!TryGetSafePublicUri(target.AbsoluteUri, out var nextUri))
                    {
                        return null;
                    }

                    currentUri = nextUri;
                    continue;
                }

                if ((int)response.StatusCode < 200 || (int)response.StatusCode >= 300)
                {
                    return null;
                }

                var content = response.Content;
                var contentType = content?.Headers.ContentType;
                if (!IsHtmlMediaType(contentType?.MediaType))
                {
                    return null;
                }

                if (content!.Headers.ContentLength is long contentLength &&
                    contentLength > MaxResponseBytes)
                {
                    return null;
                }

                var bytes = await ReadLimitedBytesAsync(content, MaxResponseBytes, token)
                    .ConfigureAwait(false);
                if (bytes is null)
                {
                    return null;
                }

                var html = DecodeHtml(bytes, contentType?.CharSet);
                return ParseHtmlMetadata(html, currentUri);
            }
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

    /// <summary>
    /// Returns true when <paramref name="rawUrl"/> is an absolute http or https URL whose
    /// host is not a localhost name and, when the host is an IP literal, is a safe public
    /// address. No DNS resolution is performed here; callers that fetch must also resolve and
    /// validate resolved addresses.
    /// </summary>
    public static bool IsSafePublicUrl(string? rawUrl)
    {
        return TryGetSafePublicUri(rawUrl, out _);
    }

    /// <summary>
    /// Parses and validates a URL, returning the absolute URI when it is a safe public http
    /// or https target.
    /// </summary>
    public static bool IsSafePublicUrl(string? rawUrl, [NotNullWhen(true)] out Uri? uri)
    {
        return TryGetSafePublicUri(rawUrl, out uri);
    }

    internal static bool TryGetSafePublicUri(string? rawUrl, [NotNullWhen(true)] out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return false;
        }

        var trimmed = rawUrl.Trim();
        if (trimmed.IndexOf('\\') >= 0 || trimmed.Any(char.IsControl))
        {
            return false;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed))
        {
            return false;
        }

        if (!string.Equals(parsed.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(parsed.Host) || parsed.UserInfo.Length > 0)
        {
            return false;
        }

        if (ContainsAuthorityCredentials(trimmed))
        {
            return false;
        }

        if (parsed.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6)
        {
            if (!IPAddress.TryParse(GetHostForAddress(parsed), out var address) ||
                !IsSafePublicAddress(address))
            {
                return false;
            }
        }
        else
        {
            if (IsDisallowedHostName(parsed.Host))
            {
                return false;
            }
        }

        uri = parsed;
        return true;
    }

    /// <summary>
    /// Classifies an IP address as a safe public destination. Loopback, unspecified,
    /// private, link-local, carrier-grade NAT, multicast, reserved, documentation and IPv6
    /// unique-local ranges are rejected; IPv4-mapped, IPv4-compatible, 6to4 and NAT64 forms
    /// are checked through their embedded IPv4 address.
    /// </summary>
    public static bool IsSafePublicAddress(IPAddress? address)
    {
        if (address is null)
        {
            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            return IsSafePublicIPv4(address);
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return IsSafePublicIPv6(address);
        }

        return false;
    }

    /// <summary>
    /// Extracts link metadata from an HTML document using Open Graph tags first, then Twitter
    /// card tags, then standard title and description elements. Text values are trimmed and
    /// empty values become null. Image URLs are resolved against <paramref name="baseUri"/>
    /// and ignored when they resolve outside a safe public http or https target. Parsing is
    /// scriptless and never loads subresources; malformed markup never throws.
    /// </summary>
    public static LinkMetadata? ParseHtmlMetadata(string? html, Uri? baseUri)
    {
        if (html is null || baseUri is null)
        {
            return null;
        }

        try
        {
            var parser = new HtmlParser(new HtmlParserOptions
            {
                IsScripting = false,
                IsEmbedded = false,
                IsSupportingProcessingInstructions = false,
            });
            var document = parser.ParseDocument(html);
            var metaValues = CollectMetaValues(document);

            var title = FirstMetaValue(metaValues, "og:title") ??
                FirstMetaValue(metaValues, "twitter:title") ??
                Clean(document.QuerySelector("title")?.TextContent);
            var description = FirstMetaValue(metaValues, "og:description") ??
                FirstMetaValue(metaValues, "twitter:description") ??
                FirstMetaValue(metaValues, "description");
            var siteName = FirstMetaValue(metaValues, "og:site_name");
            var imageUrl = ResolveFirstSafeImage(
                baseUri,
                metaValues,
                "og:image:secure_url",
                "og:image",
                "twitter:image",
                "twitter:image:src");

            return new LinkMetadata(
                baseUri.AbsoluteUri,
                Title: title,
                Description: description,
                SiteName: siteName,
                ImageUrl: imageUrl);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Builds video link metadata without network access. YouTube and Vimeo URLs are
    /// recognized across their common host and path variants and canonicalized with their
    /// provider, site name and, for YouTube, a deterministic thumbnail URL. Any other valid
    /// public http or https URL is accepted as a generic video card; invalid, non-http and
    /// unsafe targets return false.
    /// </summary>
    public static bool TryBuildVideoMetadata(
        string? url,
        [NotNullWhen(true)] out LinkMetadata? metadata)
    {
        metadata = null;
        if (!TryGetSafePublicUri(url, out var uri))
        {
            return false;
        }

        var host = GetNormalizedHost(uri);
        if (IsYouTubeHost(host) && TryExtractYouTubeId(uri, host, out var youtubeId))
        {
            metadata = new LinkMetadata(
                $"https://www.youtube.com/watch?v={youtubeId}",
                SiteName: "YouTube",
                ImageUrl: $"https://i.ytimg.com/vi/{youtubeId}/hqdefault.jpg",
                Provider: "youtube");
            return true;
        }

        if (IsVimeoHost(host) && TryExtractVimeoId(uri, out var vimeoId))
        {
            metadata = new LinkMetadata(
                $"https://vimeo.com/{vimeoId}",
                SiteName: "Vimeo",
                Provider: "vimeo");
            return true;
        }

        metadata = new LinkMetadata(uri.AbsoluteUri);
        return true;
    }

    /// <summary>
    /// Builds PDF link metadata without network access or downloading the file. The file
    /// name comes from the decoded last path segment with a "document.pdf" fallback when
    /// the path has no segment, and the site name is the host without a leading www.
    /// Invalid, non-http and unsafe targets return null.
    /// </summary>
    public static LinkMetadata? BuildPdfMetadata(string? url)
    {
        if (!TryGetSafePublicUri(url, out var uri))
        {
            return null;
        }

        var siteName = GetNormalizedHost(uri);
        if (siteName.StartsWith("www.", StringComparison.Ordinal))
        {
            siteName = siteName[4..];
        }

        return new LinkMetadata(
            uri.AbsoluteUri,
            SiteName: siteName,
            FileName: ExtractPdfFileName(uri));
    }

    private static string ExtractPdfFileName(Uri uri)
    {
        var path = uri.AbsolutePath;
        if (string.IsNullOrEmpty(path) || path.EndsWith('/'))
        {
            return "document.pdf";
        }

        var lastSlash = path.LastIndexOf('/');
        var raw = lastSlash >= 0 ? path[(lastSlash + 1)..] : path;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "document.pdf";
        }

        string decoded;
        try
        {
            decoded = Uri.UnescapeDataString(raw);
        }
        catch (UriFormatException)
        {
            decoded = raw;
        }

        decoded = decoded.Trim();
        return string.IsNullOrEmpty(decoded) ? "document.pdf" : decoded;
    }

    private static Dictionary<string, List<string>> CollectMetaValues(IDocument document)
    {
        var values = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var meta in document.QuerySelectorAll("meta"))
        {
            var key = Clean(meta.GetAttribute("property")) ?? Clean(meta.GetAttribute("name"));
            var content = Clean(meta.GetAttribute("content"));
            if (key is null || content is null)
            {
                continue;
            }

            if (!values.TryGetValue(key, out var list))
            {
                list = [];
                values[key] = list;
            }

            list.Add(content);
        }

        return values;
    }

    private static string? FirstMetaValue(Dictionary<string, List<string>> metaValues, string key)
    {
        if (!metaValues.TryGetValue(key, out var values))
        {
            return null;
        }

        foreach (var value in values)
        {
            var cleaned = Clean(value);
            if (cleaned is not null)
            {
                return cleaned;
            }
        }

        return null;
    }

    private static string? ResolveFirstSafeImage(
        Uri baseUri,
        Dictionary<string, List<string>> metaValues,
        params string[] keys)
    {
        foreach (var key in keys)
        {
            if (!metaValues.TryGetValue(key, out var values))
            {
                continue;
            }

            foreach (var value in values)
            {
                var resolved = ResolveSafeImageUrl(baseUri, value);
                if (resolved is not null)
                {
                    return resolved;
                }
            }
        }

        return null;
    }

    private static string? ResolveSafeImageUrl(Uri baseUri, string value)
    {
        var cleaned = Clean(value);
        if (cleaned is null)
        {
            return null;
        }

        try
        {
            Uri? candidate;
            if (!cleaned.StartsWith("//", StringComparison.Ordinal) &&
                HasUriScheme(cleaned) &&
                Uri.TryCreate(cleaned, UriKind.Absolute, out var absolute))
            {
                candidate = absolute;
            }
            else if (Uri.TryCreate(baseUri, cleaned, out var combined))
            {
                candidate = combined;
            }
            else
            {
                return null;
            }

            return TryGetSafePublicUri(candidate.AbsoluteUri, out var safe)
                ? safe.AbsoluteUri
                : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static bool IsYouTubeHost(string host)
    {
        return host.Equals("youtube.com", StringComparison.Ordinal) ||
            host.EndsWith(".youtube.com", StringComparison.Ordinal) ||
            host.Equals("youtu.be", StringComparison.Ordinal) ||
            host.EndsWith(".youtu.be", StringComparison.Ordinal) ||
            host.Equals("youtube-nocookie.com", StringComparison.Ordinal) ||
            host.EndsWith(".youtube-nocookie.com", StringComparison.Ordinal);
    }

    private static bool IsVimeoHost(string host)
    {
        return host.Equals("vimeo.com", StringComparison.Ordinal) ||
            host.EndsWith(".vimeo.com", StringComparison.Ordinal);
    }

    private static bool TryExtractYouTubeId(
        Uri uri,
        string host,
        [NotNullWhen(true)] out string? videoId)
    {
        videoId = null;
        var segments = GetPathSegments(uri);
        if (host.Equals("youtu.be", StringComparison.Ordinal) ||
            host.EndsWith(".youtu.be", StringComparison.Ordinal))
        {
            return segments.Length > 0 && TryUseYouTubeId(segments[0], out videoId);
        }

        if (segments.Length == 0)
        {
            return false;
        }

        var candidate = segments[0].ToLowerInvariant() switch
        {
            "watch" => GetQueryParameter(uri, "v"),
            "shorts" or "embed" or "live" or "v" => segments.Length > 1 ? segments[1] : null,
            _ => null,
        };
        return TryUseYouTubeId(candidate, out videoId);
    }

    private static bool TryUseYouTubeId(string? candidate, [NotNullWhen(true)] out string? videoId)
    {
        videoId = null;
        if (candidate is null || !IsValidVideoId(candidate))
        {
            return false;
        }

        videoId = candidate;
        return true;
    }

    private static bool IsValidVideoId(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 64)
        {
            return false;
        }

        foreach (var ch in value)
        {
            if (!char.IsAsciiLetterOrDigit(ch) && ch != '-' && ch != '_')
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryExtractVimeoId(Uri uri, [NotNullWhen(true)] out string? videoId)
    {
        videoId = null;
        foreach (var segment in GetPathSegments(uri))
        {
            if (segment.Length is > 0 and <= 20 && segment.All(char.IsAsciiDigit))
            {
                videoId = segment;
                return true;
            }
        }

        return false;
    }

    private static string[] GetPathSegments(Uri uri)
    {
        return uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
    }

    private static string? GetQueryParameter(Uri uri, string name)
    {
        var query = uri.Query;
        if (string.IsNullOrEmpty(query))
        {
            return null;
        }

        if (query[0] == '?')
        {
            query = query[1..];
        }

        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');
            var rawKey = separator >= 0 ? pair[..separator] : pair;
            var rawValue = separator >= 0 ? pair[(separator + 1)..] : string.Empty;
            string key;
            string value;
            try
            {
                key = Uri.UnescapeDataString(rawKey.Replace('+', ' '));
                value = Uri.UnescapeDataString(rawValue.Replace('+', ' '));
            }
            catch (UriFormatException)
            {
                continue;
            }

            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase) &&
                value.Length > 0)
            {
                return value;
            }
        }

        return null;
    }

    private static string GetNormalizedHost(Uri uri)
    {
        return uri.Host.Trim('[', ']').TrimEnd('.').ToLowerInvariant();
    }

    private static bool HasUriScheme(string value)
    {
        var colon = value.IndexOf(':');
        if (colon <= 0)
        {
            return false;
        }

        for (var i = 0; i < colon; i++)
        {
            var ch = value[i];
            if (i == 0)
            {
                if (!char.IsAsciiLetter(ch))
                {
                    return false;
                }
            }
            else if (!char.IsAsciiLetterOrDigit(ch) && ch is not '+' and not '-' and not '.')
            {
                return false;
            }
        }

        return true;
    }

    private static string? Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim();
    }

    private async Task<bool> IsSafeResolvedUriAsync(Uri uri, CancellationToken cancellationToken)
    {
        if (!TryGetSafePublicUri(uri.AbsoluteUri, out var safeUri))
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
                if (!IsSafePublicAddress(address))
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

    private static bool IsHtmlMediaType(string? mediaType)
    {
        return string.Equals(mediaType, "text/html", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(mediaType, "application/xhtml+xml", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<byte[]?> ReadLimitedBytesAsync(
        HttpContent content,
        int maxBytes,
        CancellationToken cancellationToken)
    {
        using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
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

    private static string DecodeHtml(byte[] bytes, string? charset)
    {
        var encoding = Encoding.UTF8;
        if (!string.IsNullOrWhiteSpace(charset))
        {
            try
            {
                encoding = Encoding.GetEncoding(charset.Trim().Trim('"'));
            }
            catch (Exception)
            {
                encoding = Encoding.UTF8;
            }
        }

        using var stream = new MemoryStream(bytes, writable: false);
        using var reader = new StreamReader(
            stream,
            encoding,
            detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    private static bool IsSafePublicIPv4(IPAddress address)
    {
        Span<byte> bytes = stackalloc byte[4];
        if (!address.TryWriteBytes(bytes, out var written) || written != 4)
        {
            return false;
        }

        var a = bytes[0];
        var b = bytes[1];
        var c = bytes[2];

        if (a == 0)
        {
            return false;
        }

        if (a == 10)
        {
            return false;
        }

        if (a == 100 && b is >= 64 and <= 127)
        {
            return false;
        }

        if (a == 127)
        {
            return false;
        }

        if (a == 169 && b == 254)
        {
            return false;
        }

        if (a == 172 && b is >= 16 and <= 31)
        {
            return false;
        }

        if (a == 192 && b == 168)
        {
            return false;
        }

        if (a == 192 && b == 0 && c is 0 or 2)
        {
            return false;
        }

        if (a == 198 && b is 18 or 19)
        {
            return false;
        }

        if (a == 198 && b == 51 && c == 100)
        {
            return false;
        }

        if (a == 203 && b == 0 && c == 113)
        {
            return false;
        }

        return a < 224;
    }

    private static bool IsSafePublicIPv6(IPAddress address)
    {
        if (address.Equals(IPAddress.IPv6Any) || address.Equals(IPAddress.IPv6Loopback))
        {
            return false;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            return IsSafePublicIPv4(address.MapToIPv4());
        }

        Span<byte> bytes = stackalloc byte[16];
        if (!address.TryWriteBytes(bytes, out var written) || written != 16)
        {
            return false;
        }

        if (IsIPv4Compatible(bytes))
        {
            return false;
        }

        if (bytes[0] == 0xFF)
        {
            return false;
        }

        if (bytes[0] == 0xFE && (bytes[1] & 0xC0) == 0x80)
        {
            return false;
        }

        if (bytes[0] == 0xFE && (bytes[1] & 0xC0) == 0xC0)
        {
            return false;
        }

        if ((bytes[0] & 0xFE) == 0xFC)
        {
            return false;
        }

        if (bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x0D && bytes[3] == 0xB8)
        {
            return false;
        }

        if (bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x00 && bytes[3] == 0x00)
        {
            return false;
        }

        if (bytes[0] == 0x20 && bytes[1] == 0x02)
        {
            var embedded = new IPAddress(new byte[] { bytes[2], bytes[3], bytes[4], bytes[5] });
            return IsSafePublicIPv4(embedded);
        }

        if (bytes[0] == 0x00 && bytes[1] == 0x64 && bytes[2] == 0xFF && bytes[3] == 0x9B &&
            bytes[4] == 0 && bytes[5] == 0 && bytes[6] == 0 && bytes[7] == 0 &&
            bytes[8] == 0 && bytes[9] == 0 && bytes[10] == 0 && bytes[11] == 0)
        {
            var embedded = new IPAddress(new byte[] { bytes[12], bytes[13], bytes[14], bytes[15] });
            return IsSafePublicIPv4(embedded);
        }

        return true;
    }

    private static bool IsIPv4Compatible(ReadOnlySpan<byte> bytes)
    {
        for (var i = 0; i < 12; i++)
        {
            if (bytes[i] != 0)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsDisallowedHostName(string host)
    {
        var normalized = host.TrimEnd('.');
        if (normalized.Length == 0)
        {
            return true;
        }

        return normalized.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            normalized.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("localhost.localdomain", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("ip6-localhost", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("ip6-loopback", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsAuthorityCredentials(string url)
    {
        var schemeIndex = url.IndexOf("://", StringComparison.Ordinal);
        if (schemeIndex < 0)
        {
            return false;
        }

        var authorityStart = schemeIndex + 3;
        var authorityEnd = url.IndexOfAny(['/', '?', '#'], authorityStart);
        var authority = authorityEnd < 0
            ? url[authorityStart..]
            : url[authorityStart..authorityEnd];
        return authority.Contains('@');
    }

    private static string GetHostForAddress(Uri uri)
    {
        return uri.HostNameType == UriHostNameType.IPv6 ? uri.DnsSafeHost : uri.Host;
    }

    private static Task<IPAddress[]> ResolveDnsAsync(string host, CancellationToken cancellationToken)
    {
        return Dns.GetHostAddressesAsync(host, cancellationToken);
    }
}
