using Unieditor.Core.Documents;

namespace Unieditor.Core.Editing;

/// <summary>
/// The range of text currently being composed by an input method, expressed as an offset
/// and length inside a single text block.
/// </summary>
public sealed record CompositionRange
{
    public CompositionRange(NodePath path, int start, int length)
    {
        if (start < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(start), start, "Composition start cannot be negative.");
        }

        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "Composition length cannot be negative.");
        }

        Path = path;
        Start = start;
        Length = length;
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
