using Unieditor.Core.Documents;

namespace Unieditor.Core.Input;

/// <summary>
/// One text block in an <see cref="InputSession"/>'s flattened text. <see cref="FlatStart"/>
/// is the UTF-16 offset of the block's first character in the session text and
/// <see cref="Length"/> is the block's own text length; adjacent blocks are separated by one
/// flat separator character that is not part of any segment.
/// </summary>
public sealed record InputSegment(NodePath Path, int FlatStart, int Length, string Text)
{
    public int FlatEnd => FlatStart + Length;
}
