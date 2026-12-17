using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Hosts a Notion-like editable table: a horizontal grid of <see cref="TableCellView"/> views
/// that fills the available block width by default and scrolls horizontally when columns
/// outgrow that width, framed by hairline borders and overlaid with hover/selection handles,
/// row/column outline feedback, drag-reorder indicators and a mobile action pill. Desktop
/// mouse hover reveals a grip on the hovered column's top edge or row's left edge; clicking a
/// grip selects the row/column and opens the searchable <see cref="TableActionMenuView"/>
/// popover, while dragging reorders with a live insertion indicator and one undo step. Touch
/// mode reveals grips for the active cell's row and column, opens the bottom
/// <see cref="TableActionSheetView"/> for taps and shows the fit-to-width/more pill near the
/// table's top-right. The code-behind keeps panel widths, rows, columns, selection and
/// contenteditable guards in sync with the view model and viewport.
/// </summary>
public partial class TableBlockView : UserControl
{
    private enum HandleKind
    {
        Row,
        Column,
    }

    private readonly record struct HandleRef(Button Button, HandleKind Kind, int Index);

    private const double MobileBreakpoint = 560d;
    private const double HandleDragThreshold = 5d;
    private const double HoverBand = 32d;
    private const double HandleInnerBand = 12d;
    private const double EdgeInset = 0d;
    private const double MenuGap = 6d;
    private const double ViewportInset = 8d;

    private readonly HashSet<TableCellBlockViewModel> _subscribedCells = new();
    private TableBlockViewModel? _viewModel;
    private TableBlockPanel? _panel;
    private EditorViewModel? _subscribedEditor;
    private EditorSurface? _editorSurface;
    private TopLevel? _hookedTopLevel;
    private bool _isAttached;

    private Button[] _rowHandles = Array.Empty<Button>();
    private Button[] _columnHandles = Array.Empty<Button>();
    private Rect[] _rowHandleRects = Array.Empty<Rect>();
    private Rect[] _columnHandleRects = Array.Empty<Rect>();
    private Rect[] _rowBoundsInView = Array.Empty<Rect>();
    private Rect[] _columnBoundsInView = Array.Empty<Rect>();
    private Rect _tableBoundsInView;

    private HandleRef? _hoveredHandle;
    private bool _mobile;
    private bool _touchMode;

    private bool _hasActiveCell;
    private int _activeRow;
    private int _activeColumn;

    private Button? _pressedHandleButton;
    private IPointer? _pressedPointer;
    private HandleRef? _pressedHandle;
    private Point _pressOrigin;
    private bool _handleMoved;
    private bool _handlePressWasTouch;
    private bool _isHandleDragging;
    private bool _completingHandleInteraction;
    private IDisposable? _editorPointerInteractionScope;
    private bool _dragIsRow;
    private int _dragFromIndex;
    private int _dragTargetIndex;
    private int _dragInsertionIndex;
    private Point _lastPointerViewPoint;
    private bool _hasPointerViewPoint;

    private Rect _menuAnchorRectInView;
    private TableActionTarget _menuTarget = TableActionTarget.Row;
    private int _menuIndex;
    private bool _menuIsOpen;
    private TableActionTarget _sheetTarget = TableActionTarget.Row;
    private int _sheetIndex;
    private bool _sheetIsOpen;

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
        AddHandler(
            PointerMovedEvent,
            OnTableViewPointerMoved,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        AddHandler(
            PointerReleasedEvent,
            OnTableViewPointerReleased,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        AddHandler(
            ContextRequestedEvent,
            OnTableViewContextRequested,
            RoutingStrategies.Bubble,
            handledEventsToo: true);
        InitializePopups();
        PART_ActionMenuView.ActionApplied += OnActionMenuApplied;
        PART_ActionMenuView.DismissRequested += OnActionMenuDismissRequested;
        PART_ActionSheetView.ActionApplied += OnActionSheetApplied;
        PART_ActionSheetView.DismissRequested += OnActionSheetDismissRequested;
    }

    /// <summary>The hairline frame hosting the scrollable grid.</summary>
    public Border Frame => PART_Frame;

    /// <summary>The horizontal scroll viewer around the table grid.</summary>
    public ScrollViewer ScrollViewer => PART_Scroll;

    /// <summary>The grid layout panel when its template has been realized.</summary>
    public TableBlockPanel? Panel =>
        _panel ?? PART_Cells.ItemsPanelRoot as TableBlockPanel
        ?? PART_Cells.GetVisualDescendants().OfType<TableBlockPanel>().FirstOrDefault();

    /// <summary>The desktop floating action menu view.</summary>
    public TableActionMenuView ActionMenuView => PART_ActionMenuView;

    /// <summary>The touch bottom action sheet view.</summary>
    public TableActionSheetView ActionSheetView => PART_ActionSheetView;

    public bool IsActionMenuOpen => _menuIsOpen && PART_ActionMenuPopup.IsOpen;

    public bool IsActionSheetOpen => _sheetIsOpen && PART_ActionSheetPopup.IsOpen;

    public TableActionTarget ActionMenuTarget => _menuTarget;

    public int ActionMenuIndex => _menuIndex;

    public TableActionTarget ActionSheetTarget => _sheetTarget;

    public int ActionSheetIndex => _sheetIndex;

    public Border SelectionOutline => PART_SelectionOutline;

    public Border InsertIndicator => PART_InsertIndicator;

    public Border SelectionDot => PART_SelectionDot;

    public Border DragGhost => PART_DragGhost;

    public Border MobileToolbar => PART_MobileToolbar;

    public Button FitToWidthButton => PART_FitToWidthButton;

    public Button CellEditableButton => PART_CellEditableButton;

    public Button MoreButton => PART_MoreButton;

    public bool IsMobileLayout => _mobile;

    public bool IsHandleSelectedRow => _viewModel?.SelectedRow.HasValue == true;

    public bool IsHandleSelectedColumn => _viewModel?.SelectedColumn.HasValue == true;

    public int RowHandleCount => _rowHandles.Length;

    public int ColumnHandleCount => _columnHandles.Length;

    public Button? GetRowHandle(int row)
    {
        return row >= 0 && row < _rowHandles.Length ? _rowHandles[row] : null;
    }

    public Button? GetColumnHandle(int column)
    {
        return column >= 0 && column < _columnHandles.Length ? _columnHandles[column] : null;
    }

    public IReadOnlyList<Button> RowHandles => _rowHandles;

    public IReadOnlyList<Button> ColumnHandles => _columnHandles;

    public bool IsHandleDragging => _isHandleDragging;

    public int DragTargetIndex => _dragTargetIndex;

    public bool HasActiveCell => _hasActiveCell;

    public int ActiveCellRow => _activeRow;

    public int ActiveCellColumn => _activeColumn;

    /// <summary>Returns the current view-space rectangle of a handle button, or null.</summary>
    public Rect? GetHandleRect(bool row, int index)
    {
        if (row)
        {
            return index >= 0 && index < _rowHandleRects.Length ? _rowHandleRects[index] : null;
        }

        return index >= 0 && index < _columnHandleRects.Length ? _columnHandleRects[index] : null;
    }

    /// <summary>Returns the current view-space rectangle of the whole table grid.</summary>
    public Rect TableBoundsInView => _tableBoundsInView;

    private void InitializePopups()
    {
        PART_ActionMenuPopup.PlacementTarget = PART_PopupAnchor;
        PART_ActionMenuPopup.Placement = PlacementMode.BottomEdgeAlignedLeft;
        PART_ActionMenuPopup.HorizontalOffset = 0d;
        PART_ActionMenuPopup.VerticalOffset = 0d;

        PART_ActionSheetPopup.PlacementTarget = PART_PopupAnchor;
        PART_ActionSheetPopup.Placement = PlacementMode.BottomEdgeAlignedLeft;
        PART_ActionSheetPopup.HorizontalOffset = 0d;
        PART_ActionSheetPopup.VerticalOffset = 0d;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        _editorSurface = this.GetVisualAncestors().OfType<EditorSurface>().FirstOrDefault();
        HookTopLevel();
        UpdateViewModelSubscription();
        EnsurePanelWired();
        UpdateControlState();
        UpdateViewportWidth();
        UpdateResponsiveMode();
        UpdateActiveCellHighlight();
        UpdateHandleOverlay();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _isAttached = false;
        CancelHandleInteraction(clearSelection: false, focusEditor: false);
        CloseActionMenu(clearSelection: false, focusEditor: false);
        CloseActionSheet(clearSelection: false, focusEditor: false);
        UnhookTopLevel();
        UnsubscribeViewModel();
        UnsubscribeEditor();
        UnwirePanel();
        ClearHandles();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (!_isAttached ||
            _isHandleDragging ||
            _pressedHandle is not null ||
            IsActionMenuOpen ||
            IsActionSheetOpen)
        {
            return;
        }

        _hoveredHandle = null;
        if (!_mobile && _viewModel is { } viewModel &&
            (viewModel.SelectedRow.HasValue || viewModel.SelectedColumn.HasValue))
        {
            viewModel.ClearSelection();
        }

        UpdateHandleOverlay();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (!_isAttached)
        {
            return;
        }

        UpdateViewModelSubscription();
        EnsurePanelWired();
        UpdateControlState();
        UpdateViewportWidth();
        UpdateResponsiveMode();
        UpdateActiveCellHighlight();
        UpdateHandleOverlay();
    }

    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        if (!_isAttached)
        {
            return;
        }

        EnsurePanelWired();
        UpdateViewportWidth();
        UpdateResponsiveMode();
        UpdateActiveCellHighlight();
    }

