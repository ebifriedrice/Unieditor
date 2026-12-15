using Unieditor.Core.Documents;

namespace Unieditor.Core.Editing;

/// <summary>
/// The range of text currently being composed by an input method, expressed as an offset
/// and length inside a single text block.
/// </summary>
public sealed record CompositionRange
{
    public CompositionRange(NodePath Path, int Start, int Length)
    {
        if (Start < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(Start), Start, "Composition start cannot be negative.");
        }

        if (Length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(Length), Length, "Composition length cannot be negative.");
        }

        this.Path = Path;
        this.Start = Start;
        this.Length = Length;
    }

    public NodePath Path { get; init; }

    public int Start { get; init; }

    public int Length { get; init; }

    public int End => Start + Length;

    public void Deconstruct(out NodePath path, out int start, out int length)
    {
        path = Path;
        start = Start;
        length = Length;
    }

    public override string ToString()
    {
        return $"{Path}:{Start}+{Length}";
    }
}
