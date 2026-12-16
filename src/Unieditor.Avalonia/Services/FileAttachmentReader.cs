using System.Net.Http.Headers;

namespace Unieditor.Avalonia.Services;

/// <summary>
/// Opens attachment streams for previews from stored local files or http/https URLs. Local
/// URLs must resolve inside the attachment store root, keeping document-supplied URLs from
/// reading arbitrary files. Callers own the returned stream and must dispose it.
/// </summary>
public interface IFileAttachmentReader
{
    string? TryResolveLocalPath(string? url);

    Task<Stream> OpenAsync(string? url, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(string? url, CancellationToken cancellationToken = default);
}

public sealed class FileAttachmentReader : IFileAttachmentReader, IDisposable
{
    public const string UserAgent = "Unieditor/1.0";

    private readonly IFileAttachmentStore _store;
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;

    public FileAttachmentReader(IFileAttachmentStore? store = null, HttpMessageHandler? handler = null)
    {
        _store = store ?? FileAttachmentStore.Default;
        if (handler is null)
        {
            _httpClient = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            _ownsHttpClient = true;
        }
        else
        {
            _httpClient = new HttpClient(handler, disposeHandler: false)
            {
                Timeout = Timeout.InfiniteTimeSpan,
            };
            _ownsHttpClient = false;
        }
    }

    public static FileAttachmentReader Default { get; } = new();

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    public string? TryResolveLocalPath(string? url)
    {
        return _store.TryResolveLocalPath(url);
    }

    public Task<bool> ExistsAsync(string? url, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return Task.FromResult(false);
        }

        var localPath = _store.TryResolveLocalPath(url);
        if (localPath is not null)
        {
            return Task.FromResult(File.Exists(localPath));
        }

        return Task.FromResult(TryParseRemoteUri(url, out _));
    }

    public async Task<Stream> OpenAsync(string? url, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new FileNotFoundException("Attachment URL is empty.");
        }

        var trimmed = url.Trim();
        var localPath = _store.TryResolveLocalPath(trimmed);
        if (localPath is not null)
        {
            if (!File.Exists(localPath))
            {
                throw new FileNotFoundException("Attachment file was not found.", localPath);
            }

            return new FileStream(
                localPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 81920,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
        }

        if (!TryParseRemoteUri(trimmed, out var remoteUri))
        {
            throw new FileNotFoundException("Attachment URL is not a readable local or http(s) resource.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, remoteUri);
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*"));
        var response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var status = (int)response.StatusCode;
            response.Dispose();
            throw new HttpRequestException($"Attachment request failed with status {status}.");
        }

        try
        {
            var inner = await response.Content
                .ReadAsStreamAsync(cancellationToken)
                .ConfigureAwait(false);
            return new HttpResponseOwnedStream(inner, response);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private static bool TryParseRemoteUri(string value, out Uri uri)
    {
        uri = null!;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var parsed))
        {
            return false;
        }

        if (!string.Equals(parsed.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        uri = parsed;
        return true;
    }

    private sealed class HttpResponseOwnedStream : Stream
    {
        private readonly Stream _inner;
        private HttpResponseMessage? _response;

        public HttpResponseOwnedStream(Stream inner, HttpResponseMessage response)
        {
            _inner = inner;
            _response = response;
        }

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => _inner.CanSeek;
        public override bool CanWrite => false;
        public override long Length => _inner.Length;

        public override long Position
        {
            get => _inner.Position;
            set => _inner.Position = value;
        }

        public override void Flush() => _inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);

        public override int Read(Span<byte> buffer) => _inner.Read(buffer);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            _inner.ReadAsync(buffer, cancellationToken);

        public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
                Interlocked.Exchange(ref _response, null)?.Dispose();
            }

            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            await _inner.DisposeAsync().ConfigureAwait(false);
            Interlocked.Exchange(ref _response, null)?.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
