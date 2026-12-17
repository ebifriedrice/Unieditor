namespace Unieditor.Core.Documents;

/// <summary>
/// Block type identifiers used by the document model. Built-in blocks share semantic type
/// names; custom blocks can use any non-empty string and remain generic tree nodes.
/// </summary>
public static class BlockTypes
{
    public const string Page = "page";
    public const string Paragraph = "paragraph";
    public const string Heading = "heading";
    public const string TodoList = "todo_list";
    public const string BulletedList = "bulleted_list";
    public const string NumberedList = "numbered_list";
    public const string Quote = "quote";
    public const string Divider = "divider";
    public const string Image = "image";
    public const string File = "file";
    public const string Table = "table";
    public const string TableCell = "table/cell";
    public const string Code = "code";
    public const string Math = "math";
    public const string Callout = "callout";
    public const string ColumnList = "column_list";
    public const string Column = "column";
    public const string Bookmark = "bookmark";
    public const string Video = "video";
    public const string Pdf = "pdf";
}
