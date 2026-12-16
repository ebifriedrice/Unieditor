using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a bulleted list item.
/// </summary>
public sealed class BulletedListBlockViewModel : TextBlockViewModel
{
    public BulletedListBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
    }
}
