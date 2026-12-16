using Unieditor.Avalonia.Services;
using Unieditor.Core.Documents;
using Unieditor.ViewModels;

namespace Unieditor.Demo;

/// <summary>
/// Identifies which link card block the demo's add-link form should insert.
/// </summary>
public enum LinkCardKind
{
    Bookmark,
    Video,
    Pdf,
}

/// <summary>
/// Outcome of preparing a link card from user input. When <see cref="Success"/> is true,
/// <see cref="Data"/> holds the metadata to pass to the editor and <see cref="StatusMessage"/>
/// is ready to show in the host status line. Failures carry a user-facing message in
/// <see cref="Error"/> and never throw into the UI.
/// </summary>
public sealed record LinkCardInsertionResult(
    bool Success,
    LinkCardData? Data,
    string StatusMessage,
    string? Error = null,
    bool IsFallback = false,
    bool IsCancelled = false)
{
    public static LinkCardInsertionResult Failed(string error)
    {
        return new LinkCardInsertionResult(false, null, error, Error: error);
    }
}

/// <summary>
/// Pure, UI-free preparation of link card metadata for the demo host. Inputs are validated
/// with the shared link metadata rules, fetched or offline metadata is mapped onto
/// <see cref="LinkCardData"/>, and the only network access is the supplied
/// <see cref="LinkMetadataService"/>. Validation failures, fetch failures and cancellation
/// all return a result instead of throwing into the caller.
/// </summary>
public static class LinkCardInsertion
{
    public const string InvalidUrlMessage = "Enter a valid absolute http or https URL.";

    public static string BlockTypeFor(LinkCardKind kind)
    {
        return kind switch
        {
            LinkCardKind.Bookmark => BlockTypes.Bookmark,
            LinkCardKind.Video => BlockTypes.Video,
            LinkCardKind.Pdf => BlockTypes.Pdf,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported link card kind."),
        };
    }

    public static async Task<LinkCardInsertionResult> CreateAsync(
        LinkMetadataService service,
        LinkCardKind kind,
        string? rawUrl,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(service);
        if (!Enum.IsDefined(kind))
        {
            return LinkCardInsertionResult.Failed("Unsupported link card kind.");
        }

        if (!LinkMetadataService.IsSafePublicUrl(rawUrl, out var uri))
        {
            return LinkCardInsertionResult.Failed(InvalidUrlMessage);
        }

        var url = rawUrl!.Trim();
        if (ct.IsCancellationRequested)
        {
            return Cancelled();
        }

        return kind switch
        {
            LinkCardKind.Bookmark => await CreateBookmarkAsync(service, url, uri, ct).ConfigureAwait(false),
            LinkCardKind.Video => CreateVideo(url),
            LinkCardKind.Pdf => CreatePdf(url),
            _ => LinkCardInsertionResult.Failed("Unsupported link card kind."),
        };
    }

    public static LinkCardData Map(LinkMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        return new LinkCardData(
            metadata.Url,
            Title: metadata.Title,
            Description: metadata.Description,
            SiteName: metadata.SiteName,
            ThumbnailUrl: metadata.ImageUrl,
            Provider: metadata.Provider,
            FileName: metadata.FileName);
    }

    public static string DeriveSiteName(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        var host = uri.Host.TrimEnd('.');
        if (host.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
        {
            host = host[4..];
        }

        return host.ToLowerInvariant();
    }

    private static async Task<LinkCardInsertionResult> CreateBookmarkAsync(
        LinkMetadataService service,
        string url,
        Uri uri,
        CancellationToken ct)
    {
        LinkMetadata? metadata;
        try
        {
            metadata = await service.FetchAsync(url, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return Cancelled();
        }
        catch (Exception)
        {
            metadata = null;
        }

        if (ct.IsCancellationRequested)
        {
            return Cancelled();
        }

        if (metadata is not null)
        {
            return new LinkCardInsertionResult(true, Map(metadata), "Inserted bookmark card.");
        }

        var fallback = new LinkCardData(
            url,
            Title: null,
            SiteName: DeriveSiteName(uri));
        return new LinkCardInsertionResult(
            true,
            fallback,
            "Could not fetch a preview for this link; inserted a bookmark card with its URL.",
            IsFallback: true);
    }

    private static LinkCardInsertionResult CreateVideo(string url)
    {
        if (!LinkMetadataService.TryBuildVideoMetadata(url, out var metadata))
        {
            return LinkCardInsertionResult.Failed("Enter a valid video URL.");
        }

        return new LinkCardInsertionResult(true, Map(metadata), "Inserted video card.");
    }

    private static LinkCardInsertionResult CreatePdf(string url)
    {
        var metadata = LinkMetadataService.BuildPdfMetadata(url);
        if (metadata is null)
        {
            return LinkCardInsertionResult.Failed("Enter a valid PDF URL.");
        }

        return new LinkCardInsertionResult(true, Map(metadata), "Inserted PDF card.");
    }

    private static LinkCardInsertionResult Cancelled()
    {
        return new LinkCardInsertionResult(false, null, "Link insertion was cancelled.", IsCancelled: true);
    }
}
