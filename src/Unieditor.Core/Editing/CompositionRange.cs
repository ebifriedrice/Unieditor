using Unieditor.Core.Documents;

namespace Unieditor.Core.Editing;

/// <summary>
/// The range of text currently being composed by an input method, expressed as an offset
/// and length inside a single text block. EditorState clamps potentially out-of-range values
/// when adopting the range.
/// </summary>
public sealed record CompositionRange(NodePath Path, int Start, int Length)
{
    public int End => Start + Length;

    public override string ToString()
    {
        return $"{Path}:{Start}+{Length}";
    }
}