    private void HookTopLevel()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (ReferenceEquals(_hookedTopLevel, topLevel) || topLevel is null)
        {
            return;
        }

        UnhookTopLevel();
        _hookedTopLevel = topLevel;
        _hookedTopLevel.AddHandler(
            KeyDownEvent,
            OnTopLevelKeyDown,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        _hookedTopLevel.AddHandler(
            PointerPressedEvent,
            OnTopLevelPointerPressed,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    private void UnhookTopLevel()
    {
        if (_hookedTopLevel is null)
        {
            return;
        }

        _hookedTopLevel.RemoveHandler(KeyDownEvent, OnTopLevelKeyDown);
        _hookedTopLevel.RemoveHandler(PointerPressedEvent, OnTopLevelPointerPressed);
        _hookedTopLevel = null;
    }

    private void OnTopLevelKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }

        if (IsActionMenuOpen)
        {
            e.Handled = true;
            CloseActionMenu(clearSelection: true, focusEditor: true);
            return;
        }

        if (IsActionSheetOpen)
        {
            e.Handled = true;
            CloseActionSheet(clearSelection: true, focusEditor: true);
            return;
        }

        if (_isHandleDragging || _pressedHandle is not null)
        {
            e.Handled = true;
            CancelHandleInteraction(clearSelection: true, focusEditor: true);
            return;
        }

        if (_viewModel is { } viewModel &&
            (viewModel.SelectedRow.HasValue || viewModel.SelectedColumn.HasValue))
        {
            e.Handled = true;
            viewModel.ClearSelection();
            _hoveredHandle = null;
            UpdateHandleOverlay();
        }
    }

