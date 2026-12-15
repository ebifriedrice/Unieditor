namespace Unieditor.Core.Documents;

/// <summary>
/// A node paired with its path and depth during a pre-order document traversal. The root has
/// the empty path and depth -1; its top-level block children have depth 0.
/// </summary>
public sealed record DocumentNode(Node Node, NodePath Path, int Depth);
