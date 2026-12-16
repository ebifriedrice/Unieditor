using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// Fallback view model for node types without a registered block view model. It keeps the
/// node's children and exposes the original type string through <see cref="BlockViewModel.Type"/>.
/// </summary>
public sealed class UnsupportedBlockViewModel : BlockViewModel
{
    public UnsupportedBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
    }
}
