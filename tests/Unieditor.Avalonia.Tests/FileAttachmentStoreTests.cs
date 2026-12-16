#pragma warning disable xUnit1051
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Unieditor.Avalonia.Services;
using Unieditor.Core.Files;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class FileAttachmentStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "unieditor-store-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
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

    private FileAttachmentStore CreateStore()
    {
        return new FileAttachmentStore(_root);
    }

    [Fact]
    public async Task SaveAsyncCopiesContentSanitizesNameAndLeavesInputOpen()
    {
        var store = CreateStore();
        var bytes = TestFixtures.BytesOf("preview.png");
        using var input = new MemoryStream(bytes);

        var attachment = await store.SaveAsync(input, "../evil?.png", null);

        Assert.True(input.CanRead);
        Assert.Equal("evil_.png", attachment.FileName);
        Assert.Equal(bytes.Length, attachment.FileSize);
        Assert.Equal("image/png", attachment.MimeType);
        Assert.Equal(FileMediaKind.Image, attachment.MediaKind);
        Assert.StartsWith("file:", attachment.Url);
        var localPath = store.TryResolveLocalPath(attachment.Url);
        Assert.NotNull(localPath);
        Assert.StartsWith(store.RootDirectory, localPath);
        Assert.EndsWith("-evil_.png", localPath);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(localPath!));
    }

    [Theory]
    [InlineData("preview.png", FileMediaKind.Image, "image/png")]
    [InlineData("anim.gif", FileMediaKind.Image, "image/gif")]
    [InlineData("anim.webp", FileMediaKind.Image, "image/webp")]
    [InlineData("clip.mp4", FileMediaKind.Video, "video/mp4")]
    [InlineData("doc.pdf", FileMediaKind.Pdf, "application/pdf")]
    [InlineData("notes.txt", FileMediaKind.Generic, "text/plain")]
    public async Task SaveAsyncClassifiesCommonMediaKinds(string fixture, FileMediaKind kind, string mime)
    {
        var store = CreateStore();
        var bytes = TestFixtures.BytesOf(fixture);
        using var input = new MemoryStream(bytes);

        var attachment = await store.SaveAsync(input, fixture, null);

        Assert.Equal(kind, attachment.MediaKind);
        Assert.Equal(mime, attachment.MimeType);
        Assert.Equal(fixture, attachment.FileName);
        Assert.Equal(bytes.Length, attachment.FileSize);
    }

    [Fact]
    public async Task SaveAsyncReportsProgressMonotonicallyToCompletion()
    {
        var store = CreateStore();
        var bytes = new byte[200_000];
        Random.Shared.NextBytes(bytes);
        using var input = new MemoryStream(bytes);
        var reports = new List<double>();
        var progress = new InlineProgress(reports.Add);

        var attachment = await store.SaveAsync(input, "large.bin", null, progress);

        Assert.Equal(bytes.Length, attachment.FileSize);
        Assert.NotEmpty(reports);
        Assert.Equal(0d, reports[0]);
        Assert.Equal(1d, reports[^1]);
        for (var i = 1; i < reports.Count; i++)
        {
            Assert.True(reports[i] >= reports[i - 1]);
        }

        Assert.Contains(reports, value => value is > 0d and < 1d);
    }

    [Fact]
    public async Task SaveAsyncWithAlreadyCanceledTokenCreatesNothing()
    {
        var store = CreateStore();
        var bytes = TestFixtures.BytesOf("notes.txt");
        using var input = new MemoryStream(bytes);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            store.SaveAsync(input, "notes.txt", null, null, cts.Token));

        Assert.False(Directory.Exists(_root));
    }

    [Fact]
    public async Task SaveAsyncCancelledMidCopyDeletesPartialFile()
    {
        var store = CreateStore();
        var bytes = new byte[300_000];
        UserCancelOnReadStream? source = null;
        using var cts = new CancellationTokenSource();
        using var stream = new UserCancelOnReadStream(bytes, cts);
        source = stream;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            store.SaveAsync(stream, "partial.bin", null, null, cts.Token));

        Assert.True(source.CanceledAfterFirstRead);
        Assert.Empty(Directory.GetFiles(store.RootDirectory));
    }

    [Fact]
    public async Task SaveFileAsyncCopiesDiskFileAndDisposesItsOwnStream()
    {
        var store = CreateStore();
        var fixturePath = TestFixtures.PathOf("doc.pdf");
        var expected = await File.ReadAllBytesAsync(fixturePath);
        var reports = new List<double>();

        var attachment = await store.SaveFileAsync(fixturePath, progress: new InlineProgress(reports.Add));

        Assert.Equal("doc.pdf", attachment.FileName);
        Assert.Equal(FileMediaKind.Pdf, attachment.MediaKind);
        Assert.Equal("application/pdf", attachment.MimeType);
        Assert.Equal(expected.Length, attachment.FileSize);
        Assert.Equal(1d, reports[^1]);
        var path = store.TryResolveLocalPath(attachment.Url);
        Assert.NotNull(path);
        Assert.Equal(expected, await File.ReadAllBytesAsync(path!));
    }

    [Fact]
    public async Task SaveFileAsyncHonorsExplicitNameAndMimeAndMissingSourceThrows()
    {
        var store = CreateStore();

        var attachment = await store.SaveFileAsync(
            TestFixtures.PathOf("preview.png"),
            "../renamed?.dat",
            "video/mp4");

        Assert.Equal("renamed_.dat", attachment.FileName);
        Assert.Equal("video/mp4", attachment.MimeType);
        Assert.Equal(FileMediaKind.Video, attachment.MediaKind);

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            store.SaveFileAsync(Path.Combine(_root, "missing.txt")));
    }

    [Fact]
    public async Task ConcurrentSavesReceiveUniqueNames()
    {
        var store = CreateStore();
        var tasks = Enumerable.Range(0, 8)
            .Select(i => store.SaveAsync(new MemoryStream(Encoding.UTF8.GetBytes("file " + i)), "same.txt"))
            .ToArray();

        var attachments = await Task.WhenAll(tasks);

        Assert.Equal(8, attachments.Select(item => item.Url).Distinct().Count());
        Assert.All(attachments, item => Assert.Equal("same.txt", item.FileName));
        Assert.Equal(8, Directory.GetFiles(Path.Combine(store.RootDirectory)).Length);
    }

    [Fact]
    public async Task TryResolveLocalPathAcceptsStoredPathsAndRejectsTraversalOrRemoteUrls()
    {
        var store = CreateStore();
        var attachment = await store.SaveAsync(new MemoryStream(new byte[] { 1, 2, 3 }), "with space.txt");
        var resolved = store.TryResolveLocalPath(attachment.Url);
        Assert.NotNull(resolved);

        Assert.Equal(resolved, store.TryResolveLocalPath(resolved!));
        Assert.Equal(resolved, store.TryResolveLocalPath(new Uri(resolved!).AbsoluteUri));

        var outside = Path.Combine(Path.GetTempPath(), "outside-" + Guid.NewGuid().ToString("N") + ".txt");
        Assert.Null(store.TryResolveLocalPath(outside));
        Assert.Null(store.TryResolveLocalPath(new Uri(outside).AbsoluteUri));
        Assert.Null(store.TryResolveLocalPath(Path.Combine(store.RootDirectory, "..", "escape.txt")));
        Assert.Null(store.TryResolveLocalPath("file:///etc/passwd"));
        Assert.Null(store.TryResolveLocalPath("relative/file.txt"));
        Assert.Null(store.TryResolveLocalPath("https://example.com/file.png"));
        Assert.Null(store.TryResolveLocalPath("content://media/external/file"));
        Assert.Null(store.TryResolveLocalPath(null));
        Assert.Null(store.TryResolveLocalPath("   "));
        Assert.Null(store.TryResolveLocalPath("file://%zz"));
    }

    [Fact]
    public async Task TryResolveLocalPathReturnsMissingStoredPathForMissingFileState()
    {
        var store = CreateStore();
        Directory.CreateDirectory(store.RootDirectory);
        var missing = Path.Combine(store.RootDirectory, "gone.png");

        Assert.Equal(Path.GetFullPath(missing), store.TryResolveLocalPath(new Uri(missing).AbsoluteUri));
        Assert.False(File.Exists(missing));
    }

    [Fact]
    public async Task ReaderOpensStoredFileAndReportsExistence()
    {
        var store = CreateStore();
        var attachment = await store.SaveAsync(new MemoryStream(TestFixtures.BytesOf("notes.txt")), "notes.txt");
        using var reader = new FileAttachmentReader(store);

        Assert.True(await reader.ExistsAsync(attachment.Url));
        await using (var stream = await reader.OpenAsync(attachment.Url))
        using (var memory = new MemoryStream())
        {
            await stream.CopyToAsync(memory);
            Assert.Equal(File.ReadAllBytes(TestFixtures.PathOf("notes.txt")), memory.ToArray());
        }

        var missingUrl = new Uri(Path.Combine(store.RootDirectory, "missing.txt")).AbsoluteUri;
        Assert.False(await reader.ExistsAsync(missingUrl));
        await Assert.ThrowsAsync<FileNotFoundException>(() => reader.OpenAsync(missingUrl));
        await Assert.ThrowsAsync<FileNotFoundException>(() => reader.OpenAsync("https://[bad"));
        await Assert.ThrowsAsync<FileNotFoundException>(() => reader.OpenAsync("relative.txt"));
        await Assert.ThrowsAsync<FileNotFoundException>(() => reader.OpenAsync(null));
        Assert.False(await reader.ExistsAsync("file:///etc/passwd"));
        Assert.False(await reader.ExistsAsync(""));
    }

    [Fact]
    public async Task ReaderFetchesRemoteUrlsWithHeadersAndDisposesResponseWithStream()
    {
        var payload = Encoding.UTF8.GetBytes("remote bytes");
        var disposedContent = false;
        var handler = new FakeHttpMessageHandler(request =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new TrackingHttpContent(payload, () => disposedContent = true),
            };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
            return response;
        });
        using var reader = new FileAttachmentReader(new FileAttachmentStore(_root), handler);

        Assert.True(await reader.ExistsAsync("https://files.example/a.txt"));
        await using (var stream = await reader.OpenAsync("https://files.example/a.txt"))
        {
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            Assert.Equal(payload, memory.ToArray());
        }

        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://files.example/a.txt", request.Uri!.AbsoluteUri);
        Assert.Contains(FileAttachmentReader.UserAgent, request.UserAgent);
        Assert.True(disposedContent);
    }

    [Fact]
    public async Task ReaderRejectsHttpErrorsAndHonorsCancellation()
    {
        var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        using var reader = new FileAttachmentReader(new FileAttachmentStore(_root), handler);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            reader.OpenAsync("https://files.example/missing.png"));

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            reader.OpenAsync("https://files.example/a.txt", cts.Token));
        Assert.False(await reader.ExistsAsync("mailto:someone@example.com"));
    }

    private sealed class InlineProgress : IProgress<double>
    {
        private readonly Action<double> _report;

        public InlineProgress(Action<double> report)
        {
            _report = report;
        }

        public void Report(double value) => _report(value);
    }

    private sealed class UserCancelOnReadStream : Stream
    {
        private readonly byte[] _data;
        private readonly CancellationTokenSource _cts;
        private int _position;

        public UserCancelOnReadStream(byte[] data, CancellationTokenSource cts)
        {
            _data = data;
            _cts = cts;
        }

        public bool CanceledAfterFirstRead { get; private set; }
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => _data.Length;

        public override long Position
        {
            get => _position;
            set => _position = (int)value;
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var take = Math.Min(count, Math.Min(8192, _data.Length - _position));
            if (take <= 0)
            {
                return 0;
            }

            Array.Copy(_data, _position, buffer, offset, take);
            _position += take;
            if (!CanceledAfterFirstRead)
            {
                CanceledAfterFirstRead = true;
                _cts.CancelAfter(TimeSpan.FromMilliseconds(1));
            }
            else
            {
                _cts.Cancel();
            }

            return take;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var array = buffer.ToArray();
            var read = Read(array, 0, array.Length);
            array.AsSpan(0, read).CopyTo(buffer.Span);
            return ValueTask.FromResult(read);
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class TrackingHttpContent : HttpContent
    {
        private readonly byte[] _payload;
        private readonly Action _onDispose;

        public TrackingHttpContent(byte[] payload, Action onDispose)
        {
            _payload = payload;
            _onDispose = onDispose;
        }

        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
        {
            return stream.WriteAsync(_payload, 0, _payload.Length);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = _payload.Length;
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _onDispose();
            }

            base.Dispose(disposing);
        }
    }
}
