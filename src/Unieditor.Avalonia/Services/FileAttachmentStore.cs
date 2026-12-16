using Unieditor.Core.Files;

namespace Unieditor.Avalonia.Services;

/// <summary>
/// Persists uploaded attachments and resolves stored locators back to safe local paths.
/// Implementations copy content into their storage root and return metadata pointing at the
/// stored copy, never at the user's original file.
/// </summary>
public interface IFileAttachmentStore
{
    string RootDirectory { get; }

    Task<StoredFileAttachment> SaveAsync(
        Stream content,
        string fileName,
        string? mimeType = null,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);

    Task<StoredFileAttachment> SaveFileAsync(
        string sourcePath,
        string? fileName = null,
        string? mimeType = null,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolves a stored file URL or absolute path to a local path inside the store root.
    /// Returns null for remote URLs, relative paths, malformed values and paths that escape
    /// the root through traversal or symlinks in the textual path. The file does not need to
    /// exist yet; callers decide how to present a missing stored file.
    /// </summary>
    string? TryResolveLocalPath(string? url);
}

/// <summary>
/// Default attachment store. Files are copied to
/// <c>%LOCALAPPDATA%/Unieditor/attachments/&lt;guid&gt;-&lt;sanitized-name&gt;</c> (falling back
/// to the temporary directory), written through a temporary file and moved into place only
/// after the full content has been flushed so cancelled or failed uploads leave no partial
/// files behind. Input streams remain owned by the caller; SaveFileAsync opens and disposes
/// its own source stream.
/// </summary>
public sealed class FileAttachmentStore : IFileAttachmentStore
{
    public const string AttachmentsFolderName = "attachments";

    public static FileAttachmentStore Default { get; } = new();

    public FileAttachmentStore(string? rootDirectory = null)
    {
        var configured = string.IsNullOrWhiteSpace(rootDirectory)
            ? GetDefaultRootDirectory()
            : rootDirectory;
        RootDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(configured));
    }

    public string RootDirectory { get; }

    public static string GetDefaultRootDirectory()
    {
        var baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            baseDirectory = Path.GetTempPath();
        }

        return Path.Combine(baseDirectory, "Unieditor", AttachmentsFolderName);
    }

    public async Task<StoredFileAttachment> SaveAsync(
        Stream content,
        string fileName,
        string? mimeType = null,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        cancellationToken.ThrowIfCancellationRequested();

        var safeName = FileAttachmentClassifier.SanitizeFileName(fileName);
        var normalizedMime = FileAttachmentClassifier.NormalizeMimeType(mimeType, safeName);
        var mediaKind = FileAttachmentClassifier.Classify(safeName, normalizedMime);

        Directory.CreateDirectory(RootDirectory);
        var storedName = Guid.NewGuid().ToString("N") + "-" + safeName;
        var destinationPath = Path.Combine(RootDirectory, storedName);
        var temporaryPath = destinationPath + ".part";
        long totalRead = 0;
        long? expectedLength = content.CanSeek && content.Length >= content.Position
            ? content.Length - content.Position
            : null;

        try
        {
            await using (var output = new FileStream(
                             temporaryPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 81920,
                             FileOptions.Asynchronous))
            {
                var buffer = new byte[81920];
                progress?.Report(0d);
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var read = await content.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
                    if (read == 0)
                    {
                        break;
                    }

                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    totalRead += read;
                    if (progress is not null && expectedLength is > 0)
                    {
                        progress.Report(Math.Clamp((double)totalRead / expectedLength.Value, 0d, 1d));
                    }
                }

                await output.FlushAsync(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, destinationPath);
            progress?.Report(1d);

            return new StoredFileAttachment(
                new Uri(destinationPath).AbsoluteUri,
                safeName,
                totalRead,
                normalizedMime,
                mediaKind);
        }
        catch
        {
            TryDeleteFile(temporaryPath);
            TryDeleteFile(destinationPath);
            throw;
        }
    }

    public async Task<StoredFileAttachment> SaveFileAsync(
        string sourcePath,
        string? fileName = null,
        string? mimeType = null,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        cancellationToken.ThrowIfCancellationRequested();
        var fullSourcePath = Path.GetFullPath(sourcePath);
        var effectiveName = string.IsNullOrWhiteSpace(fileName)
            ? Path.GetFileName(fullSourcePath)
            : fileName;
        await using var source = new FileStream(
            fullSourcePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        return await SaveAsync(source, effectiveName, mimeType, progress, cancellationToken);
    }

    public string? TryResolveLocalPath(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        var trimmed = url.Trim();
        string path;
        if (trimmed.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        {
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var fileUri) || !fileUri.IsFile)
            {
                return null;
            }

            try
            {
                path = fileUri.LocalPath;
            }
            catch (UriFormatException)
            {
                return null;
            }
        }
        else if (Uri.TryCreate(trimmed, UriKind.Absolute, out var absoluteUri))
        {
            if (!absoluteUri.IsFile)
            {
                return null;
            }

            path = absoluteUri.LocalPath;
        }
        else if (Path.IsPathFullyQualified(trimmed))
        {
            path = trimmed;
        }
        else
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }

        return IsWithinRoot(fullPath) ? fullPath : null;
    }

    private bool IsWithinRoot(string fullPath)
    {
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        var rootWithSeparator = Path.EndsInDirectorySeparator(RootDirectory)
            ? RootDirectory
            : RootDirectory + Path.DirectorySeparatorChar;
        return fullPath.Length > rootWithSeparator.Length &&
            fullPath.StartsWith(rootWithSeparator, comparison);
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best effort cleanup after a failed or cancelled save.
        }
    }
}
