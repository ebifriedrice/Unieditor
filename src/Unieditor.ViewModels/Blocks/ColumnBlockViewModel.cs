using System.Collections.ObjectModel;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a single column container. Blocks aliases the reconciled child collection
/// holding the normal blocks placed in this column.
/// </summary>
public sealed class ColumnBlockViewModel : BlockViewModel
{
    public ColumnBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
    }

    public ObservableCollection<BlockViewModel> Blocks => Children;
}
