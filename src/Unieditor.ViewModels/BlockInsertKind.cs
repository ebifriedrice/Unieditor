namespace Unieditor.ViewModels;

/// <summary>
/// Logical block kinds offered by insertion menus (plus menu, slash menu and block action
/// menus) before they are translated into Core block type strings and attributes.
/// </summary>
public enum BlockInsertKind
{
    Paragraph,
    Heading1,
    Heading2,
    Heading3,
    BulletedList,
    NumberedList,
    TodoList,
    Quote,
    Callout,
    Divider,
    CodeBlock,
    MathBlock,
    Columns2,
    Columns3,
    Table,
    Image,
    File,
}
