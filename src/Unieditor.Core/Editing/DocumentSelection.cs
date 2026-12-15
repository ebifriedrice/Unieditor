using Unieditor.Core.Documents;

namespace Unieditor.Core.Editing;

/// <summary>
/// An immutable selection range between two ordered document positions. Construction always
/// normalizes the endpoints so <see cref="Start"/> is never after <see cref="End"/>.
/// </summary>
public sealed record DocumentSelection
{
    public DocumentSelection(DocumentPosition start, DocumentPosition end)
    {
        if (end < start)
        {
            (start, end) = (end, start);
        }

        Start = start;
        End = end;
    }

    public DocumentSelection(NodePath path, int startOffset, int endOffset)
        : this(
            new DocumentPosition(path, startOffset),
            new DocumentPosition(path, endOffset))
    {
    }

    public DocumentPosition Start { get; init; }

    public DocumentPosition End { get; init; }

    public bool IsCollapsed => Start == End;

    /// <summary>
    /// Number of UTF-16 code units covered by this selection. Only defined when both
    /// endpoints lie on the same path.
    /// </summary>
    public int Length
    {
        get
        {
            if (Start.Path != End.Path)
            {
                throw new InvalidOperationException(
                    "Selection length is only defined when both endpoints share a path.");
            }

            return End.Offset - Start.Offset;
        }
    }

    public static DocumentSelection Collapsed(DocumentPosition position)
    {
        return new DocumentSelection(position, position);
    }

    public static DocumentSelection Create(NodePath path, int startOffset, int endOffset)
    {
        return new DocumentSelection(
            new DocumentPosition(path, startOffset),
            new DocumentPosition(path, endOffset));
    }

    public bool Contains(DocumentPosition position)
    {
        return position >= Start && position <= End;
    }

    public bool Contains(DocumentSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        return selection.Start >= Start && selection.End <= End;
    }

    public override string ToString()
    {
        return IsCollapsed ? Start.ToString() : $"{Start}-{End}";
    }
}
