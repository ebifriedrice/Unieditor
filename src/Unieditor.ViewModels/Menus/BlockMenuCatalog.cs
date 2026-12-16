namespace Unieditor.ViewModels.Menus;

/// <summary>
/// Ordered metadata catalogs for the block insert menu and the block action turn-into
/// submenu. Items are created once and shared by both catalogs so a block kind presents the
/// same title, description, icon, group and keywords no matter where it is offered.
/// </summary>
public static class BlockMenuCatalog
{
    public const string BasicBlocksGroup = "Basic blocks";
    public const string MediaAndLayoutGroup = "Media & layout";

    private static readonly BlockMenuItem TextItem = new(
        "text",
        BlockInsertKind.Paragraph,
        "Text",
        "Just start writing with plain text.",
        "text",
        BasicBlocksGroup,
        ["text", "paragraph", "plain", "body", "p"]);

    private static readonly BlockMenuItem Heading1Item = CreateHeading(1, "Big section heading.", "#");
    private static readonly BlockMenuItem Heading2Item = CreateHeading(2, "Medium section heading.", "##");
    private static readonly BlockMenuItem Heading3Item = CreateHeading(3, "Small section heading.", "###");

    private static readonly BlockMenuItem BulletedListItem = new(
        "bulleted-list",
        BlockInsertKind.BulletedList,
        "Bulleted list",
        "Create a simple bulleted list.",
        "bulleted",
        BasicBlocksGroup,
        ["bullet", "list", "unordered", "ul", "-"],
        "-");

    private static readonly BlockMenuItem NumberedListItem = new(
        "numbered-list",
        BlockInsertKind.NumberedList,
        "Numbered list",
        "Create a list with numbering.",
        "numbered",
        BasicBlocksGroup,
        ["numbered", "ordered", "ol", "1."],
        "1.");

    private static readonly BlockMenuItem TodoListItem = new(
        "todo-list",
        BlockInsertKind.TodoList,
        "To-do list",
        "Track tasks with a to-do list.",
        "todo",
        BasicBlocksGroup,
        ["todo", "checkbox", "task", "check", "[]"],
        "[]");

    private static readonly BlockMenuItem QuoteItem = new(
        "quote",
        BlockInsertKind.Quote,
        "Quote",
        "Capture a quote.",
        "quote",
        BasicBlocksGroup,
        ["quote", "blockquote", "\""],
        "\"");

    private static readonly BlockMenuItem DividerItem = new(
        "divider",
        BlockInsertKind.Divider,
        "Divider",
        "Visually divide blocks.",
        "divider",
        BasicBlocksGroup,
        ["divider", "hr", "line", "---"],
        "---");

    private static readonly BlockMenuItem TableItem = new(
        "table",
        BlockInsertKind.Table,
        "Table",
        "Create a simple table.",
        "table",
        BasicBlocksGroup,
        ["table", "grid", "spreadsheet"]);

    private static readonly BlockMenuItem CalloutItem = new(
        "callout",
        BlockInsertKind.Callout,
        "Callout",
        "Make writing stand out.",
        "callout",
        MediaAndLayoutGroup,
        ["callout", "note", "tip"]);

    private static readonly BlockMenuItem CodeBlockItem = new(
        "code-block",
        BlockInsertKind.CodeBlock,
        "Code block",
        "Capture a code snippet.",
        "code",
        MediaAndLayoutGroup,
        ["code", "snippet", "monospace"]);

    private static readonly BlockMenuItem MathBlockItem = new(
        "math-block",
        BlockInsertKind.MathBlock,
        "Math block",
        "Insert a LaTeX equation.",
        "math",
        MediaAndLayoutGroup,
        ["math", "equation", "latex", "tex", "formula"]);

    private static readonly BlockMenuItem Columns2Item = new(
        "columns-2",
        BlockInsertKind.Columns2,
        "2 columns",
        "Create a 2-column layout.",
        "columns2",
        MediaAndLayoutGroup,
        ["columns", "column", "layout", "2 columns"]);

    private static readonly BlockMenuItem Columns3Item = new(
        "columns-3",
        BlockInsertKind.Columns3,
        "3 columns",
        "Create a 3-column layout.",
        "columns3",
        MediaAndLayoutGroup,
        ["columns", "column", "layout", "3 columns"]);

    private static readonly BlockMenuItem ImageItem = new(
        "image",
        BlockInsertKind.Image,
        "Image",
        "Add an image from your device.",
        "image",
        MediaAndLayoutGroup,
        ["image", "photo", "picture", "gif", "upload"]);

    private static readonly BlockMenuItem FileItem = new(
        "file",
        BlockInsertKind.File,
        "File",
        "Upload any file.",
        "file",
        MediaAndLayoutGroup,
        ["file", "attachment", "upload", "pdf", "video", "document"]);

    private static readonly IReadOnlyList<BlockMenuItem> DefaultItems = Array.AsReadOnly(
    [
        TextItem,
        Heading1Item,
        Heading2Item,
        Heading3Item,
        BulletedListItem,
        NumberedListItem,
        TodoListItem,
        QuoteItem,
        DividerItem,
        TableItem,
        CalloutItem,
        CodeBlockItem,
        MathBlockItem,
        Columns2Item,
        Columns3Item,
        ImageItem,
        FileItem,
    ]);

    private static readonly IReadOnlyList<BlockMenuItem> TurnIntoItems = Array.AsReadOnly(
    [
        TextItem,
        Heading1Item,
        Heading2Item,
        Heading3Item,
        BulletedListItem,
        NumberedListItem,
        TodoListItem,
        QuoteItem,
        CalloutItem,
        CodeBlockItem,
    ]);

    /// <summary>
    /// Returns the complete ordered insert catalog: basic text, heading, list, quote and
    /// divider blocks first, followed by media and layout blocks.
    /// </summary>
    public static IReadOnlyList<BlockMenuItem> CreateDefault()
    {
        return DefaultItems;
    }

    /// <summary>
    /// Returns the ordered conversion catalog for turning an existing block into another text
    /// block, reusing the same metadata instances as <see cref="CreateDefault"/>.
    /// </summary>
    public static IReadOnlyList<BlockMenuItem> CreateTurnInto()
    {
        return TurnIntoItems;
    }

    private static BlockMenuItem CreateHeading(int level, string description, string shortcutHint)
    {
        IReadOnlyList<string> keywords = level switch
        {
            1 => ["h1", "heading", "title", "#"],
            2 => ["h2", "heading", "##"],
            _ => ["h3", "heading", "###"],
        };
        return new BlockMenuItem(
            $"heading-{level}",
            level switch
            {
                1 => BlockInsertKind.Heading1,
                2 => BlockInsertKind.Heading2,
                _ => BlockInsertKind.Heading3,
            },
            $"Heading {level}",
            description,
            $"heading{level}",
            BasicBlocksGroup,
            keywords,
            shortcutHint);
    }
}
