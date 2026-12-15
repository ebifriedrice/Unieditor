namespace Unieditor.Core.Blocks;

/// <summary>
/// Describes how pressing Enter behaves inside a block of a given type.
/// </summary>
public enum EnterMode
{
    /// <summary>
    /// Splits the block's text at the caret into two blocks.
    /// </summary>
    SplitTextBlock,

    /// <summary>
    /// Inserts a soft line break inside the block instead of splitting it.
    /// </summary>
    SoftLineBreak,

    /// <summary>
    /// Inserts a new paragraph block after the current block.
    /// </summary>
    InsertParagraphAfter,
}

/// <summary>
/// Immutable metadata describing a block type's editing capabilities. Commands consult
/// definitions from a <see cref="BlockRegistry"/> instead of hard-coding behavior per type,
/// so extensions can add text blocks, containers or atomic leaf blocks without modifying the
/// command implementations.
/// </summary>
public sealed record BlockDefinition
{
    public required string Type { get; init; }

    public bool IsTextBlock { get; init; }

    public bool AllowsChildren { get; init; }

    public bool IsIndentable { get; init; }

    public bool IsListLike { get; init; }

    public bool IsChecklist { get; init; }

    public EnterMode EnterMode { get; init; } = EnterMode.InsertParagraphAfter;

    /// <summary>
    /// Type of the right-hand block produced by splitting this block. When null the split
    /// keeps the same type as the left-hand block.
    /// </summary>
    public string? ContinuationType { get; init; }

    /// <summary>
    /// Type used when Enter is pressed on an empty top-level list-like block. When null the
    /// empty block is converted to a paragraph.
    /// </summary>
    public string? EmptyEnterFallbackType { get; init; }

    public bool IsVoid { get; init; }

    public bool IsContainer { get; init; }
}
