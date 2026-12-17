namespace Unieditor.Core.Documents;

/// <summary>
/// Well-known attribute keys carried by document nodes and text runs.
/// </summary>
public static class AttributeKeys
{
    public const string Delta = "delta";
    public const string Level = "level";
    public const string Checked = "checked";
    public const string Align = "align";
    public const string ColumnWidth = "width";
    public const string ColsLen = "colsLen";
    public const string RowsLen = "rowsLen";
    public const string RowPosition = "rowPosition";
    public const string ColPosition = "colPosition";
    public const string ColumnWidths = "columnWidths";
    public const string ColDefaultWidth = "colDefaultWidth";
    public const string RowDefaultHeight = "rowDefaultHeight";
    public const string ColMinimumWidth = "colMinimumWidth";
    public const string HeaderRow = "headerRow";
    public const string HeaderColumn = "headerColumn";
    public const string TextDirection = "textDirection";
    public const string BgColor = "bgColor";
    public const string Language = "language";
    public const string Latex = "latex";
    public const string Icon = "icon";
    public const string BackgroundColor = "bg_color";
    public const string Url = "url";
    public const string Title = "title";
    public const string Description = "description";
    public const string SiteName = "site_name";
    public const string ThumbnailUrl = "thumbnail_url";
    public const string Provider = "provider";
    public const string FileName = "file_name";
    public const string FileSize = "file_size";
    public const string MimeType = "mime_type";
    public const string MediaKind = "media_kind";
    public const string PageTitle = Title;
    public const string PageIcon = Icon;
    public const string PageCover = "cover";
    public const string FullWidth = "full_width";
    public const string PageFullWidth = FullWidth;
    public const string ContentEditable = "contenteditable";
}
