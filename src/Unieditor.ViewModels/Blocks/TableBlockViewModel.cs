using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a Notion-like table container. <see cref="Cells"/> aliases the reconciled
/// flat child collection (row-major cells backed by <see cref="TableCellBlockViewModel"/>),
/// while <see cref="Rows"/>, <see cref="Columns"/>, <see cref="ColumnWidths"/>,
/// <see cref="HeaderRow"/> and <see cref="HeaderColumn"/> mirror the resolved
/// <see cref="TableLayout"/>. <see cref="ColumnWidths"/> carries intrinsic pixel widths and
/// selection state (<see cref="SelectedRow"/> / <see cref="SelectedColumn"/>) is projected
/// onto cells for row/column handle affordances. Reconciliation updates those properties in
/// place and refreshes every cell's grid position, selection and header context so views can
/// relayout on undo, resize and header toggles without rebuilding containers.
/// </summary>
public sealed class TableBlockViewModel : BlockViewModel
{
    private TableLayout _layout = TableLayout.EmptyLayout;
    private int _rows;
    private int _columns;
    private IReadOnlyList<double> _columnWidths = Array.Empty<double>();
    private bool _headerRow;
    private bool _headerColumn;
    private int? _selectedRow;
    private int? _selectedColumn;

    public TableBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
        RefreshFromNode(node);
        Children.CollectionChanged += OnTableChildrenChanged;
    }

    /// <summary>Flat row-major cell view models; use <see cref="CellAt"/> for grid lookup.</summary>
    public ObservableCollection<BlockViewModel> Cells => Children;

    public int Rows => _rows;

    public int Columns => _columns;

    public bool HasCells => Children.Count > 0;

    /// <summary>Effective intrinsic column widths in DIP.</summary>
    public IReadOnlyList<double> ColumnWidths => _columnWidths;

    public bool HeaderRow => _headerRow;

    public bool HeaderColumn => _headerColumn;

    public TableLayout Layout => _layout;

    /// <summary>Selected row index for handle selection affordances, if any.</summary>
    public int? SelectedRow => _selectedRow;

    /// <summary>Selected column index for handle selection affordances, if any.</summary>
    public int? SelectedColumn => _selectedColumn;

    /// <summary>
    /// Selects <paramref name="row"/> (clearing any column selection) and notifies cell
    /// selection flags. Passing null clears the row selection; out-of-range indexes are
    /// rejected without changing state.
    /// </summary>
    public bool SelectRow(int? row)
    {
        if (row.HasValue && (row.Value < 0 || row.Value >= Rows))
        {
            return false;
        }

        if (_selectedRow == row && _selectedColumn is null)
        {
            return false;
        }

        _selectedRow = row;
        _selectedColumn = null;
        OnPropertyChanged(nameof(SelectedRow));
        OnPropertyChanged(nameof(SelectedColumn));
        NotifySelection();
        return true;
    }

    /// <summary>
    /// Selects <paramref name="column"/> (clearing any row selection) and notifies cell
    /// selection flags. Passing null clears the column selection; out-of-range indexes are
    /// rejected without changing state.
    /// </summary>
    public bool SelectColumn(int? column)
    {
        if (column.HasValue && (column.Value < 0 || column.Value >= Columns))
        {
            return false;
        }

        if (_selectedColumn == column && _selectedRow is null)
        {
            return false;
        }

        _selectedColumn = column;
        _selectedRow = null;
        OnPropertyChanged(nameof(SelectedRow));
        OnPropertyChanged(nameof(SelectedColumn));
        NotifySelection();
        return true;
    }

    /// <summary>Clears any selected row or column and notifies cell selection flags.</summary>
    public bool ClearSelection()
    {
        if (_selectedRow is null && _selectedColumn is null)
        {
            return false;
        }

        _selectedRow = null;
        _selectedColumn = null;
        OnPropertyChanged(nameof(SelectedRow));
        OnPropertyChanged(nameof(SelectedColumn));
        NotifySelection();
        return true;
    }

    /// <summary>
    /// Returns the cell view model at <paramref name="row"/> and <paramref name="column"/>
    /// using each cell's resolved grid position, or null when that slot is empty.
    /// </summary>
    public TableCellBlockViewModel? CellAt(int row, int column)
    {
        foreach (var child in Children)
        {
            if (child is TableCellBlockViewModel cell &&
                cell.Row == row &&
                cell.Column == column)
            {
                return cell;
            }
        }

        return null;
    }

    protected override void OnNodeUpdated(Node node)
    {
        base.OnNodeUpdated(node);
        RefreshFromNode(node);
    }

    private void RefreshFromNode(Node node)
    {
        var previousRows = _rows;
        var previousColumns = _columns;
        var layout = TableLayout.Resolve(node);
        _layout = layout;
        if (_rows != layout.RowCount)
        {
            _rows = layout.RowCount;
            OnPropertyChanged(nameof(Rows));
        }

        if (_columns != layout.ColumnCount)
        {
            _columns = layout.ColumnCount;
            OnPropertyChanged(nameof(Columns));
        }

        if (!ColumnLayout.WidthsAreEquivalent(_columnWidths, layout.ColumnWidths))
        {
            _columnWidths = layout.ColumnWidths;
            OnPropertyChanged(nameof(ColumnWidths));
        }

        if (_headerRow != layout.HeaderRow)
        {
            _headerRow = layout.HeaderRow;
            OnPropertyChanged(nameof(HeaderRow));
        }

        if (_headerColumn != layout.HeaderColumn)
        {
            _headerColumn = layout.HeaderColumn;
            OnPropertyChanged(nameof(HeaderColumn));
        }

        var shrunk = layout.RowCount < previousRows || layout.ColumnCount < previousColumns;
        if (shrunk ||
            (_selectedRow is int selectedRow && selectedRow >= layout.RowCount) ||
            (_selectedColumn is int selectedColumn && selectedColumn >= layout.ColumnCount))
        {
            if (_selectedRow is not null)
            {
                _selectedRow = null;
                OnPropertyChanged(nameof(SelectedRow));
            }

            if (_selectedColumn is not null)
            {
                _selectedColumn = null;
                OnPropertyChanged(nameof(SelectedColumn));
            }
        }

        NotifyCellContexts();
    }

    private void OnTableChildrenChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(HasCells));
        NotifyCellContexts();
    }

    private void NotifyCellContexts()
    {
        foreach (var child in Children)
        {
            if (child is TableCellBlockViewModel cell)
            {
                cell.SyncTableContext();
                cell.SetSelectionState(
                    _selectedRow.HasValue && _selectedRow.Value == cell.Row,
                    _selectedColumn.HasValue && _selectedColumn.Value == cell.Column);
            }
        }
    }

    private void NotifySelection()
    {
        foreach (var child in Children)
        {
            if (child is TableCellBlockViewModel cell)
            {
                cell.SetSelectionState(
                    _selectedRow.HasValue && _selectedRow.Value == cell.Row,
                    _selectedColumn.HasValue && _selectedColumn.Value == cell.Column);
            }
        }
    }
}
