namespace Unieditor.Core.Code;

/// <summary>
/// Semantic category of a highlighted source span. <see cref="Plain"/> covers whitespace,
/// identifiers without special meaning and any text the active lexer leaves unstyled.
/// </summary>
public enum SyntaxTokenKind
{
    Plain = 0,
    Keyword,
    Type,
    String,
    Number,
    Comment,
    Function,
    Property,
    Operator,
    Punctuation,
    Tag,
    Attribute,
    Constant,
}

/// <summary>
/// A highlighted span in UTF-16 code units relative to the start of the tokenized source.
/// Tokens returned by <see cref="SyntaxHighlighter.Tokenize"/> are contiguous, non-overlapping
/// and exactly cover the source text in order.
/// </summary>
public readonly record struct SyntaxToken(int Start, int Length, SyntaxTokenKind Kind)
{
    public int End => Start + Length;
}
