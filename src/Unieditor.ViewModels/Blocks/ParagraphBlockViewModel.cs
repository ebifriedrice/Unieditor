using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a paragraph block.
/// </summary>
public sealed class ParagraphBlockViewModel : TextBlockViewModel
{
    public ParagraphBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
    }
}
