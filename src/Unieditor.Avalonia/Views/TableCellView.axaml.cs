using Avalonia.Controls;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Container view for one table cell. Header row and column styles are driven by the cell
/// view model's classes; the nested <see cref="Controls.BlockListView"/> hosts ordinary
/// editable blocks so text selection, caret, IME and links work unchanged inside cells.
/// Legacy cells with a direct delta and no child blocks fall back to read-only text.
/// </summary>
public partial class TableCellView : UserControl
{
    public TableCellView()
    {
        InitializeComponent();
    }

    /// <summary>The bordered surface carrying cell padding, background and active ring.</summary>
    public Border CellSurface => PART_CellSurface;
}
