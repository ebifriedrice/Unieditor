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
        if (!IsEditable || data is null || !IsLinkCardType(blockType))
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
}