    private void OnTopLevelPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!_isAttached ||
            _pressedHandle is not null ||
            _isHandleDragging ||
            IsActionMenuOpen ||
            IsActionSheetOpen ||
            _viewModel is not { } viewModel ||
            (viewModel.SelectedRow is null && viewModel.SelectedColumn is null))
        {
            return;
        }

        if (e.Source is Visual source && (ReferenceEquals(source, this) || source.GetVisualAncestors().Contains(this)))
        {
            return;
        }

        viewModel.ClearSelection();
        _hoveredHandle = null;
        UpdateHandleOverlay();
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

        ClearCellSubscriptions();
        _viewModel = viewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.Cells.CollectionChanged += OnCellsCollectionChanged;
            RefreshCellSubscriptions();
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
        ClearCellSubscriptions();
        _viewModel = null;
    }

    private void RefreshCellSubscriptions()
    {
        var desired = new HashSet<TableCellBlockViewModel>();
        if (_viewModel is not null)
        {
            foreach (var child in _viewModel.Cells)
            {
                if (child is TableCellBlockViewModel cell)
                {
                    desired.Add(cell);
                }
            }
        }

        foreach (var cell in _subscribedCells.ToList())
        {
            if (!desired.Contains(cell))
            {
                cell.PropertyChanged -= OnCellPropertyChanged;
                _subscribedCells.Remove(cell);
            }
        }

        foreach (var cell in desired)
        {
            if (_subscribedCells.Add(cell))
            {
                cell.PropertyChanged += OnCellPropertyChanged;
            }
        }
    }

    private void ClearCellSubscriptions()
    {
        foreach (var cell in _subscribedCells)
        {
            cell.PropertyChanged -= OnCellPropertyChanged;
        }

        _subscribedCells.Clear();
    }

    private void OnCellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BlockViewModel.IsContentEditable)
            or nameof(BlockViewModel.IsDocumentContentEditable)
            or nameof(BlockViewModel.IsSubtreeContentEditable)
            or nameof(BlockViewModel.IsDocumentSubtreeContentEditable)
            or null
            or "")
        {
            UpdateMobileToolbar();
            RefreshOpenSurfaces();
            UpdateHandleOverlay();
        }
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
        if (e.PropertyName is nameof(TableBlockViewModel.Rows) or nameof(TableBlockViewModel.Columns)
            or nameof(TableBlockViewModel.HasCells) or null or "")
        {
            var countsChanged = e.PropertyName is nameof(TableBlockViewModel.Rows) or nameof(TableBlockViewModel.Columns)
                or nameof(TableBlockViewModel.HasCells) or null or "";
            EnsureHandleButtons();
            if (countsChanged && (IsActionMenuOpen || IsActionSheetOpen))
            {
                CloseActionMenu(clearSelection: false, focusEditor: false);
                CloseActionSheet(clearSelection: false, focusEditor: false);
            }

            UpdatePanelProperties();
            UpdateControlState();
            UpdateHandleOverlay();
            return;
        }

        if (e.PropertyName is nameof(TableBlockViewModel.ColumnWidths))
        {
            UpdatePanelProperties();
            UpdateHandleOverlay();
            return;
        }

        if (e.PropertyName is nameof(TableBlockViewModel.SelectedRow)
            or nameof(TableBlockViewModel.SelectedColumn))
        {
            UpdateActiveCellHighlight();
            return;
        }

        if (e.PropertyName is nameof(TableBlockViewModel.HeaderRow)
            or nameof(TableBlockViewModel.HeaderColumn)
            or nameof(TableBlockViewModel.Layout)
            or nameof(BlockViewModel.IsContentEditable)
            or nameof(BlockViewModel.IsDocumentContentEditable)
            or nameof(BlockViewModel.IsSubtreeContentEditable)
            or nameof(BlockViewModel.IsDocumentSubtreeContentEditable))
        {
            UpdateControlState();
            RefreshOpenSurfaces();
            UpdateHandleOverlay();
        }
    }

    private void OnCellsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshCellSubscriptions();
        EnsureHandleButtons();
        UpdatePanelProperties();
        UpdateActiveCellHighlight();
        UpdateHandleOverlay();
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
            RefreshOpenSurfaces();
            UpdateHandleOverlay();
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
        UpdateHandleOverlay();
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
        if (_panel is not null && _viewModel is not null)
        {
            _panel.IsResizeEnabled = _viewModel.IsDocumentSubtreeContentEditable;
        }

        var editable = CanEditTable();
        PART_FitToWidthButton.IsEnabled = editable;
    }

    private bool CanEditTable()
    {
        return _viewModel is not null &&
            _viewModel.Editor.IsEditable &&
            _viewModel.IsDocumentSubtreeContentEditable;
    }

    private void RefreshOpenSurfaces()
    {
        if (IsActionMenuOpen)
        {
            PART_ActionMenuView.Refresh();
            UpdateActionMenuPosition(useActualSize: true);
        }

        if (IsActionSheetOpen)
        {
            PART_ActionSheetView.Refresh();
        }
    }

    private void OnPanelResizeCommitted(object? sender, ColumnResizeEventArgs e)
    {
        var viewModel = _viewModel ?? DataContext as TableBlockViewModel;
        if (viewModel is null || !viewModel.Editor.ResizeTableColumns(viewModel.Path, e.Widths))
        {
            _panel?.RevertPreview();
            return;
        }

        UpdateHandleOverlay();
    }

    private void OnPanelResetRequested(object? sender, EventArgs e)
    {
        var viewModel = _viewModel ?? DataContext as TableBlockViewModel;
        if (viewModel is null || !viewModel.Editor.ResetTableColumnWidths(viewModel.Path))
        {
            return;
        }

        UpdateHandleOverlay();
    }

    private bool TryComputeGeometry()
    {
        if (_panel is null || _viewModel is null)
        {
            return false;
        }

        var columns = _panel.LayoutColumns;
        var rows = _panel.LayoutRows;
        if (!_panel.LayoutWidth.Equals(_panel.LayoutWidth) ||
            _panel.LayoutWidth <= 0d ||
            columns <= 0 ||
            rows <= 0)
        {
            return false;
        }

        var origin = _panel.TranslatePoint(default, this);
        if (origin is null)
        {
            return false;
        }

        var basePoint = origin.Value;
        _tableBoundsInView = new Rect(
            basePoint,
            new Size(_panel.LayoutWidth, _panel.LayoutHeight));
        _columnBoundsInView = new Rect[columns];
        for (var column = 0; column < columns; column++)
        {
            var bounds = _panel.GetColumnBounds(column);
            _columnBoundsInView[column] = bounds.HasValue
                ? new Rect(
                    basePoint.X + bounds.Value.X,
                    basePoint.Y + bounds.Value.Y,
                    bounds.Value.Width,
                    bounds.Value.Height)
                : default;
        }

        _rowBoundsInView = new Rect[rows];
        for (var row = 0; row < rows; row++)
        {
            var bounds = _panel.GetRowBounds(row);
            _rowBoundsInView[row] = bounds.HasValue
                ? new Rect(
                    basePoint.X + bounds.Value.X,
                    basePoint.Y + bounds.Value.Y,
                    bounds.Value.Width,
                    bounds.Value.Height)
                : default;
        }

        return true;
    }

    private void EnsureHandleButtons()
    {
        var rows = _viewModel?.Rows ?? 0;
        var columns = _viewModel?.Columns ?? 0;
        if (_rowHandles.Length != rows)
        {
            RemoveHandles(_rowHandles);
            _rowHandles = new Button[rows];
            for (var i = 0; i < rows; i++)
            {
                _rowHandles[i] = CreateHandleButton(HandleKind.Row, i);
            }
        }

        if (_columnHandles.Length != columns)
        {
            RemoveHandles(_columnHandles);
            _columnHandles = new Button[columns];
            for (var i = 0; i < columns; i++)
            {
                _columnHandles[i] = CreateHandleButton(HandleKind.Column, i);
            }
        }
    }

    private void ClearHandles()
    {
        RemoveHandles(_rowHandles);
        RemoveHandles(_columnHandles);
        _rowHandles = Array.Empty<Button>();
        _columnHandles = Array.Empty<Button>();
    }

    private void RemoveHandles(Button[] handles)
    {
        foreach (var handle in handles)
        {
            if (handle is not null)
            {
                PART_HandleLayer.Children.Remove(handle);
            }
        }
    }

    private Button CreateHandleButton(HandleKind kind, int index)
    {
        var icon = new Icon
        {
            Classes = { "table-handle-icon" },
            IconKey = "drag-handle",
        };
        var button = new Button
        {
            Classes = { "table-handle", kind == HandleKind.Row ? "row-handle" : "column-handle" },
            Content = icon,
            Focusable = false,
            IsVisible = false,
        };
        AutomationProperties.SetName(
            button,
            kind == HandleKind.Row ? $"Row {index + 1} actions" : $"Column {index + 1} actions");
        AutomationProperties.SetHelpText(
            button,
            kind == HandleKind.Row
                ? "Click for row actions, drag to reorder"
                : "Click for column actions, drag to reorder");
        button.AddHandler(
            PointerPressedEvent,
            (_, e) => OnHandlePointerPressed(kind, index, button, e),
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        button.AddHandler(
            PointerMovedEvent,
            (_, e) => OnHandlePointerMoved(kind, index, button, e),
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        button.AddHandler(
            PointerReleasedEvent,
            (_, e) => OnHandlePointerReleased(kind, index, button, e),
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        button.AddHandler(
            PointerCaptureLostEvent,
            (_, e) => OnHandleCaptureLost(kind, index, button, e),
            RoutingStrategies.Direct,
            handledEventsToo: true);
        PART_HandleLayer.Children.Add(button);
        return button;
    }

    private void UpdateResponsiveMode()
    {
        var mobile = _touchMode || (Bounds.Width > 0d && Bounds.Width <= MobileBreakpoint);
        if (_mobile == mobile)
        {
            return;
        }

        _mobile = mobile;
        Classes.Set("table-mobile", mobile);
        UpdateHandleOverlay();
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
        var hasActive = false;
        var row = 0;
        var column = 0;
        if (selectionPath.HasValue &&
            editor.TryGetSelectedTablePosition(out var position) &&
            position.TablePath == viewModel.Path)
        {
            row = position.Row;
            column = position.Column;
            hasActive = true;
        }

        _hasActiveCell = hasActive;
        _activeRow = row;
        _activeColumn = column;

        var hasHandleSelection = viewModel.SelectedRow.HasValue || viewModel.SelectedColumn.HasValue;
        foreach (var cellView in this.GetVisualDescendants().OfType<TableCellView>())
        {
            if (cellView.DataContext is not TableCellBlockViewModel cell)
            {
                continue;
            }

            var isActive = hasActive && !hasHandleSelection && cell.Row == row && cell.Column == column;
            cellView.Classes.Set("active", isActive);
        }

        UpdateHandleOverlay();
    }

    private void UpdateHandleOverlay()
    {
        if (!_isAttached || _viewModel is null)
        {
            return;
        }

        if (!TryComputeGeometry())
        {
            HideHandles();
            PART_SelectionOutline.IsVisible = false;
            PART_InsertIndicator.IsVisible = false;
            PART_SelectionDot.IsVisible = false;
            PART_MobileToolbar.IsVisible = false;
            PART_DragGhost.IsVisible = false;
            return;
        }

        EnsureHandleButtons();
        PositionHandles();
        UpdateSelectionOutline();
        UpdateSelectionDot();
        UpdateMobileToolbar();
        UpdateDragVisuals();
        UpdateHandleClasses();
    }

    private void HideHandles()
    {
        foreach (var handle in _rowHandles)
        {
            if (handle is not null)
            {
                handle.IsVisible = false;
            }
        }

        foreach (var handle in _columnHandles)
        {
            if (handle is not null)
            {
                handle.IsVisible = false;
            }
        }
    }

    private void PositionHandles()
    {
        var rowWidth = _mobile
            ? ResourceDouble("UnieditorTableHandleTouchWidth", 32d)
            : ResourceDouble("UnieditorTableHandleWidth", 18d);
        var rowHeight = _mobile
            ? ResourceDouble("UnieditorTableHandleTouchHeight", 36d)
            : ResourceDouble("UnieditorTableHandleHeight", 24d);
        var columnWidth = _mobile
            ? ResourceDouble("UnieditorTableColumnHandleTouchWidth", 36d)
            : ResourceDouble("UnieditorTableColumnHandleWidth", 24d);
        var columnHeight = _mobile
            ? ResourceDouble("UnieditorTableColumnHandleTouchHeight", 32d)
            : ResourceDouble("UnieditorTableColumnHandleHeight", 18d);
        var viewWidth = Bounds.Width;
        var viewHeight = Bounds.Height;

        _rowHandleRects = new Rect[_rowHandles.Length];
        for (var row = 0; row < _rowHandles.Length; row++)
        {
            var bounds = row < _rowBoundsInView.Length ? _rowBoundsInView[row] : default;
            var centerY = bounds.Top + bounds.Height / 2d;
            var x = ClampHandleAxis(_tableBoundsInView.Left - rowWidth / 2d, rowWidth, viewWidth);
            var y = ClampHandleAxis(centerY - rowHeight / 2d, rowHeight, viewHeight);
            _rowHandleRects[row] = new Rect(x, y, rowWidth, rowHeight);
            var button = _rowHandles[row];
            if (button is not null)
            {
                button.Width = rowWidth;
                button.Height = rowHeight;
                Canvas.SetLeft(button, x);
                Canvas.SetTop(button, y);
            }
        }

        _columnHandleRects = new Rect[_columnHandles.Length];
        for (var column = 0; column < _columnHandles.Length; column++)
        {
            var bounds = column < _columnBoundsInView.Length ? _columnBoundsInView[column] : default;
            var centerX = bounds.Left + bounds.Width / 2d;
            var x = ClampHandleAxis(centerX - columnWidth / 2d, columnWidth, viewWidth);
            var y = ClampHandleAxis(_tableBoundsInView.Top - columnHeight / 2d, columnHeight, viewHeight);
            _columnHandleRects[column] = new Rect(x, y, columnWidth, columnHeight);
            var button = _columnHandles[column];
            if (button is not null)
            {
                button.Width = columnWidth;
                button.Height = columnHeight;
                Canvas.SetLeft(button, x);
                Canvas.SetTop(button, y);
            }
        }
    }

    private void UpdateHandleClasses()
    {
        var selectedRow = _viewModel?.SelectedRow;
        var selectedColumn = _viewModel?.SelectedColumn;
        var rows = _rowHandles.Length;
        for (var row = 0; row < rows; row++)
        {
            var button = _rowHandles[row];
            if (button is null)
            {
                continue;
            }

            var isHovered = _hoveredHandle is { Kind: HandleKind.Row } hover && hover.Index == row;
            var isDragging = _isHandleDragging && _dragIsRow && _dragFromIndex == row;
            var isPressed = _pressedHandle is { Kind: HandleKind.Row } pressed && pressed.Index == row;
            var isActiveRow = _mobile && _hasActiveCell && _activeRow == row;
            var selected = selectedRow == row;
            var visible = selected || isDragging || isPressed || (isHovered && !_mobile) ||
                (isActiveRow && _mobile) ||
                (isHovered && _mobile && _touchMode);
            if (_isHandleDragging && _dragIsRow)
            {
                visible = row == _dragFromIndex;
            }

            button.IsVisible = visible;
            button.Classes.Set("active", selected || isDragging || isPressed);
            button.Classes.Set("hovered", isHovered);
            button.Classes.Set("active-cell-handle", isActiveRow && !selected);
        }

        var columns = _columnHandles.Length;
        for (var column = 0; column < columns; column++)
        {
            var button = _columnHandles[column];
            if (button is null)
            {
                continue;
            }

            var isHovered = _hoveredHandle is { Kind: HandleKind.Column } hover && hover.Index == column;
            var isDragging = _isHandleDragging && !_dragIsRow && _dragFromIndex == column;
            var isPressed = _pressedHandle is { Kind: HandleKind.Column } pressed && pressed.Index == column;
            var isActiveColumn = _mobile && _hasActiveCell && _activeColumn == column;
            var selected = selectedColumn == column;
            var visible = selected || isDragging || isPressed || (isHovered && !_mobile) ||
                (isActiveColumn && _mobile) ||
                (isHovered && _mobile && _touchMode);
            if (_isHandleDragging && !_dragIsRow)
            {
                visible = column == _dragFromIndex;
            }

            button.IsVisible = visible;
            button.Classes.Set("active", selected || isDragging || isPressed);
            button.Classes.Set("hovered", isHovered);
            button.Classes.Set("active-cell-handle", isActiveColumn && !selected);
        }
    }

    private void UpdateSelectionOutline()
    {
        Rect? outline = null;
        var selectedRow = _viewModel?.SelectedRow;
        var selectedColumn = _viewModel?.SelectedColumn;
        if (selectedRow is int row && row >= 0 && row < _rowBoundsInView.Length)
        {
            outline = _rowBoundsInView[row];
        }
        else if (selectedColumn is int column && column >= 0 && column < _columnBoundsInView.Length)
        {
            outline = _columnBoundsInView[column];
        }

        if (outline is not { Width: > 0d, Height: > 0d } rect)
        {
            PART_SelectionOutline.IsVisible = false;
            return;
        }

        PART_SelectionOutline.IsVisible = true;
        Canvas.SetLeft(PART_SelectionOutline, rect.X);
        Canvas.SetTop(PART_SelectionOutline, rect.Y);
        PART_SelectionOutline.Width = rect.Width;
        PART_SelectionOutline.Height = rect.Height;
    }

    private void UpdateSelectionDot()
    {
        if (!_mobile || _viewModel is null)
        {
            PART_SelectionDot.IsVisible = false;
            return;
        }

        Rect? bounds = null;
        if (_viewModel.SelectedRow is int selectedRow &&
            selectedRow >= 0 &&
            selectedRow < _rowBoundsInView.Length)
        {
            bounds = _rowBoundsInView[selectedRow];
        }
        else if (_viewModel.SelectedColumn is int selectedColumn &&
            selectedColumn >= 0 &&
            selectedColumn < _columnBoundsInView.Length)
        {
            bounds = _columnBoundsInView[selectedColumn];
        }
        else if (_hasActiveCell &&
            _activeRow >= 0 &&
            _activeRow < _rowBoundsInView.Length &&
            _activeColumn >= 0 &&
            _activeColumn < _columnBoundsInView.Length)
        {
            var column = _columnBoundsInView[_activeColumn];
            var row = _rowBoundsInView[_activeRow];
            bounds = new Rect(column.X, row.Y, column.Width, row.Height);
        }

        if (bounds is not { Width: > 0d, Height: > 0d } rect)
        {
            PART_SelectionDot.IsVisible = false;
            return;
        }

        var size = ResourceDouble("UnieditorTableSelectionDotSize", 10d);
        PART_SelectionDot.IsVisible = true;
        PART_SelectionDot.Width = size;
        PART_SelectionDot.Height = size;
        Canvas.SetLeft(PART_SelectionDot, rect.Right - size / 2d);
        Canvas.SetTop(PART_SelectionDot, rect.Bottom - size / 2d);
    }

    private void UpdateMobileToolbar()
    {
        var show = _mobile &&
            _viewModel is not null &&
            _viewModel.HasCells &&
            (_hasActiveCell || _viewModel.SelectedRow.HasValue || _viewModel.SelectedColumn.HasValue);
        PART_MobileToolbar.IsVisible = show;
        if (!show)
        {
            return;
        }

        PART_FitToWidthButton.IsEnabled = CanEditTable();
        UpdateCellEditableButton();
        PART_MoreButton.Classes.Set("active", IsActionSheetOpen && _sheetTarget == TableActionTarget.Table);
        PART_MobileToolbar.Measure(Size.Infinity);
        var width = PART_MobileToolbar.DesiredSize.Width;
        if (!double.IsFinite(width) || width <= 0d)
        {
            width = ResourceDouble("UnieditorTableMobileToolbarButtonSize", 32d) * 3d +
                ResourceDouble("UnieditorTableMobileToolbarSpacing", 2d) * 2d +
                ResourceDouble("UnieditorTableMobileToolbarPadding", 2d) * 2d;
        }

        var height = PART_MobileToolbar.DesiredSize.Height;
        if (!double.IsFinite(height) || height <= 0d)
        {
            height = ResourceDouble("UnieditorTableMobileToolbarHeight", 36d);
        }

        var right = Math.Min(_tableBoundsInView.Right, Bounds.Width - EdgeInset);
        var x = ClampHandleAxis(right - width, width, Bounds.Width);
        var y = ClampHandleAxis(_tableBoundsInView.Top - height - 6d, height, Bounds.Height);
        Canvas.SetLeft(PART_MobileToolbar, x);
        Canvas.SetTop(PART_MobileToolbar, y);
    }

    private void UpdateCellEditableButton()
    {
        var table = _viewModel;
        var cell = _hasActiveCell && table is not null
            ? table.CellAt(_activeRow, _activeColumn)
            : null;
        PART_CellEditableButton.IsVisible = cell is not null;
        PART_CellEditableButton.IsEnabled =
            table is not null &&
            cell is not null &&
            table.Editor.IsEditable;
        var editable = cell is not null && cell.IsContentEditable;
        PART_CellEditableIcon.IconKey = editable ? "pencil" : "pencil-off";
        var name = editable
            ? "Cell editable: on"
            : "Cell editable: off";
        AutomationProperties.SetName(PART_CellEditableButton, name);
        ToolTip.SetTip(PART_CellEditableButton, name);
        PART_CellEditableButton.Classes.Set("cell-editable-on", editable);
        PART_CellEditableButton.Classes.Set("cell-editable-off", cell is not null && !editable);
    }

    private void OnCellEditableClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var table = _viewModel;
        var editor = table?.Editor;
        if (table is null || editor is null || !editor.IsEditable || !_hasActiveCell)
        {
            return;
        }

        var cell = table.CellAt(_activeRow, _activeColumn);
        if (cell is null)
        {
            return;
        }

        editor.ToggleTableCellContentEditable(table.Path, _activeRow, _activeColumn);
        UpdateMobileToolbar();
        UpdateHandleOverlay();
        RestoreEditorFocus();
    }

    private void OnTableViewContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (!_isAttached || _viewModel is not { } table || table.Editor is not { } editor)
        {
            return;
        }

        var cell = FindCellView(e.Source as Visual)?.DataContext as TableCellBlockViewModel;
        if (cell is null && e.TryGetPosition(this, out var position))
        {
            cell = FindCellAtPoint(position);
        }

        if (cell is null)
        {
            return;
        }

        var index = TableActionCatalog.CellIndex(table, cell);
        if (IsActionMenuOpen && _menuTarget == TableActionTarget.Cell && _menuIndex == index)
        {
            e.Handled = true;
            return;
        }

        var anchor = new Rect(_tableBoundsInView.Left, _tableBoundsInView.Top, 1d, 1d);
        if (e.TryGetPosition(this, out var pointerPosition))
        {
            anchor = new Rect(pointerPosition, new Size(1d, 1d));
        }
        else if (FindCellView(e.Source as Visual) is { } cellView)
        {
            var origin = cellView.TranslatePoint(default, this) ?? new Point(_tableBoundsInView.Left, _tableBoundsInView.Top);
            anchor = new Rect(origin, cellView.Bounds.Size);
        }

        OpenActionMenu(editor, table, TableActionTarget.Cell, index, anchor);
        e.Handled = true;
    }

    private static TableCellView? FindCellView(Visual? source)
    {
        for (var current = source; current is not null; current = current.GetVisualParent())
        {
            if (current is TableCellView cellView)
            {
                return cellView;
            }
        }

        return null;
    }

    private TableCellBlockViewModel? FindCellAtPointer(PointerPressedEventArgs e, Point pointInView)
    {
        if (FindCellView(e.Source as Visual)?.DataContext is TableCellBlockViewModel fromView)
        {
            return fromView;
        }

        return FindCellAtPoint(pointInView);
    }

    private TableCellBlockViewModel? FindCellAtPoint(Point pointInView)
    {
        var panel = _panel;
        var table = _viewModel;
        if (panel is null ||
            table is null ||
            !_tableBoundsInView.Contains(pointInView) ||
            this.TranslatePoint(pointInView, panel) is not { } panelPoint ||
            !panel.TryGetColumnAtX(panelPoint.X, out var column) ||
            !panel.TryGetRowAtY(panelPoint.Y, out var row))
        {
            return null;
        }

        return table.CellAt(row, column);
    }

    private void UpdateDragVisuals()
    {
        if (!_isHandleDragging || !_hasPointerViewPoint || _panel is null)
        {
            PART_DragGhost.IsVisible = false;
            PART_InsertIndicator.IsVisible = false;
            return;
        }

        var thickness = ResourceDouble("UnieditorTableInsertIndicatorThickness", 2d);
        var showIndicator = _dragTargetIndex != _dragFromIndex;
        if (showIndicator && _viewModel is not null)
        {
            if (_dragIsRow)
            {
                var y = _tableBoundsInView.Top + _panel.GetRowInsertionCoordinate(_dragInsertionIndex);
                PART_InsertIndicator.Classes.Set("row-insert", true);
                PART_InsertIndicator.Classes.Set("column-insert", false);
                PART_InsertIndicator.IsVisible = true;
                PART_InsertIndicator.Width = Math.Max(1d, _tableBoundsInView.Width);
                PART_InsertIndicator.Height = thickness;
                Canvas.SetLeft(PART_InsertIndicator, _tableBoundsInView.Left);
                Canvas.SetTop(PART_InsertIndicator, y - thickness / 2d);
            }
            else
            {
                var x = _tableBoundsInView.Left + _panel.GetColumnInsertionCoordinate(_dragInsertionIndex);
                PART_InsertIndicator.Classes.Set("row-insert", false);
                PART_InsertIndicator.Classes.Set("column-insert", true);
                PART_InsertIndicator.IsVisible = true;
                PART_InsertIndicator.Width = thickness;
                PART_InsertIndicator.Height = Math.Max(1d, _tableBoundsInView.Height);
                Canvas.SetLeft(PART_InsertIndicator, x - thickness / 2d);
                Canvas.SetTop(PART_InsertIndicator, _tableBoundsInView.Top);
            }
        }
        else
        {
            PART_InsertIndicator.IsVisible = false;
        }

        PART_DragGhostText.Text = _dragIsRow
            ? $"Row {_dragFromIndex + 1}"
            : $"Column {_dragFromIndex + 1}";
        PART_DragGhost.IsVisible = true;
        PART_DragGhost.Measure(Size.Infinity);
        var ghostWidth = PART_DragGhost.DesiredSize.Width;
        var ghostHeight = PART_DragGhost.DesiredSize.Height;
        if (!double.IsFinite(ghostWidth) || ghostWidth <= 0d)
        {
            ghostWidth = 70d;
        }

        if (!double.IsFinite(ghostHeight) || ghostHeight <= 0d)
        {
            ghostHeight = 24d;
        }

        var ghostX = ClampHandleAxis(_lastPointerViewPoint.X + 12d, ghostWidth, Bounds.Width);
        var ghostY = ClampHandleAxis(_lastPointerViewPoint.Y + 12d, ghostHeight, Bounds.Height);
        Canvas.SetLeft(PART_DragGhost, ghostX);
        Canvas.SetTop(PART_DragGhost, ghostY);
    }

    private void OnTableViewPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!_isAttached)
        {
            return;
        }

        if (e.Pointer.Type == PointerType.Touch)
        {
            if (!_touchMode)
            {
                _touchMode = true;
                UpdateResponsiveMode();
            }
        }
        else if (_touchMode)
        {
            _touchMode = false;
            UpdateResponsiveMode();
        }

        var pointerPoint = e.GetPosition(this);
        _hasPointerViewPoint = true;
        _lastPointerViewPoint = pointerPoint;
        if (_pressedHandle is not null || _isHandleDragging)
        {
            return;
        }

        if (e.Source is Visual source &&
            (HasAncestorWithClass<Button>(source, "table-handle") ||
                HasAncestorWithClass<Button>(source, "table-mobile-toolbar-button")))
        {
            return;
        }

        var currentPoint = e.GetCurrentPoint(this);
        if (e.Pointer.Type != PointerType.Touch &&
            (currentPoint.Properties.IsRightButtonPressed ||
                currentPoint.Properties.PointerUpdateKind == PointerUpdateKind.RightButtonPressed))
        {
            if (_viewModel is { } cellTable &&
                cellTable.Editor is { } cellEditor &&
                FindCellAtPointer(e, pointerPoint) is { } cell)
            {
                OpenActionMenu(
                    cellEditor,
                    cellTable,
                    TableActionTarget.Cell,
                    TableActionCatalog.CellIndex(cellTable, cell),
                    new Rect(pointerPoint, new Size(1d, 1d)));
                e.Handled = true;
            }

            return;
        }

        if (_viewModel is { } viewModel &&
            (viewModel.SelectedRow.HasValue || viewModel.SelectedColumn.HasValue))
        {
            viewModel.ClearSelection();
            UpdateHandleOverlay();
        }
    }

    private void OnTableViewPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_isAttached)
        {
            return;
        }

        if (_pressedHandle is not null &&
            _pressedHandleButton is not null &&
            ReferenceEquals(e.Pointer, _pressedPointer))
        {
            var pressedPoint = e.GetPosition(this);
            _lastPointerViewPoint = pressedPoint;
            _hasPointerViewPoint = true;
            if (_isHandleDragging)
            {
                UpdateHandleDrag(pressedPoint);
                e.Handled = true;
                return;
            }

            var pdx = pressedPoint.X - _pressOrigin.X;
            var pdy = pressedPoint.Y - _pressOrigin.Y;
            if (Math.Sqrt(pdx * pdx + pdy * pdy) > HandleDragThreshold)
            {
                _handleMoved = true;
                if (CanEditTable())
                {
                    StartHandleDrag(pressedPoint);
                    e.Handled = true;
                }
            }

            return;
        }

        if (e.Pointer.Type == PointerType.Touch)
        {
            if (!_touchMode)
            {
                _touchMode = true;
                UpdateResponsiveMode();
            }

            _hasPointerViewPoint = true;
            _lastPointerViewPoint = e.GetPosition(this);
            return;
        }

        if (_touchMode)
        {
            _touchMode = false;
            UpdateResponsiveMode();
        }

        if (_isHandleDragging || _pressedHandle is not null)
        {
            return;
        }

        var point = e.GetPosition(this);
        _hasPointerViewPoint = true;
        _lastPointerViewPoint = point;
        var hovered = HitTestHandle(point) ?? HitTestHoverBands(point);
        if (!Nullable.Equals(hovered, _hoveredHandle))
        {
            _hoveredHandle = hovered;
            UpdateHandleOverlay();
        }
    }

    private void OnTableViewPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_isAttached ||
            _pressedHandle is null ||
            _pressedHandleButton is null ||
            !ReferenceEquals(e.Pointer, _pressedPointer))
        {
            return;
        }

        e.Handled = true;
        CompleteHandleInteraction(_pressedHandleButton, e, e.GetPosition(this));
    }

    private void OnHandlePointerPressed(
        HandleKind kind,
        int index,
        Button button,
        PointerPressedEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        var current = e.GetCurrentPoint(button);
        if (!current.Properties.IsLeftButtonPressed && e.Pointer.Type != PointerType.Touch)
        {
            return;
        }

        e.Handled = true;
        if (IsActionMenuOpen)
        {
            CloseActionMenu(clearSelection: false, focusEditor: false);
        }

        if (IsActionSheetOpen)
        {
            CloseActionSheet(clearSelection: false, focusEditor: false);
        }

        if (_isHandleDragging)
        {
            CancelHandleInteraction(clearSelection: false, focusEditor: false);
        }

        if (e.Pointer.Type == PointerType.Touch)
        {
            _touchMode = true;
            UpdateResponsiveMode();
        }
        else if (_touchMode)
        {
            _touchMode = false;
            UpdateResponsiveMode();
        }

        _pressedHandleButton = button;
        _pressedPointer = e.Pointer;
        _pressedHandle = new HandleRef(button, kind, index);
        _hoveredHandle = _pressedHandle;
        _pressOrigin = e.GetPosition(this);
        _lastPointerViewPoint = _pressOrigin;
        _hasPointerViewPoint = true;
        _handleMoved = false;
        _handlePressWasTouch = e.Pointer.Type == PointerType.Touch;
        BeginEditorPointerInteraction();
        if (kind == HandleKind.Row)
        {
            _viewModel.SelectRow(index);
        }
        else
        {
            _viewModel.SelectColumn(index);
        }

        e.Pointer.Capture(e.Pointer.Type == PointerType.Touch ? this : button);
        UpdateHandleOverlay();
    }

    private void OnHandlePointerMoved(
        HandleKind kind,
        int index,
        Button button,
        PointerEventArgs e)
    {
        if (!ReferenceEquals(e.Pointer, _pressedPointer) ||
            !ReferenceEquals(_pressedHandleButton, button) ||
            _pressedHandle is null)
        {
            return;
        }

        e.Handled = true;
        var point = e.GetPosition(this);
        _lastPointerViewPoint = point;
        _hasPointerViewPoint = true;
        if (_isHandleDragging)
        {
            UpdateHandleDrag(point);
            return;
        }

        var dx = point.X - _pressOrigin.X;
        var dy = point.Y - _pressOrigin.Y;
        if (Math.Sqrt(dx * dx + dy * dy) <= HandleDragThreshold)
        {
            return;
        }

        _handleMoved = true;
        if (!CanEditTable())
        {
            return;
        }

        StartHandleDrag(point);
    }

    private void OnHandlePointerReleased(
        HandleKind kind,
        int index,
        Button button,
        PointerReleasedEventArgs e)
    {
        if (!ReferenceEquals(e.Pointer, _pressedPointer) ||
            !ReferenceEquals(_pressedHandleButton, button) ||
            _pressedHandle is null)
        {
            return;
        }

        e.Handled = true;
        CompleteHandleInteraction(button, e, e.GetPosition(this));
    }

    private void CompleteHandleInteraction(Button button, PointerReleasedEventArgs e, Point point)
    {
        if (_pressedHandle is not { } pressed)
        {
            return;
        }

        _completingHandleInteraction = true;
        try
        {
            _lastPointerViewPoint = point;
            _hasPointerViewPoint = true;
            var wasDragging = _isHandleDragging;
            if (wasDragging)
            {
                UpdateHandleDrag(point);
                var target = _dragTargetIndex;
                var from = _dragFromIndex;
                var wasRow = _dragIsRow;
                var editable = CanEditTable();
                EndHandleDragVisuals();
                ReleasePointerCapture(button, e.Pointer);
                _pressedHandle = null;
                _pressedHandleButton = null;
                _pressedPointer = null;
                _handleMoved = false;
                if (editable && target != from && _viewModel is not null)
                {
                    var moved = wasRow
                        ? _viewModel.Editor.MoveTableRow(_viewModel.Path, from, target)
                        : _viewModel.Editor.MoveTableColumn(_viewModel.Path, from, target);
                    if (moved)
                    {
                        if (wasRow)
                        {
                            _viewModel.SelectRow(target);
                        }
                        else
                        {
                            _viewModel.SelectColumn(target);
                        }
                    }
                }

                _hoveredHandle = new HandleRef(button, wasRow ? HandleKind.Row : HandleKind.Column, target);
                UpdateHandleOverlay();
                RestoreEditorFocus();
                return;
            }

            var movedBeyondThreshold = _handleMoved;
            ReleasePointerCapture(button, e.Pointer);
            _pressedHandle = null;
            _pressedHandleButton = null;
            _pressedPointer = null;
            _handleMoved = false;
            if (movedBeyondThreshold)
            {
                UpdateHandleOverlay();
                return;
            }

            var anchorRect = GetHandleRect(pressed.Kind == HandleKind.Row, pressed.Index) ??
                new Rect(point, new Size(0d, 0d));
            _hoveredHandle = new HandleRef(button, pressed.Kind, pressed.Index);
            UpdateHandleOverlay();
            OpenHandleAction(pressed.Kind, pressed.Index, anchorRect);
        }
        finally
        {
            _completingHandleInteraction = false;
            EndEditorPointerInteraction();
        }
    }

    private void OnHandleCaptureLost(
        HandleKind kind,
        int index,
        Button button,
        PointerCaptureLostEventArgs e)
    {
        if (!ReferenceEquals(_pressedHandleButton, button) ||
            _completingHandleInteraction ||
            ReferenceEquals(e.Pointer.Captured, this))
        {
            return;
        }

        ResetHandlePressState();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_completingHandleInteraction ||
            _pressedHandle is null ||
            !ReferenceEquals(e.Pointer, _pressedPointer))
        {
            return;
        }

        ResetHandlePressState();
    }

    private void ResetHandlePressState()
    {
        if (_isHandleDragging)
        {
            EndHandleDragVisuals();
        }

        _pressedHandle = null;
        _pressedHandleButton = null;
        _pressedPointer = null;
        _handleMoved = false;
        if (_isAttached)
        {
            UpdateHandleOverlay();
        }

        EndEditorPointerInteraction();
    }

    private void StartHandleDrag(Point point)
    {
        if (_pressedHandle is not { } pressed)
        {
            return;
        }

        _isHandleDragging = true;
        _dragIsRow = pressed.Kind == HandleKind.Row;
        _dragFromIndex = pressed.Index;
        _dragTargetIndex = pressed.Index;
        _dragInsertionIndex = pressed.Index;
        _hoveredHandle = pressed;
        if (_pressedHandleButton is not null)
        {
            _pressedHandleButton.Cursor = EditorCursors.Grabbing;
        }

        UpdateHandleDrag(point);
        UpdateHandleOverlay();
    }

    private void UpdateHandleDrag(Point point)
    {
        if (!_isHandleDragging || _panel is null || _viewModel is null)
        {
            return;
        }

        _lastPointerViewPoint = point;
        _hasPointerViewPoint = true;
        var x = point.X - _tableBoundsInView.Left;
        var y = point.Y - _tableBoundsInView.Top;
        if (_dragIsRow)
        {
            var rows = _viewModel.Rows;
            var insertion = _panel.GetRowInsertionIndex(y);
            _dragInsertionIndex = Math.Clamp(insertion, 0, rows);
            var target = _dragInsertionIndex > _dragFromIndex
                ? _dragInsertionIndex - 1
                : _dragInsertionIndex;
            _dragTargetIndex = Math.Clamp(target, 0, Math.Max(0, rows - 1));
        }
        else
        {
            var columns = _viewModel.Columns;
            var insertion = _panel.GetColumnInsertionIndex(x);
            _dragInsertionIndex = Math.Clamp(insertion, 0, columns);
            var target = _dragInsertionIndex > _dragFromIndex
                ? _dragInsertionIndex - 1
                : _dragInsertionIndex;
            _dragTargetIndex = Math.Clamp(target, 0, Math.Max(0, columns - 1));
        }

        UpdateHandleOverlay();
    }

    private void EndHandleDragVisuals()
    {
        _isHandleDragging = false;
        if (_pressedHandleButton is not null)
        {
            _pressedHandleButton.ClearValue(CursorProperty);
        }

        PART_DragGhost.IsVisible = false;
        PART_InsertIndicator.IsVisible = false;
    }

    private void CancelHandleInteraction(bool clearSelection, bool focusEditor)
    {
        if (_isHandleDragging)
        {
            EndHandleDragVisuals();
        }

        if (_pressedHandleButton is not null)
        {
            ReleasePointerCapture(_pressedHandleButton, _pressedPointer);
        }

        _pressedHandle = null;
        _pressedHandleButton = null;
        _pressedPointer = null;
        _handleMoved = false;
        _hoveredHandle = null;
        EndEditorPointerInteraction();
        if (clearSelection)
        {
            _viewModel?.ClearSelection();
        }

        if (_isAttached)
        {
            UpdateHandleOverlay();
        }

        if (focusEditor)
        {
            RestoreEditorFocus();
        }
    }

    private static void ReleasePointerCapture(Button button, IPointer? pointer)
    {
        _ = button;
        if (pointer?.Captured is not null)
        {
            pointer.Capture(null);
        }
    }

    private void OpenHandleAction(HandleKind kind, int index, Rect anchorRectInView)
    {
        var table = _viewModel;
        var editor = table?.Editor;
        if (table is null || editor is null)
        {
            return;
        }

        var target = kind == HandleKind.Row ? TableActionTarget.Row : TableActionTarget.Column;
        if (_mobile || _touchMode || _handlePressWasTouch)
        {
            OpenActionSheet(editor, table, target, index, anchorRectInView);
        }
        else
        {
            OpenActionMenu(editor, table, target, index, anchorRectInView);
        }
    }

    private void OpenActionMenu(
        EditorViewModel editor,
        TableBlockViewModel table,
        TableActionTarget target,
        int index,
        Rect anchorRectInView)
    {
        if (IsActionSheetOpen)
        {
            CloseActionSheet(clearSelection: false, focusEditor: false);
        }

        _menuTarget = target;
        _menuIndex = index;
        _menuAnchorRectInView = anchorRectInView;
        PART_ActionMenuView.Open(editor, table, target, index);
        UpdateActionMenuConstraints();
        PART_ActionMenuPopup.IsOpen = true;
        _menuIsOpen = true;
        UpdateHandleOverlay();
    }

    private void OpenActionSheet(
        EditorViewModel editor,
        TableBlockViewModel table,
        TableActionTarget target,
        int index,
        Rect anchorRectInView)
    {
        if (IsActionMenuOpen)
        {
            CloseActionMenu(clearSelection: false, focusEditor: false);
        }

        _sheetTarget = target;
        _sheetIndex = index;
        PART_ActionSheetView.Open(editor, table, target, index);
        UpdateActionSheetLayout();
        PART_ActionSheetPopup.IsOpen = true;
        _sheetIsOpen = true;
        UpdateHandleOverlay();
    }

    private void CloseActionMenu(bool clearSelection, bool focusEditor)
    {
        if (!PART_ActionMenuPopup.IsOpen && !_menuIsOpen)
        {
            if (clearSelection)
            {
                _viewModel?.ClearSelection();
            }

            if (focusEditor)
            {
                RestoreEditorFocus();
            }

            return;
        }

        _menuIsOpen = false;
        PART_ActionMenuPopup.IsOpen = false;
        PART_ActionMenuView.Close();
        if (clearSelection && _pressedHandle is null)
        {
            _viewModel?.ClearSelection();
        }

        if (_isAttached)
        {
            UpdateHandleOverlay();
        }

        if (focusEditor)
        {
            RestoreEditorFocus();
        }
    }

    private void CloseActionSheet(bool clearSelection, bool focusEditor)
    {
        if (!PART_ActionSheetPopup.IsOpen && !_sheetIsOpen)
        {
            if (clearSelection)
            {
                _viewModel?.ClearSelection();
            }

            if (focusEditor)
            {
                RestoreEditorFocus();
            }

            return;
        }

        _sheetIsOpen = false;
        PART_ActionSheetPopup.IsOpen = false;
        PART_ActionSheetView.Close();
        if (clearSelection && _pressedHandle is null)
        {
            _viewModel?.ClearSelection();
        }

        if (_isAttached)
        {
            UpdateHandleOverlay();
        }

        if (focusEditor)
        {
            RestoreEditorFocus();
        }
    }

    private void OnActionMenuApplied(object? sender, EventArgs e)
    {
        CloseActionMenu(clearSelection: true, focusEditor: true);
    }

    private void OnActionMenuDismissRequested(object? sender, EventArgs e)
    {
        CloseActionMenu(clearSelection: true, focusEditor: true);
    }

    private void OnActionSheetApplied(object? sender, EventArgs e)
    {
        CloseActionSheet(clearSelection: true, focusEditor: true);
    }

    private void OnActionSheetDismissRequested(object? sender, EventArgs e)
    {
        CloseActionSheet(clearSelection: true, focusEditor: true);
    }

    private void OnActionMenuPopupOpened(object? sender, EventArgs e)
    {
        _menuIsOpen = true;
        UpdateActionMenuConstraints();
        UpdateActionMenuPosition(useActualSize: true);
        PART_ActionMenuView.FocusSearch();
    }

    private void OnActionMenuPopupClosed(object? sender, EventArgs e)
    {
        _menuIsOpen = false;
        PART_ActionMenuView.Close();
        if (_pressedHandle is null && !_isHandleDragging)
        {
            _viewModel?.ClearSelection();
        }

        if (_isAttached)
        {
            UpdateHandleOverlay();
        }
    }

    private void OnActionSheetPopupOpened(object? sender, EventArgs e)
    {
        _sheetIsOpen = true;
        UpdateActionSheetLayout();
    }

    private void OnActionSheetPopupClosed(object? sender, EventArgs e)
    {
        _sheetIsOpen = false;
        PART_ActionSheetView.Close();
        if (_pressedHandle is null && !_isHandleDragging)
        {
            _viewModel?.ClearSelection();
        }

        if (_isAttached)
        {
            UpdateHandleOverlay();
        }
    }

    private void OnFitToWidthClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var table = _viewModel;
        var editor = table?.Editor;
        if (table is null || editor is null || !CanEditTable())
        {
            return;
        }

        var border = PART_Frame.BorderThickness.Left + PART_Frame.BorderThickness.Right;
        var available = PART_Scroll.Bounds.Width;
        if (!double.IsFinite(available) || available <= 0d)
        {
            available = Bounds.Width - PART_Frame.Margin.Left - PART_Frame.Margin.Right - border;
        }

        if (!double.IsFinite(available) || available <= 0d)
        {
            return;
        }

        var gap = _panel?.Gap ?? 1d;
        if (!double.IsFinite(gap) || gap < 0d)
        {
            gap = 1d;
        }

        editor.FitTableColumnsToWidth(table.Path, available, gap);
        UpdateHandleOverlay();
        RestoreEditorFocus();
    }

    private void OnMoreButtonClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var table = _viewModel;
        var editor = table?.Editor;
        if (table is null || editor is null)
        {
            return;
        }

        var rectInView = PART_MobileToolbar.Bounds;
        OpenActionSheet(
            editor,
            table,
            TableActionTarget.Table,
            0,
            new Rect(Canvas.GetLeft(PART_MobileToolbar), Canvas.GetTop(PART_MobileToolbar), rectInView.Width, rectInView.Height));
    }

    private Size GetViewportSize()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is not null)
        {
            var client = topLevel.ClientSize;
            if (client.Width > 0d && client.Height > 0d)
            {
                return client;
            }

            if (topLevel.Bounds.Width > 0d && topLevel.Bounds.Height > 0d)
            {
                return topLevel.Bounds.Size;
            }
        }

        return new Size(Math.Max(1d, Bounds.Width), Math.Max(1d, Bounds.Height));
    }

    private void UpdateActionMenuConstraints()
    {
        var viewport = GetViewportSize();
        var maxWidth = Math.Max(120d, viewport.Width - ViewportInset * 2d);
        var maxHeight = Math.Max(120d, viewport.Height - ViewportInset * 2d);
        var tokenWidth = ResourceDouble("UnieditorTableActionMenuWidth", 264d);
        var width = Math.Min(tokenWidth, maxWidth);
        PART_ActionMenuView.Width = width;
        PART_ActionMenuView.MaxWidth = maxWidth;
        PART_ActionMenuView.MaxHeight = maxHeight;
        PART_ActionMenuView.MenuSurface.Width = width;
        PART_ActionMenuView.MenuSurface.MaxWidth = maxWidth;
        PART_ActionMenuView.MenuSurface.MaxHeight = maxHeight;
    }

    private void UpdateActionMenuPosition(bool useActualSize)
    {
        if (!_menuIsOpen && !PART_ActionMenuPopup.IsOpen)
        {
            return;
        }

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            return;
        }

        var viewport = GetViewportSize();
        var menuSize = PART_ActionMenuView.Bounds.Size;
        if (!useActualSize || menuSize.Width <= 0d || menuSize.Height <= 0d)
        {
            PART_ActionMenuView.Measure(new Size(viewport.Width, viewport.Height));
            menuSize = PART_ActionMenuView.DesiredSize;
        }

        var menuWidth = Math.Max(1d, menuSize.Width);
        var menuHeight = Math.Max(1d, menuSize.Height);
        var viewOrigin = this.TranslatePoint(default, topLevel) ?? default;
        var anchor = new Rect(
            viewOrigin.X + _menuAnchorRectInView.X,
            viewOrigin.Y + _menuAnchorRectInView.Y,
            _menuAnchorRectInView.Width,
            _menuAnchorRectInView.Height);
        double x;
        double y;
        if (_menuTarget == TableActionTarget.Row)
        {
            x = anchor.Right + MenuGap;
            y = anchor.Top - 4d;
            if (x + menuWidth > viewport.Width - ViewportInset)
            {
                x = anchor.Left - MenuGap - menuWidth;
            }
        }
        else if (_menuTarget == TableActionTarget.Cell)
        {
            x = anchor.Left;
            y = anchor.Bottom + MenuGap;
            if (x + menuWidth > viewport.Width - ViewportInset)
            {
                x = anchor.Right - menuWidth;
            }

            if (y + menuHeight > viewport.Height - ViewportInset)
            {
                y = anchor.Top - MenuGap - menuHeight;
            }
        }
        else
        {
            x = anchor.Left - 4d;
            y = anchor.Bottom + MenuGap;
        }

        x = ClampMenuAxis(x, menuWidth, ViewportInset, viewport.Width - ViewportInset);
        y = ClampMenuAxis(y, menuHeight, ViewportInset, viewport.Height - ViewportInset);
        PositionPopupAnchor(x - viewOrigin.X, y - viewOrigin.Y);
    }

    private void PositionPopupAnchor(double viewX, double viewY)
    {
        Canvas.SetLeft(PART_PopupAnchor, viewX);
        Canvas.SetTop(PART_PopupAnchor, viewY - PART_PopupAnchor.Height);
    }

    private void UpdateActionSheetLayout()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            return;
        }

        var viewport = GetViewportSize();
        PART_ActionSheetView.Width = viewport.Width;
        PART_ActionSheetView.Height = viewport.Height;
        PART_ActionSheetPopup.Width = viewport.Width;
        PART_ActionSheetPopup.Height = viewport.Height;
        var viewOrigin = this.TranslatePoint(default, topLevel) ?? default;
        PositionPopupAnchor(-viewOrigin.X, -viewOrigin.Y);
    }

    private static double ClampMenuAxis(double position, double size, double min, double max)
    {
        var upper = Math.Max(min, max - size);
        return Math.Clamp(position, min, upper);
    }

    private double ClampHandleAxis(double position, double size, double viewSize)
    {
        if (!double.IsFinite(position))
        {
            position = 0d;
        }

        if (!double.IsFinite(size) || size <= 0d)
        {
            size = 0d;
        }

        if (!double.IsFinite(viewSize) || viewSize <= 0d)
        {
            return EdgeInset;
        }

        var max = Math.Max(EdgeInset, viewSize - size - EdgeInset);
        return Math.Clamp(position, EdgeInset, max);
    }

    private HandleRef? HitTestHandle(Point point)
    {
        for (var row = 0; row < _rowHandleRects.Length; row++)
        {
            if (_rowHandleRects[row].Contains(point))
            {
                return new HandleRef(_rowHandles[row], HandleKind.Row, row);
            }
        }

        for (var column = 0; column < _columnHandleRects.Length; column++)
        {
            if (_columnHandleRects[column].Contains(point))
            {
                return new HandleRef(_columnHandles[column], HandleKind.Column, column);
            }
        }

        return null;
    }

    private HandleRef? HitTestHoverBands(Point point)
    {
        if (_panel is null ||
            _viewModel is null ||
            _viewModel.Cells.Count == 0 ||
            _tableBoundsInView.Width <= 0d ||
            _tableBoundsInView.Height <= 0d)
        {
            return null;
        }

        var tableLeft = _tableBoundsInView.Left;
        var tableTop = _tableBoundsInView.Top;
        var rowEdgeX = Math.Clamp(tableLeft, EdgeInset, Math.Max(EdgeInset, Bounds.Width - EdgeInset));
        var rowBand = point.X >= rowEdgeX - HoverBand &&
            point.X <= rowEdgeX + HandleInnerBand &&
            point.Y >= tableTop &&
            point.Y <= _tableBoundsInView.Bottom;
        var columnBand = point.Y >= tableTop - HoverBand &&
            point.Y <= tableTop + 28d &&
            point.X >= Math.Max(0d, tableLeft) &&
            point.X <= Math.Min(Bounds.Width, _tableBoundsInView.Right);
        if (rowBand && columnBand)
        {
            if (Math.Abs(point.Y - tableTop) <= Math.Abs(point.X - rowEdgeX))
            {
                rowBand = false;
            }
            else
            {
                columnBand = false;
            }
        }

        if (columnBand && _panel.TryGetColumnAtX(point.X - tableLeft, out var column) &&
            column >= 0 && column < _columnHandles.Length)
        {
            return new HandleRef(_columnHandles[column], HandleKind.Column, column);
        }

        if (rowBand && _panel.TryGetRowAtY(point.Y - tableTop, out var row) &&
            row >= 0 && row < _rowHandles.Length)
        {
            return new HandleRef(_rowHandles[row], HandleKind.Row, row);
        }

        return null;
    }

    private double ResourceDouble(string key, double fallback)
    {
        if (this.TryFindResource(key, out var value) && value is double number && double.IsFinite(number) && number > 0d)
        {
            return number;
        }

        return fallback;
    }

    private static bool HasAncestorWithClass<T>(Visual source, string className)
        where T : Control
    {
        foreach (var visual in source.GetSelfAndVisualAncestors())
        {
            if (visual is T control && control.Classes.Contains(className))
            {
                return true;
            }
        }

        return false;
    }

    private void BeginEditorPointerInteraction()
    {
        if (_editorPointerInteractionScope is not null)
        {
            return;
        }

        var surface = _editorSurface ?? this.GetVisualAncestors().OfType<EditorSurface>().FirstOrDefault();
        if (surface is null)
        {
            return;
        }

        _editorSurface = surface;
        _editorPointerInteractionScope = surface.BeginExternalPointerInteraction();
    }

    private void EndEditorPointerInteraction()
    {
        var scope = _editorPointerInteractionScope;
        _editorPointerInteractionScope = null;
        scope?.Dispose();
    }

    private void RestoreEditorFocus()
    {
        var surface = _editorSurface ?? this.GetVisualAncestors().OfType<EditorSurface>().FirstOrDefault();
        if (surface is null)
        {
            return;
        }

        _editorSurface = surface;
        if (surface.IsAttachedToVisualTree() && !surface.IsFocused)
        {
            surface.Focus();
        }
    }
}
