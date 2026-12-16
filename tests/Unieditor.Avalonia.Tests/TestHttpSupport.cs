using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Unieditor.Avalonia.Tests;

internal sealed record RecordedRequest(
    Uri? Uri,
    string? UserAgent,
    string? Accept,
    bool HasCookie,
    bool HasAuthorization);

internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

    public FakeHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
    {
        _handler = handler;
    }

    public FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        : this((request, _) => Task.FromResult(handler(request)))
    {
    }

    public int RequestCount { get; private set; }

    public List<RecordedRequest> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        RequestCount++;
        var headers = request.Headers;
        Requests.Add(new RecordedRequest(
            request.RequestUri,
            headers.UserAgent.ToString(),
            headers.Accept.ToString(),
            headers.TryGetValues("Cookie", out var cookies) && cookies.Any(),
            headers.Authorization is not null));
        return await _handler(request, cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class NonSeekableReadStream : Stream
{
    private readonly byte[] _data;
    private int _position;

    public NonSeekableReadStream(byte[] data)
    {
        _data = data;
    }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        var remaining = _data.Length - _position;
        if (remaining <= 0)
        {
            return 0;
        }

        var take = Math.Min(count, remaining);
        Array.Copy(_data, _position, buffer, offset, take);
        _position += take;
        return take;
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}

internal static class TestHttpResponses
{
    public static HttpResponseMessage Html(string html, string contentType = "text/html; charset=utf-8")
    {
        return Bytes(Encoding.UTF8.GetBytes(html), contentType);
    }

    public static HttpResponseMessage Redirect(string location, HttpStatusCode status = HttpStatusCode.Found)
    {
        var response = new HttpResponseMessage(status);
        response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
        return response;
    }

    public static HttpResponseMessage Bytes(
        byte[] data,
        string contentType,
        bool includeContentLength = true)
    {
        HttpContent content;
        if (includeContentLength)
        {
            content = new ByteArrayContent(data);
        }
        else
        {
            content = new StreamContent(new NonSeekableReadStream(data));
        }

        content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = content,
        };
    }

    public static HttpResponseMessage Status(HttpStatusCode statusCode)
    {
        return new HttpResponseMessage(statusCode);
    }
}
