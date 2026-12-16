using Avalonia.Platform.Storage;
using Unieditor.Core.Files;

namespace Unieditor.Avalonia.Services;

/// <summary>
/// A single file selected by the picker, dropped from the operating system or supplied by a
/// test. The source knows how to open a fresh readable stream each time it is imported, while
/// file-size and MIME hints improve progress and validation before any bytes are read.
/// </summary>
public sealed class FileImportSource
{
    private readonly Func<CancellationToken, Task<Stream>> _openReadAsync;

    public FileImportSource(
        string fileName,
        long fileSize,
        string? mimeType,
        string? localPath,
        Func<CancellationToken, Task<Stream>> openReadAsync)
    {
        ArgumentNullException.ThrowIfNull(openReadAsync);
        FileName = string.IsNullOrWhiteSpace(fileName) ? "file" : fileName;
        FileSize = Math.Max(0, fileSize);
        MimeType = string.IsNullOrWhiteSpace(mimeType) ? null : mimeType;
        LocalPath = string.IsNullOrWhiteSpace(localPath) ? null : localPath;
        _openReadAsync = openReadAsync;
    }

    public string FileName { get; }

    public long FileSize { get; }

    public string? MimeType { get; }

    public string? LocalPath { get; }

    public FileMediaKind MediaKind { get; set; }

    public Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return _openReadAsync(cancellationToken);
    }

    public static FileImportSource FromPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        var fileName = Path.GetFileName(fullPath);
        long size = 0;
        try
        {
            size = new FileInfo(fullPath).Length;
        }
        catch
        {
            // Missing files surface their real error when the stream is opened.
        }

        return new FileImportSource(
            fileName,
            size,
            null,
            fullPath,
            _ => Task.FromResult<Stream>(new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 81920,
                FileOptions.Asynchronous | FileOptions.SequentialScan)));
    }

    public static FileImportSource FromBytes(
        string fileName,
        byte[] content,
        string? mimeType = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        var copy = content.ToArray();
        return new FileImportSource(
            fileName,
            copy.Length,
            mimeType,
            null,
            _ => Task.FromResult<Stream>(new MemoryStream(copy, writable: false)));
    }

    public static async Task<FileImportSource?> FromStorageFileAsync(
        IStorageFile file,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        cancellationToken.ThrowIfCancellationRequested();
        long size = 0;
        try
        {
            var properties = await file.GetBasicPropertiesAsync().ConfigureAwait(false);
            if (properties.Size is ulong rawSize && rawSize <= long.MaxValue)
            {
                size = (long)rawSize;
            }
        }
        catch
        {
            // Size is a presentation hint; reading the stream still works without it.
        }

        var name = string.IsNullOrWhiteSpace(file.Name) ? "file" : file.Name;
        var localPath = file.TryGetLocalPath();
        return new FileImportSource(
            name,
            size,
            FileAttachmentClassifier.GetMimeTypeForFileName(name) is { Length: > 0 } inferred
                ? inferred
                : null,
            localPath,
            async _ => await file.OpenReadAsync().ConfigureAwait(false));
    }

    public static async Task<IReadOnlyList<FileImportSource>> FromStorageItemsAsync(
        IEnumerable<IStorageItem>? items,
        CancellationToken cancellationToken = default)
    {
        if (items is null)
        {
            return Array.Empty<FileImportSource>();
        }

        var sources = new List<FileImportSource>();
        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (item is not IStorageFile file)
            {
                continue;
            }

            try
            {
                var source = await FromStorageFileAsync(file, cancellationToken).ConfigureAwait(false);
                if (source is not null)
                {
                    sources.Add(source);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // Skip unreadable storage items rather than failing an entire drop.
            }
        }

        return sources;
    }
}
