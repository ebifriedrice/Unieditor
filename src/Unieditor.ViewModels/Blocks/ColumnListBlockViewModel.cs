using System.Collections.ObjectModel;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a column list container. Columns aliases the reconciled child collection
/// for views that want to address the columns explicitly.
/// </summary>
public sealed class ColumnListBlockViewModel : BlockViewModel
{
    public ColumnListBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
    }

    public ObservableCollection<BlockViewModel> Columns => Children;
}
