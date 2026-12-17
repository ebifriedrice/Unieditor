using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Hosts a Notion-like editable table: an <see cref="ItemsControl"/> of
/// <see cref="TableCellView"/> views laid out by <see cref="TableBlockPanel"/> inside a
/// horizontal <see cref="ScrollViewer"/>, framed by a hairline border with a slim action
/// gutter for add-row, add-column and table-options controls. The code-behind keeps the
/// panel's columns, rows, width ratios and viewport width in sync with the
/// <see cref="TableBlockViewModel"/>, commits splitter drags as one editor resize command,
/// resets widths on double click, tracks the active cell for highlighting and option targets,
/// and routes every menu/add-button action through the editable-guarded editor view model.
/// </summary>
public partial class TableBlockView : UserControl
{
    private TableBlockViewModel? _viewModel;
    private TableBlockPanel? _panel;
    private EditorViewModel? _subscribedEditor;
    private EditorSurface? _editorSurface;
    private bool _isAttached;
    private int? _lastActiveRow;
    private int? _lastActiveColumn;
    private NodePath? _lastActiveTablePath;
    private int? _optionsRow;
    private int? _optionsColumn;

    public TableBlockView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        LayoutUpdated += OnLayoutUpdated;
        AddHandler(
            PointerPressedEvent,
            OnTableViewPointerPressed,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    /// <summary>The hairline frame hosting the scrollable grid.</summary>
    public Border Frame => PART_Frame;

    /// <summary>The horizontal scroll viewer around the table grid.</summary>
    public ScrollViewer ScrollViewer => PART_Scroll;

    /// <summary>The grid layout panel when its template has been realized.</summary>
    public TableBlockPanel? Panel =>
        _panel ?? PART_Cells.ItemsPanelRoot as TableBlockPanel
        ?? PART_Cells.GetVisualDescendants().OfType<TableBlockPanel>().FirstOrDefault();

    public Button AddRowButton => PART_AddRowButton;

    public Button AddColumnButton => PART_AddColumnButton;

    public Button OptionsButton => PART_OptionsButton;

    public Flyout? OptionsFlyout => PART_OptionsButton.Flyout as Flyout;

    public Button HeaderRowOption => PART_HeaderRowOption;

    public Button HeaderColumnOption => PART_HeaderColumnOption;

    public Icon HeaderRowCheck => PART_HeaderRowCheck;

    public Icon HeaderColumnCheck => PART_HeaderColumnCheck;

    public Button DeleteRowOption => PART_DeleteRowOption;

    public Button DeleteColumnOption => PART_DeleteColumnOption;

    public Button DeleteTableOption => PART_DeleteTableOption;

    public bool IsOptionsMenuOpen => OptionsFlyout?.IsOpen == true;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        _editorSurface = this.GetVisualAncestors().OfType<EditorSurface>().FirstOrDefault();
        UpdateViewModelSubscription();
        EnsurePanelWired();
        UpdateViewportWidth();
        UpdateControlState();
        UpdateActiveCellHighlight();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _isAttached = false;
        if (OptionsFlyout is { IsOpen: true } flyout)
        {
            flyout.Hide();
        }

        UnsubscribeViewModel();
        UnsubscribeEditor();
        UnwirePanel();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_isAttached)
        {
            UpdateViewModelSubscription();
            EnsurePanelWired();
            UpdateViewportWidth();
            UpdateControlState();
            UpdateActiveCellHighlight();
        }
    }

    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        if (!_isAttached)
        {
            return;
        }

        EnsurePanelWired();
        UpdateViewportWidth();
        UpdateActiveCellHighlight();
    }

    private void UpdateViewModelSubscription()
    {
        var viewModel = DataContext as TableBlockViewModel;
        if (ReferenceEquals(_viewModel, viewModel))
        {
            UpdateEditorSubscription(viewModel?.Editor);
            return;
        }

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.Cells.CollectionChanged -= OnCellsCollectionChanged;
        }

        _viewModel = viewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.Cells.CollectionChanged += OnCellsCollectionChanged;
        }

        UpdateEditorSubscription(_viewModel?.Editor);
        UpdatePanelProperties();
    }

    private void UnsubscribeViewModel()
    {
        if (_viewModel is null)
        {
            return;
        }

        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.Cells.CollectionChanged -= OnCellsCollectionChanged;
        _viewModel = null;
    }

    private void UpdateEditorSubscription(EditorViewModel? editor)
    {
        if (ReferenceEquals(_subscribedEditor, editor))
        {
            return;
        }

        if (_subscribedEditor is not null)
        {
            _subscribedEditor.PropertyChanged -= OnEditorPropertyChanged;
        }

        _subscribedEditor = editor;
        if (_subscribedEditor is not null)
        {
            _subscribedEditor.PropertyChanged += OnEditorPropertyChanged;
        }
    }

    private void UnsubscribeEditor()
    {
        if (_subscribedEditor is null)
        {
            return;
        }

        _subscribedEditor.PropertyChanged -= OnEditorPropertyChanged;
        _subscribedEditor = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TableBlockViewModel.Columns)
            or nameof(TableBlockViewModel.Rows)
            or nameof(TableBlockViewModel.ColumnWidths)
            or nameof(TableBlockViewModel.HeaderRow)
            or nameof(TableBlockViewModel.HeaderColumn)
            or nameof(TableBlockViewModel.HasCells)
            or nameof(BlockViewModel.IsContentEditable)
            or nameof(BlockViewModel.IsDocumentContentEditable)
            or nameof(BlockViewModel.IsSubtreeContentEditable)
            or nameof(BlockViewModel.IsDocumentSubtreeContentEditable)
            or null
            or "")
        {
            UpdatePanelProperties();
            UpdateControlState();
            UpdateActiveCellHighlight();
        }
    }

    private void OnCellsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        UpdatePanelProperties();
        UpdateActiveCellHighlight();
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(EditorViewModel.Selection) or null or "")
        {
            UpdateActiveCellHighlight();
        }

        if (e.PropertyName is nameof(EditorViewModel.IsEditable) or null or "")
        {
            UpdateControlState();
            if (IsOptionsMenuOpen)
            {
                UpdateOptionsMenuState();
            }
        }
    }

    private void EnsurePanelWired()
    {
        var panel = PART_Cells.ItemsPanelRoot as TableBlockPanel
            ?? PART_Cells.GetVisualDescendants().OfType<TableBlockPanel>().FirstOrDefault();
        if (ReferenceEquals(_panel, panel))
        {
            return;
        }

        UnwirePanel();
        if (panel is null)
        {
            return;
        }

        _panel = panel;
        _panel.ResizeCommitted += OnPanelResizeCommitted;
        _panel.ResetRequested += OnPanelResetRequested;
        UpdatePanelProperties();
    }

    private void UnwirePanel()
    {
        if (_panel is null)
        {
            return;
        }

        _panel.ResizeCommitted -= OnPanelResizeCommitted;
        _panel.ResetRequested -= OnPanelResetRequested;
        _panel = null;
    }

    private void UpdatePanelProperties()
    {
        if (_panel is null || _viewModel is null)
        {
            return;
        }

        _panel.Columns = _viewModel.Columns;
        _panel.Rows = _viewModel.Rows;
        _panel.ColumnWidths = _viewModel.ColumnWidths;
        _panel.IsResizeEnabled = _viewModel.IsDocumentSubtreeContentEditable;
        UpdateViewportWidth();
        _panel.InvalidateMeasure();
    }

    private void UpdateViewportWidth()
    {
        if (_panel is null)
        {
            return;
        }

        var width = PART_Scroll.Bounds.Width;
        if (!double.IsFinite(width) || width <= 0d)
        {
            return;
        }

        if (double.IsNaN(_panel.ViewportWidth) || Math.Abs(_panel.ViewportWidth - width) > 0.5d)
        {
            _panel.ViewportWidth = width;
        }
    }

    private void UpdateControlState()
    {
        var editable = _viewModel is not null &&
            _viewModel.Editor.IsEditable &&
            _viewModel.IsDocumentSubtreeContentEditable;
        var hasCells = _viewModel is not null && _viewModel.HasCells;
        PART_AddRowButton.IsEnabled = editable && hasCells;
        PART_AddColumnButton.IsEnabled = editable && hasCells;
        PART_OptionsButton.IsEnabled = editable && hasCells;
        if (_panel is not null && _viewModel is not null)
        {
            _panel.IsResizeEnabled = _viewModel.IsDocumentSubtreeContentEditable;
        }
    }

    private void OnPanelResizeCommitted(object? sender, ColumnResizeEventArgs e)
    {
        var viewModel = _viewModel ?? DataContext as TableBlockViewModel;
        if (viewModel is null || !viewModel.Editor.ResizeTableColumns(viewModel.Path, e.Widths))
        {
            _panel?.RevertPreview();
        }
    }

    private void OnPanelResetRequested(object? sender, EventArgs e)
    {
        var viewModel = _viewModel ?? DataContext as TableBlockViewModel;
        viewModel?.Editor.ResetTableColumnWidths(viewModel.Path);
    }

    private void OnTableViewPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_viewModel is null || e.Source is not Visual source)
        {
            return;
        }

        var cellView = source.GetVisualAncestors().OfType<TableCellView>().FirstOrDefault()
            ?? (source as TableCellView);
        if (cellView?.DataContext is TableCellBlockViewModel cell)
        {
            _lastActiveRow = cell.Row;
            _lastActiveColumn = cell.Column;
            _lastActiveTablePath = _viewModel.Path;
        }
    }

    private void UpdateActiveCellHighlight()
    {
        var viewModel = _viewModel;
        if (viewModel is null)
        {
            return;
        }

        var editor = viewModel.Editor;
        var selectionPath = editor.Selection?.Start.Path;
        if (selectionPath.HasValue &&
            editor.TryGetSelectedTablePosition(out var position) &&
            position.TablePath == viewModel.Path)
        {
            _lastActiveRow = position.Row;
            _lastActiveColumn = position.Column;
            _lastActiveTablePath = viewModel.Path;
        }

        foreach (var cellView in this.GetVisualDescendants().OfType<TableCellView>())
        {
            if (cellView.DataContext is not TableCellBlockViewModel cell)
            {
                continue;
            }

            var isActive = selectionPath.HasValue &&
                (selectionPath.Value == cell.Path || cell.Path.IsAncestorOf(selectionPath.Value));
            cellView.Classes.Set("active", isActive);
        }
    }

    private void OnAddRowClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var viewModel = _viewModel;
        var editor = viewModel?.Editor;
        if (viewModel is null || editor is null || !editor.IsEditable ||
            !editor.AddTableRow(viewModel.Path))
        {
            return;
        }

        var rows = viewModel.Rows;
        var columns = viewModel.Columns;
        if (rows > 0 && columns > 0)
        {
            var target = viewModel.Path.Append((rows - 1) * columns).Append(0);
            editor.SetCaret(new DocumentPosition(target, 0));
        }

        RestoreEditorFocus();
    }

    private void OnAddColumnClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var viewModel = _viewModel;
        var editor = viewModel?.Editor;
        if (viewModel is null || editor is null || !editor.IsEditable ||
            !editor.AddTableColumn(viewModel.Path))
        {
            return;
        }

        var columns = viewModel.Columns;
        if (columns > 0 && viewModel.Rows > 0)
        {
            var target = viewModel.Path.Append(columns - 1).Append(0);
            editor.SetCaret(new DocumentPosition(target, 0));
        }

        RestoreEditorFocus();
    }

    private void OnOptionsFlyoutOpened(object? sender, EventArgs e)
    {
        UpdateOptionsMenuState();
    }

    private void OnOptionsFlyoutClosed(object? sender, EventArgs e)
    {
        _optionsRow = null;
        _optionsColumn = null;
    }

    private void UpdateOptionsMenuState()
    {
        var viewModel = _viewModel;
        var editor = viewModel?.Editor;
        var editable = editor?.IsEditable == true &&
            viewModel is not null &&
            viewModel.IsDocumentSubtreeContentEditable;
        var hasTable = viewModel is not null;
        int? targetRow = null;
        int? targetColumn = null;
        if (viewModel is not null && editor is not null)
        {
            if (editor.TryGetSelectedTablePosition(out var selected) &&
                selected.TablePath == viewModel.Path)
            {
                targetRow = selected.Row;
                targetColumn = selected.Column;
            }
            else if (_lastActiveTablePath == viewModel.Path &&
                _lastActiveRow.HasValue &&
                _lastActiveColumn.HasValue)
            {
                targetRow = _lastActiveRow;
                targetColumn = _lastActiveColumn;
            }
        }

        _optionsRow = targetRow;
        _optionsColumn = targetColumn;
        PART_HeaderRowOption.IsEnabled = editable && hasTable;
        PART_HeaderColumnOption.IsEnabled = editable && hasTable;
        PART_HeaderRowCheck.IsVisible = viewModel?.HeaderRow == true;
        PART_HeaderColumnCheck.IsVisible = viewModel?.HeaderColumn == true;
        PART_DeleteRowOption.IsEnabled = editable && hasTable && targetRow.HasValue && targetRow.Value < viewModel!.Rows;
        PART_DeleteColumnOption.IsEnabled = editable && hasTable && targetColumn.HasValue && targetColumn.Value < viewModel!.Columns;
        PART_DeleteTableOption.IsEnabled = editable && hasTable;
    }

    private void OnHeaderRowOptionClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var viewModel = _viewModel;
        if (viewModel is not null && viewModel.Editor.ToggleTableHeaderRow(viewModel.Path))
        {
            CloseOptionsMenuAndFocusEditor();
        }
    }

    private void OnHeaderColumnOptionClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var viewModel = _viewModel;
        if (viewModel is not null && viewModel.Editor.ToggleTableHeaderColumn(viewModel.Path))
        {
            CloseOptionsMenuAndFocusEditor();
        }
    }

    private void OnDeleteRowOptionClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var viewModel = _viewModel;
        var row = _optionsRow;
        if (viewModel is not null && row.HasValue && viewModel.Editor.DeleteTableRow(viewModel.Path, row.Value))
        {
            CloseOptionsMenuAndFocusEditor();
        }
    }

    private void OnDeleteColumnOptionClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var viewModel = _viewModel;
        var column = _optionsColumn;
        if (viewModel is not null && column.HasValue && viewModel.Editor.DeleteTableColumn(viewModel.Path, column.Value))
        {
            CloseOptionsMenuAndFocusEditor();
        }
    }

    private void OnDeleteTableOptionClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var viewModel = _viewModel;
        if (viewModel is not null && viewModel.Editor.DeleteTable(viewModel.Path))
        {
            CloseOptionsMenuAndFocusEditor();
        }
    }

    private void CloseOptionsMenuAndFocusEditor()
    {
        OptionsFlyout?.Hide();
        RestoreEditorFocus();
    }

    private void RestoreEditorFocus()
    {
        var surface = _editorSurface ?? this.GetVisualAncestors().OfType<EditorSurface>().FirstOrDefault();
        if (surface is null)
        {
            return;
        }

        _editorSurface = surface;
        if (surface.IsAttachedToVisualTree())
        {
            surface.Focus();
        }

        Dispatcher.UIThread.Post(
            () =>
            {
                if (surface.IsAttachedToVisualTree())
                {
                    surface.Focus();
                }
            },
            DispatcherPriority.Input);
    }
}
