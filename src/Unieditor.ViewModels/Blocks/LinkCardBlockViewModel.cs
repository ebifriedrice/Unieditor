using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for bookmark, video and pdf link card blocks. Raw metadata mirrors the node's
/// attributes and is refreshed on reconciliation. Display properties fill gaps safely:
/// <see cref="DisplayTitle"/> falls back from title to file name to domain or raw url,
/// <see cref="DisplaySiteName"/> falls back to the domain without a leading www, and malformed
/// or missing urls never throw and simply produce empty derived text.
/// </summary>
public sealed partial class LinkCardBlockViewModel : BlockViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBookmark))]
    [NotifyPropertyChangedFor(nameof(IsVideo))]
    [NotifyPropertyChangedFor(nameof(IsPdf))]
    private string _kind = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayTitle))]
    [NotifyPropertyChangedFor(nameof(DisplaySiteName))]
    [NotifyPropertyChangedFor(nameof(DisplayDomain))]
    private string _url = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayTitle))]
    private string _title = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDescription))]
    private string _description = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplaySiteName))]
    private string _siteName = string.Empty;

    [ObservableProperty]
    private string _thumbnailUrl = string.Empty;

    [ObservableProperty]
    private string _provider = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayTitle))]
    private string _fileName = string.Empty;

    public LinkCardBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
        RefreshFromNode(node);
    }

    public string DisplayTitle
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Title))
            {
                return Title;
            }

            if (!string.IsNullOrWhiteSpace(FileName))
            {
                return FileName;
            }

            var domain = DisplayDomain;
            if (!string.IsNullOrWhiteSpace(domain))
            {
                return domain;
            }

            return string.IsNullOrWhiteSpace(Url) ? string.Empty : Url;
        }
    }

    public string DisplaySiteName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(SiteName))
            {
                return SiteName;
            }

            return DisplayDomain;
        }
    }

    public string DisplayDomain => ExtractDomain(Url);

    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);

    public bool IsBookmark => string.Equals(Kind, BlockTypes.Bookmark, StringComparison.Ordinal);

    public bool IsVideo => string.Equals(Kind, BlockTypes.Video, StringComparison.Ordinal);

    public bool IsPdf => string.Equals(Kind, BlockTypes.Pdf, StringComparison.Ordinal);

    protected override void OnNodeUpdated(Node node)
    {
        base.OnNodeUpdated(node);
        RefreshFromNode(node);
    }

    private void RefreshFromNode(Node node)
    {
        Kind = node.Type;
        Url = ReadString(node, AttributeKeys.Url);
        Title = ReadString(node, AttributeKeys.Title);
        Description = ReadString(node, AttributeKeys.Description);
        SiteName = ReadString(node, AttributeKeys.SiteName);
        ThumbnailUrl = ReadString(node, AttributeKeys.ThumbnailUrl);
        Provider = ReadString(node, AttributeKeys.Provider);
        FileName = ReadString(node, AttributeKeys.FileName);
    }

    private static string ReadString(Node node, string key)
    {
        return node.Attributes.GetString(key) ?? string.Empty;
    }

    private static string ExtractDomain(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return string.Empty;
        }

        try
        {
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
            {
                return string.Empty;
            }

            var host = uri.Host;
            if (string.IsNullOrWhiteSpace(host))
            {
                return string.Empty;
            }

            return host.StartsWith("www.", StringComparison.OrdinalIgnoreCase)
                ? host[4..]
                : host;
        }
        catch (UriFormatException)
        {
            return string.Empty;
        }
    }
}
