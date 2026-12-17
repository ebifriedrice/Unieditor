using System.Collections.ObjectModel;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for one <c>table/cell</c> container. <see cref="Blocks"/> aliases the
/// reconciled child collection hosting normal editable blocks, while <see cref="Row"/>,
/// <see cref="Column"/>, <see cref="IsHeaderRow"/>, <see cref="IsHeaderColumn"/> and the
/// row/column selection flags expose resolved grid context so cell views can style header
/// rows, header columns, focus and selection without reading the parent table. Legacy cells
/// carrying a direct delta and no child
/// blocks expose that text through <see cref="LegacyText"/> for a read-only fallback.
/// </summary>
public sealed class TableCellBlockViewModel : BlockViewModel
{
    private int _row;
    private int _column;
    private bool _isHeaderRow;
    private bool _isHeaderColumn;
    private bool _isRowSelected;
    private bool _isColumnSelected;
    private string? _legacyText;

    public TableCellBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
        UpdateLegacyText(node);
        SyncTableContext();
        Children.CollectionChanged += (_, _) => UpdateLegacyText(Node);
    }

    public ObservableCollection<BlockViewModel> Blocks => Children;

    public int Row => _row;

    public int Column => _column;

    public bool IsHeaderRow => _isHeaderRow;

    public bool IsHeaderColumn => _isHeaderColumn;

    public bool IsHeader => _isHeaderRow || _isHeaderColumn;

    /// <summary>True when the parent table has selected this cell's row.</summary>
    public bool IsRowSelected => _isRowSelected;

    /// <summary>True when the parent table has selected this cell's column.</summary>
    public bool IsColumnSelected => _isColumnSelected;

    /// <summary>One-based grid description used as the cell's accessible name.</summary>
    public string AccessibleName => $"Table cell row {_row + 1} column {_column + 1}";

    public string? LegacyText => _legacyText;

    public bool HasLegacyText => !string.IsNullOrEmpty(_legacyText);

    /// <summary>Sets this cell's explicit contenteditable override through the guarded editor.</summary>
    public bool SetContentEditable(bool contentEditable)
    {
        return Editor.SetTableCellContentEditable(Path, contentEditable);
    }

    /// <summary>Flips this cell's effective contenteditable state through the guarded editor.</summary>
    public bool ToggleContentEditable()
    {
        return Editor.ToggleTableCellContentEditable(Path);
    }

    protected override void OnNodeUpdated(Node node)
    {
        base.OnNodeUpdated(node);
        UpdateLegacyText(node);
        SyncTableContext();
    }

    internal void SetSelectionState(bool rowSelected, bool columnSelected)
    {
        if (_isRowSelected != rowSelected)
        {
            _isRowSelected = rowSelected;
            OnPropertyChanged(nameof(IsRowSelected));
        }

        if (_isColumnSelected != columnSelected)
        {
            _isColumnSelected = columnSelected;
            OnPropertyChanged(nameof(IsColumnSelected));
        }
    }

    internal void SyncTableContext()
    {
        var row = 0;
        var column = 0;
        var headerRow = false;
        var headerColumn = false;
        var hasResolvedPosition = false;

        if (!Path.IsRoot)
        {
            var document = Editor.State.Document;
            if (TableLayout.TryFindTablePath(document, Path, out var tablePath) &&
                document.TryGetNode(tablePath, out var tableNode) &&
                tableNode is not null &&
                string.Equals(tableNode.Type, BlockTypes.Table, StringComparison.Ordinal))
            {
                headerRow = TableLayout.IsHeaderRow(tableNode);
                headerColumn = TableLayout.IsHeaderColumn(tableNode);
                var layout = TableLayout.Resolve(tableNode);
                var childIndex = Path.Segments[^1];
                if (layout.TryGetCellByChildIndex(childIndex, out var cell) && cell is not null)
                {
                    row = cell.Row;
                    column = cell.Column;
                    hasResolvedPosition = true;
                }
            }

            if (!hasResolvedPosition)
            {
                var rowAttribute = Node.Attributes.GetInt(AttributeKeys.RowPosition, int.MinValue);
                var columnAttribute = Node.Attributes.GetInt(AttributeKeys.ColPosition, int.MinValue);
                if (rowAttribute >= 0 && columnAttribute >= 0)
                {
                    row = rowAttribute;
                    column = columnAttribute;
                    hasResolvedPosition = true;
                }
                else if (rowAttribute >= 0)
                {
                    row = rowAttribute;
                    column = Math.Max(0, Path.Segments[^1]);
                }
                else
                {
                    column = Math.Max(0, Path.Segments[^1]);
                }
            }
        }

        if (SetField(ref _row, row, nameof(Row)))
        {
            OnPropertyChanged(nameof(AccessibleName));
        }

        if (SetField(ref _column, column, nameof(Column)))
        {
            OnPropertyChanged(nameof(AccessibleName));
        }

        var isHeaderRow = headerRow && row == 0;
        var isHeaderColumn = headerColumn && column == 0;
        if (_isHeaderRow != isHeaderRow)
        {
            _isHeaderRow = isHeaderRow;
            OnPropertyChanged(nameof(IsHeaderRow));
            OnPropertyChanged(nameof(IsHeader));
        }

        if (_isHeaderColumn != isHeaderColumn)
        {
            _isHeaderColumn = isHeaderColumn;
            OnPropertyChanged(nameof(IsHeaderColumn));
            OnPropertyChanged(nameof(IsHeader));
        }
    }

    private void UpdateLegacyText(Node node)
    {
        var legacy = Children.Count == 0 && node.Delta is not null && !node.Delta.IsEmpty
            ? node.Delta.PlainText
            : null;
        if (string.Equals(_legacyText, legacy, StringComparison.Ordinal))
        {
            return;
        }

        _legacyText = legacy;
        OnPropertyChanged(nameof(LegacyText));
        OnPropertyChanged(nameof(HasLegacyText));
    }

    private bool SetField(ref int field, int value, string propertyName)
    {
        if (field == value)
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
