using System.Text.Json.Nodes;
using Unieditor.Core.Documents;

namespace Unieditor.Core.Files;

/// <summary>
/// Converts between <see cref="StoredFileAttachment"/> metadata and block attributes. File
/// blocks persist only document-level metadata (<c>url</c>, <c>file_name</c>,
/// <c>file_size</c>, <c>mime_type</c>, <c>media_kind</c>) and never embed bytes. Reading is
/// tolerant: missing size/mime fields default cleanly and a missing or unknown media-kind
/// hint is recomputed from the file name, MIME type and URL.
/// </summary>
public static class FileAttachmentAttributes
{
    public static Attributes CreatePatch(StoredFileAttachment attachment)
    {
        ArgumentNullException.ThrowIfNull(attachment);
        var attributes = Attributes.Empty
            .Set(AttributeKeys.Url, JsonValue.Create(attachment.Url ?? string.Empty))
            .Set(AttributeKeys.FileName, JsonValue.Create(attachment.FileName ?? string.Empty))
            .Set(AttributeKeys.FileSize, JsonValue.Create(Math.Max(0, attachment.FileSize)))
            .Set(AttributeKeys.MimeType, JsonValue.Create(attachment.MimeType ?? string.Empty))
            .Set(AttributeKeys.MediaKind, JsonValue.Create(attachment.MediaKind.ToAttributeValue()));
        return attributes;
    }

    /// <summary>
    /// Builds a patch whose null entries remove every attachment attribute when merged with
    /// <c>SetBlockAttributes</c>, turning the block back into its empty upload-card state.
    /// </summary>
    public static Attributes CreateRemovalPatch()
    {
        return Attributes.From(
            new KeyValuePair<string, JsonNode?>[]
            {
                new(AttributeKeys.Url, null),
                new(AttributeKeys.FileName, null),
                new(AttributeKeys.FileSize, null),
                new(AttributeKeys.MimeType, null),
                new(AttributeKeys.MediaKind, null),
            },
            includeNulls: true);
    }

    public static StoredFileAttachment? Read(Attributes? attributes)
    {
        if (attributes is null)
        {
            return null;
        }

        var url = attributes.GetString(AttributeKeys.Url);
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        var fileName = attributes.GetString(AttributeKeys.FileName) ?? string.Empty;
        var fileSize = attributes.GetLong(AttributeKeys.FileSize, 0);
        var mimeType = attributes.GetString(AttributeKeys.MimeType) ?? string.Empty;
        if (!FileMediaKindExtensions.TryParseAttribute(
                attributes.GetString(AttributeKeys.MediaKind),
                out var mediaKind))
        {
            mediaKind = FileAttachmentClassifier.Classify(fileName, mimeType, url);
        }

        return new StoredFileAttachment(url, fileName, Math.Max(0, fileSize), mimeType, mediaKind);
    }
}
