using Unieditor.Core.Commands;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels;

public partial class EditorViewModel
{
    /// <summary>
    /// Inserts a bookmark, video or pdf link card at the current caret block using the
    /// supplied metadata. The block type must be one of the link card types and the URL must
    /// be a non-empty absolute http or https URI; other inputs return false without touching
    /// the document. Non-empty metadata fields are stored as block attributes, and selection
    /// follows the core non-text insertion behavior by moving to the following paragraph.
    /// </summary>
    public bool InsertLinkCard(string blockType, LinkCardData data)
    {
        if (!IsEditable || !IsSelectionContentEditable || data is null || !IsLinkCardType(blockType))
        {
            return false;
        }

        if (!TryNormalizeHttpUrl(data.Url, out var url))
        {
            return false;
        }

        var attributes = BuildLinkCardAttributes(data, url);
        return BlockCommands.InsertBlockAtSelection(State, blockType, attributes).HasValue;
    }

    /// <summary>
    /// Updates the metadata of the link card at <paramref name="path"/>. The node must be a
    /// bookmark, video or pdf block and the supplied URL must be a valid absolute http or
    /// https URI. Non-empty metadata fields replace the matching attributes while blank or
    /// null optional fields remove them, so callers can clear values such as the thumbnail.
    /// The node id, delta and children are preserved and the update is recorded as a single
    /// structural history step; returns false when the editor is read-only, the path is not
    /// a link card, the URL is invalid or the attributes are unchanged.
    /// </summary>
    public bool UpdateLinkCard(NodePath path, LinkCardData data)
    {
        if (!IsEditable || data is null)
        {
            return false;
        }

        if (path.IsRoot ||
            !IsContentEditable(path) ||
            !State.Document.TryGetNode(path, out var node) ||
            node is null ||
            !IsLinkCardType(node.Type))
        {
            return false;
        }

        if (!TryNormalizeHttpUrl(data.Url, out var url))
        {
            return false;
        }

        var patch = BuildLinkCardPatch(data, url);
        return BlockCommands.SetBlockAttributes(State, path, patch);
    }

    internal static bool IsLinkCardType(string? blockType)
    {
        return string.Equals(blockType, BlockTypes.Bookmark, StringComparison.Ordinal) ||
            string.Equals(blockType, BlockTypes.Video, StringComparison.Ordinal) ||
            string.Equals(blockType, BlockTypes.Pdf, StringComparison.Ordinal);
    }

    internal static bool TryNormalizeHttpUrl(string? rawUrl, out string normalizedUrl)
    {
        normalizedUrl = string.Empty;
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return false;
        }

        var trimmed = rawUrl.Trim();
        try
        {
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
            {
                return false;
            }

            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }
        catch (UriFormatException)
        {
            return false;
        }

        normalizedUrl = trimmed;
        return true;
    }

    private static Attributes BuildLinkCardAttributes(LinkCardData data, string normalizedUrl)
    {
        var attributes = Attributes.Empty.Set(AttributeKeys.Url, normalizedUrl);
        attributes = SetAttributeIfPresent(attributes, AttributeKeys.Title, data.Title);
        attributes = SetAttributeIfPresent(attributes, AttributeKeys.Description, data.Description);
        attributes = SetAttributeIfPresent(attributes, AttributeKeys.SiteName, data.SiteName);
        attributes = SetAttributeIfPresent(attributes, AttributeKeys.ThumbnailUrl, data.ThumbnailUrl);
        attributes = SetAttributeIfPresent(attributes, AttributeKeys.Provider, data.Provider);
        attributes = SetAttributeIfPresent(attributes, AttributeKeys.FileName, data.FileName);
        return attributes;
    }

    private static Attributes SetAttributeIfPresent(Attributes attributes, string key, string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? attributes
            : attributes.Set(key, value.Trim());
    }

    private static Attributes BuildLinkCardPatch(LinkCardData data, string normalizedUrl)
    {
        var entries = new KeyValuePair<string, AttributeValue?>[]
        {
            new(AttributeKeys.Url, AttributeValue.From(normalizedUrl)),
            PatchEntry(AttributeKeys.Title, data.Title),
            PatchEntry(AttributeKeys.Description, data.Description),
            PatchEntry(AttributeKeys.SiteName, data.SiteName),
            PatchEntry(AttributeKeys.ThumbnailUrl, data.ThumbnailUrl),
            PatchEntry(AttributeKeys.Provider, data.Provider),
            PatchEntry(AttributeKeys.FileName, data.FileName),
        };
        return Attributes.From(entries, includeNulls: true);
    }

    private static KeyValuePair<string, AttributeValue?> PatchEntry(string key, string? value)
    {
        AttributeValue? node = string.IsNullOrWhiteSpace(value) ? null : AttributeValue.From(value.Trim());
        return new KeyValuePair<string, AttributeValue?>(key, node);
    }
}
