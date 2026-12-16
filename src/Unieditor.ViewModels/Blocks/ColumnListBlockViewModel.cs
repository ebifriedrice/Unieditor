using System.Collections.ObjectModel;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a column list container. Columns aliases the reconciled child collection
/// for views that want to address the columns explicitly, and ColumnWidths exposes the
/// normalized effective width shares resolved from the column attributes (equal shares when
/// widths are missing or malformed). Reconciliation refreshes the widths in place so views
/// can update layouts and undo/redo without rebuilding containers.
/// </summary>
public sealed class ColumnListBlockViewModel : BlockViewModel
{
    private IReadOnlyList<double> _columnWidths = Array.Empty<double>();

    public ColumnListBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
        _columnWidths = ColumnLayout.ResolveWidths(node);
    }

    public ObservableCollection<BlockViewModel> Columns => Children;

    public IReadOnlyList<double> ColumnWidths => _columnWidths;

    protected override void OnNodeUpdated(Node node)
    {
        base.OnNodeUpdated(node);
        var widths = ColumnLayout.ResolveWidths(node);
        if (ColumnLayout.WidthsAreEquivalent(_columnWidths, widths))
        {
            return;
        }

        _columnWidths = widths;
        OnPropertyChanged(nameof(ColumnWidths));
    }
}
