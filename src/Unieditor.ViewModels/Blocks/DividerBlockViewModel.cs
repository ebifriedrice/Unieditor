using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a non-text divider block.
/// </summary>
public sealed class DividerBlockViewModel : BlockViewModel
{
    public DividerBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
    }
}
