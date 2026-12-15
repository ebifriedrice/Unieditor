using Unieditor.Core.Documents;

namespace Unieditor.Core.Editing;

/// <summary>
/// A position inside a document: a node path plus a UTF-16 offset within that node's text.
/// Positions order by path in document order and then by offset.
/// </summary>
public readonly record struct DocumentPosition : IComparable<DocumentPosition>, IComparable
{
    public DocumentPosition(NodePath Path, int Offset)
    {
        if (Offset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(Offset), Offset, "Offset cannot be negative.");
        }

        this.Path = Path;
        this.Offset = Offset;
    }

    public NodePath Path { get; init; }

    public int Offset { get; init; }

    public int CompareTo(DocumentPosition other)
    {
        var pathComparison = Path.CompareTo(other.Path);
        return pathComparison != 0 ? pathComparison : Offset.CompareTo(other.Offset);
    }

    public int CompareTo(object? obj)
    {
        if (obj is null)
        {
            return 1;
        }

        if (obj is not DocumentPosition other)
        {
            throw new ArgumentException($"Object must be of type {nameof(DocumentPosition)}.", nameof(obj));
        }

        return CompareTo(other);
    }

    public void Deconstruct(out NodePath path, out int offset)
    {
        path = Path;
        offset = Offset;
    }

    public static bool operator <(DocumentPosition left, DocumentPosition right) => left.CompareTo(right) < 0;

    public static bool operator <=(DocumentPosition left, DocumentPosition right) => left.CompareTo(right) <= 0;

    public static bool operator >(DocumentPosition left, DocumentPosition right) => left.CompareTo(right) > 0;

    public static bool operator >=(DocumentPosition left, DocumentPosition right) => left.CompareTo(right) >= 0;

    public override string ToString()
    {
        return $"{Path}:{Offset}";
    }
}
