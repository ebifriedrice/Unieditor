using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Lays <see cref="TableCellView"/> children out as a grid with display pixel column widths
/// and auto-height rows, drawing crisp hairline gridlines by exposing its gridline brush
/// through the gap between cells. Intrinsic column widths are used as desired widths: when
/// their total fits inside <see cref="ViewportWidth"/> the surplus is distributed across the
/// columns so the grid fills the available width, and when the total exceeds it the grid
/// keeps its wider width so the enclosing horizontal ScrollViewer scrolls the overflow
/// instead of squeezing columns. Height grows with row content with no inner vertical
/// scrolling.
///
/// In mouse input mode, column boundaries act as splitter hit zones: hovering shows a
/// vertical indicator line and the horizontal resize cursor, dragging changes that column's
/// displayed width while its neighbours stay fixed (changing the total table width) with live
/// preview, releasing raises <see cref="ResizeCommitted"/> with pixel widths and
/// double-clicking a splitter raises <see cref="ResetRequested"/>. Touch input never grabs
/// splitters so cell taps, selection and horizontal panning keep working on mobile. Gap,
/// minimum widths, splitter colors and thickness are styled properties so styles can bind
/// them to theme tokens without constants in views.
/// </summary>
public class TableBlockPanel : Panel
{
    public static readonly StyledProperty<int> ColumnsProperty =
        AvaloniaProperty.Register<TableBlockPanel, int>(nameof(Columns), 1);

    public static readonly StyledProperty<int> RowsProperty =
        AvaloniaProperty.Register<TableBlockPanel, int>(nameof(Rows), 1);

    public static readonly StyledProperty<IReadOnlyList<double>?> ColumnWidthsProperty =
        AvaloniaProperty.Register<TableBlockPanel, IReadOnlyList<double>?>(nameof(ColumnWidths));

    public static readonly StyledProperty<double> DefaultColumnWidthProperty =
        AvaloniaProperty.Register<TableBlockPanel, double>(nameof(DefaultColumnWidth), 220d);

    public static readonly StyledProperty<double> MinColumnWidthProperty =
        AvaloniaProperty.Register<TableBlockPanel, double>(nameof(MinColumnWidth), 120d);

    public static readonly StyledProperty<double> MinRowHeightProperty =
        AvaloniaProperty.Register<TableBlockPanel, double>(nameof(MinRowHeight), 40d);

    public static readonly StyledProperty<double> GapProperty =
        AvaloniaProperty.Register<TableBlockPanel, double>(nameof(Gap), 1d);

    public static readonly StyledProperty<double> ViewportWidthProperty =
        AvaloniaProperty.Register<TableBlockPanel, double>(nameof(ViewportWidth), double.NaN);

    public static readonly StyledProperty<IBrush?> SplitterBrushProperty =
        AvaloniaProperty.Register<TableBlockPanel, IBrush?>(nameof(SplitterBrush), Brushes.Transparent);

    public static readonly StyledProperty<IBrush?> SplitterActiveBrushProperty =
        AvaloniaProperty.Register<TableBlockPanel, IBrush?>(nameof(SplitterActiveBrush), Brushes.Transparent);

    public static readonly StyledProperty<double> SplitterThicknessProperty =
        AvaloniaProperty.Register<TableBlockPanel, double>(nameof(SplitterThickness), 2d);

    public static readonly StyledProperty<bool> IsResizeEnabledProperty =
        AvaloniaProperty.Register<TableBlockPanel, bool>(nameof(IsResizeEnabled), defaultValue: true);

    private const double SplitterHitWidth = 10d;
    private const double DoubleClickDistance = 6d;
    private static readonly TimeSpan DoubleClickInterval = TimeSpan.FromMilliseconds(500);

    private readonly Func<DateTime> _clock;
    private readonly SplitterIndicatorVisual _splitterIndicator;
    private double[]? _previewWidths;
    private bool _layoutReady;
    private int _layoutColumns;
    private int _layoutRows;
    private double[] _layoutCellWidths = Array.Empty<double>();
    private double[] _layoutColumnLefts = Array.Empty<double>();
    private double[] _layoutRowHeights = Array.Empty<double>();
    private double[] _layoutRowTops = Array.Empty<double>();
    private double[] _layoutBoundaries = Array.Empty<double>();
    private double _layoutHeight;
    private double _layoutWidth;
    private double _layoutGap;
    private IPointer? _dragPointer;
    private int _dragSplitterIndex = -1;
    private double[]? _dragStartWidths;
    private Point _dragStartPoint;
    private bool _dragHasMoved;
    private int? _hoveredSplitterIndex;
    private bool _splitterCursorActive;
    private Cursor? _cursorBeforeSplitter;
    private TopLevel? _keyHookTopLevel;
    private DateTime _lastSplitterClickTime = DateTime.MinValue;
    private Point _lastSplitterClickPoint;
    private int? _lastSplitterClickIndex;
    private int _committedWidthsVersion;

    static TableBlockPanel()
    {
        BackgroundProperty.OverrideDefaultValue<TableBlockPanel>(Brushes.Transparent);
    }

    public TableBlockPanel()
        : this(static () => DateTime.UtcNow)
    {
    }

    internal TableBlockPanel(Func<DateTime> clock)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _splitterIndicator = new SplitterIndicatorVisual(this)
        {
            IsHitTestVisible = false,
            Focusable = false,
            ZIndex = 100,
        };
        VisualChildren.Add(_splitterIndicator);
        AddHandler(
            PointerMovedEvent,
            OnPanelPointerMoved,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        EditorCursors.UseCustomCursorsChanged += OnCursorModeChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        EditorCursors.UseCustomCursorsChanged -= OnCursorModeChanged;
        CancelActiveDrag(releaseCapture: true, invalidate: false);
        ClearHover(invalidate: false);
        UnhookEscape();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnCursorModeChanged(object? sender, EventArgs e)
    {
        if (_splitterCursorActive)
        {
            Cursor = EditorCursors.ResizeHorizontal;
        }
    }

    /// <summary>
    /// Raised when a splitter drag is released with changed pixel widths: the dragged column
    /// resized while its neighbours kept their width, so the total table width changed. The
    /// panel keeps the preview visible until the owner updates <see cref="ColumnWidths"/>, then
    /// falls back to committed widths if the update is rejected.
    /// </summary>
    public event EventHandler<ColumnResizeEventArgs>? ResizeCommitted;

    /// <summary>
    /// Raised when a splitter is double-clicked, asking the owner to return the columns to
    /// their equal default width.
    /// </summary>
    public event EventHandler? ResetRequested;

    public int Columns
    {
        get => GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    public int Rows
    {
        get => GetValue(RowsProperty);
        set => SetValue(RowsProperty, value);
    }

    /// <summary>
    /// Optional intrinsic pixel widths for the columns. Null, empty, mismatched, non-finite or
    /// non-positive lists fall back to equal <see cref="DefaultColumnWidth"/> widths; valid
    /// values are clamped to <see cref="MinColumnWidth"/> and then stretched proportionally
    /// to fill <see cref="ViewportWidth"/> when the grid would otherwise be narrower.
    /// </summary>
    public IReadOnlyList<double>? ColumnWidths
    {
        get => GetValue(ColumnWidthsProperty);
        set => SetValue(ColumnWidthsProperty, value);
    }

    /// <summary>Fallback intrinsic width for a column without a stored width. Defaults to 220 DIP.</summary>
    public double DefaultColumnWidth
    {
        get => GetValue(DefaultColumnWidthProperty);
        set => SetValue(DefaultColumnWidthProperty, value);
    }

    /// <summary>
    /// Minimum rendered width for each column. Defaults to 120 DIP; non-finite or negative
    /// values are treated as zero.
    /// </summary>
    public double MinColumnWidth
    {
        get => GetValue(MinColumnWidthProperty);
        set => SetValue(MinColumnWidthProperty, value);
    }

    /// <summary>Minimum rendered height for each row. Defaults to 40 DIP.</summary>
    public double MinRowHeight
    {
        get => GetValue(MinRowHeightProperty);
        set => SetValue(MinRowHeightProperty, value);
    }

    /// <summary>Gridline gap between cells and the panel background thickness. Defaults to 1 DIP.</summary>
    public double Gap
    {
        get => GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    /// <summary>
    /// Available viewport width in DIP used to stretch columns across the available space
    /// when their intrinsic total is narrower. A non-finite or non-positive value leaves the
    /// grid at its intrinsic width.
    /// </summary>
    public double ViewportWidth
    {
        get => GetValue(ViewportWidthProperty);
        set => SetValue(ViewportWidthProperty, value);
    }

    /// <summary>Brush for the subtle hover splitter line.</summary>
    public IBrush? SplitterBrush
    {
        get => GetValue(SplitterBrushProperty);
        set => SetValue(SplitterBrushProperty, value);
    }

    /// <summary>Brush for the active drag splitter line.</summary>
    public IBrush? SplitterActiveBrush
    {
        get => GetValue(SplitterActiveBrushProperty);
        set => SetValue(SplitterActiveBrushProperty, value);
    }

    /// <summary>Thickness of the rendered splitter indicator line in DIP.</summary>
    public double SplitterThickness
    {
        get => GetValue(SplitterThicknessProperty);
        set => SetValue(SplitterThicknessProperty, value);
    }

    /// <summary>
    /// Whether splitter hover, drag and double-click reset interactions are allowed. Views
    /// clear this when the owning table or column list is read-only.
    /// </summary>
    public bool IsResizeEnabled
    {
        get => GetValue(IsResizeEnabledProperty);
        set => SetValue(IsResizeEnabledProperty, value);
    }

    /// <summary>
    /// Effective display pixel column widths used for layout, after stretching to fill
    /// <see cref="ViewportWidth"/> and including a live drag preview when one is active.
    /// Malformed committed widths fall back to equal default width columns.
    /// </summary>
    public IReadOnlyList<double> EffectiveWidths
    {
        get
        {
            var count = GetEffectiveColumnCount();
            return count <= 0 ? Array.Empty<double>() : ResolveDisplayWidths(count);
        }
    }

    /// <summary>True while a splitter drag is in progress.</summary>
    public bool IsDragging => _dragPointer is not null;

    /// <summary>Index of the hovered splitter between columns, or null.</summary>
    public int? HoveredSplitterIndex => _hoveredSplitterIndex;

    /// <summary>Index of the splitter being dragged, or null when idle.</summary>
    public int? ActiveSplitterIndex => _dragPointer is null ? null : _dragSplitterIndex;

    /// <summary>Column boundary centers in panel coordinates after the last arrange pass.</summary>
    public IReadOnlyList<double> SplitterCenters => Array.AsReadOnly(_layoutBoundaries);

    /// <summary>Arranged height of the cell grid after the last arrange pass.</summary>
    public double LayoutHeight => _layoutHeight;

    /// <summary>Arranged display width of the cell grid after the last arrange pass.</summary>
    public double LayoutWidth => _layoutWidth;

    /// <summary>Column count from the last arrange pass.</summary>
    public int LayoutColumns => _layoutColumns;

    /// <summary>Row count from the last arrange pass.</summary>
    public int LayoutRows => _layoutRows;

    /// <summary>Gap used by the last arrange pass.</summary>
    public double LayoutGap => _layoutGap;

    /// <summary>
    /// Returns the arranged rectangle of <paramref name="column"/> spanning the full table
    /// height in panel coordinates, or null before layout or for an invalid index.
    /// </summary>
    public Rect? GetColumnBounds(int column)
    {
        if (!_layoutReady || column < 0 || column >= _layoutColumns || column >= _layoutCellWidths.Length)
        {
            return null;
        }

        return new Rect(
            _layoutColumnLefts[column],
            0d,
            _layoutCellWidths[column],
            Math.Max(0d, _layoutHeight));
    }

    /// <summary>
    /// Returns the arranged rectangle of <paramref name="row"/> spanning the full table width
    /// in panel coordinates, or null before layout or for an invalid index.
    /// </summary>
    public Rect? GetRowBounds(int row)
    {
        if (!_layoutReady || row < 0 || row >= _layoutRows || row >= _layoutRowHeights.Length)
        {
            return null;
        }

        return new Rect(
            0d,
            _layoutRowTops[row],
            Math.Max(0d, _layoutWidth),
            _layoutRowHeights[row]);
    }

    /// <summary>
    /// Finds the column whose horizontal extent contains <paramref name="x"/>. Points in the
    /// gap between columns snap to the closest column; points outside the table return false.
    /// </summary>
    public bool TryGetColumnAtX(double x, out int column)
    {
        column = -1;
        if (!_layoutReady || _layoutColumns <= 0 || !double.IsFinite(x) || x < 0d || x > _layoutWidth)
        {
            return false;
        }

        var closest = -1;
        var closestDistance = double.PositiveInfinity;
        for (var i = 0; i < _layoutColumns && i < _layoutCellWidths.Length; i++)
        {
            var left = _layoutColumnLefts[i];
            var right = left + _layoutCellWidths[i];
            if (x >= left && x <= right)
            {
                column = i;
                return true;
            }

            var distance = x < left ? left - x : x - right;
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = i;
            }
        }

        if (closest >= 0)
        {
            column = closest;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Finds the row whose vertical extent contains <paramref name="y"/>. Points in the gap
    /// between rows snap to the closest row; points outside the table return false.
    /// </summary>
    public bool TryGetRowAtY(double y, out int row)
    {
        row = -1;
        if (!_layoutReady || _layoutRows <= 0 || !double.IsFinite(y) || y < 0d || y > _layoutHeight)
        {
            return false;
        }

        var closest = -1;
        var closestDistance = double.PositiveInfinity;
        for (var i = 0; i < _layoutRows && i < _layoutRowHeights.Length; i++)
        {
            var top = _layoutRowTops[i];
            var bottom = top + _layoutRowHeights[i];
            if (y >= top && y <= bottom)
            {
                row = i;
                return true;
            }

            var distance = y < top ? top - y : y - bottom;
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = i;
            }
        }

        if (closest >= 0)
        {
            row = closest;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Computes the row insertion boundary (0 through row count) nearest to
    /// <paramref name="y"/> by counting row centers above the pointer.
    /// </summary>
    public int GetRowInsertionIndex(double y)
    {
        if (!_layoutReady || _layoutRows <= 0)
        {
            return 0;
        }

        var index = 0;
        for (var i = 0; i < _layoutRows && i < _layoutRowTops.Length && i < _layoutRowHeights.Length; i++)
        {
            var center = _layoutRowTops[i] + _layoutRowHeights[i] / 2d;
            if (y > center)
            {
                index++;
            }
        }

        return Math.Clamp(index, 0, _layoutRows);
    }

    /// <summary>
    /// Computes the column insertion boundary (0 through column count) nearest to
    /// <paramref name="x"/> by counting column centers left of the pointer.
    /// </summary>
    public int GetColumnInsertionIndex(double x)
    {
        if (!_layoutReady || _layoutColumns <= 0)
        {
            return 0;
        }

        var index = 0;
        for (var i = 0; i < _layoutColumns && i < _layoutColumnLefts.Length && i < _layoutCellWidths.Length; i++)
        {
            var center = _layoutColumnLefts[i] + _layoutCellWidths[i] / 2d;
            if (x > center)
            {
                index++;
            }
        }

        return Math.Clamp(index, 0, _layoutColumns);
    }

    /// <summary>Y coordinate of the row insertion boundary at <paramref name="index"/>.</summary>
    public double GetRowInsertionCoordinate(int index)
    {
        if (!_layoutReady || _layoutRows <= 0)
        {
            return 0d;
        }

        var clamped = Math.Clamp(index, 0, _layoutRows);
        if (clamped <= 0)
        {
            return Math.Max(0d, _layoutRowTops[0] - _layoutGap / 2d);
        }

        if (clamped >= _layoutRows)
        {
            var last = _layoutRows - 1;
            return _layoutRowTops[last] + _layoutRowHeights[last] + _layoutGap / 2d;
        }

        return _layoutRowTops[clamped] - _layoutGap / 2d;
    }

    /// <summary>X coordinate of the column insertion boundary at <paramref name="index"/>.</summary>
    public double GetColumnInsertionCoordinate(int index)
    {
        if (!_layoutReady || _layoutColumns <= 0)
        {
            return 0d;
        }

        var clamped = Math.Clamp(index, 0, _layoutColumns);
        if (clamped <= 0)
        {
            return Math.Max(0d, _layoutColumnLefts[0] - _layoutGap / 2d);
        }

        if (clamped >= _layoutColumns)
        {
            var last = _layoutColumns - 1;
            return _layoutColumnLefts[last] + _layoutCellWidths[last] + _layoutGap / 2d;
        }

        return _layoutColumnLefts[clamped] - _layoutGap / 2d;
    }

    /// <summary>
    /// Hit-tests a point in panel coordinates against the column boundary zones. Returns
    /// false when the panel has fewer than two columns or the point is outside the table
    /// height or hit zone. The returned index identifies the splitter between columns
    /// <c>index</c> and <c>index + 1</c>.
    /// </summary>
    public bool TryHitSplitter(Point point, out int splitterIndex)
    {
        splitterIndex = -1;
        if (!IsResizeEnabled)
        {
            return false;
        }

        if (!_layoutReady || _layoutColumns < 2 || _layoutBoundaries.Length == 0)
        {
            return false;
        }

        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
        {
            return false;
        }

        if (point.Y < 0d || point.Y > Math.Max(_layoutHeight, 1d))
        {
            return false;
        }

        var halfWidth = SplitterHitWidth / 2d;
        for (var i = 0; i < _layoutBoundaries.Length; i++)
        {
            if (Math.Abs(point.X - _layoutBoundaries[i]) <= halfWidth)
            {
                splitterIndex = i;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Drops a live preview and returns the panel to its committed widths. Useful when an
    /// owner rejects a <see cref="ResizeCommitted"/> request.
    /// </summary>
    public void RevertPreview()
    {
        if (_previewWidths is null)
        {
            return;
        }

        _previewWidths = null;
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var layout = BuildCellLayout();
        _splitterIndicator.Measure(availableSize);
        if (layout.Cells.Count == 0 || layout.Columns <= 0)
        {
            ResetLayoutState(cancelInteraction: true);
            ArrangeSplitterIndicator(0d, 0d);
            return default;
        }

        var gap = EffectiveGap;
        var widths = ResolveDisplayWidths(layout.Columns);
        var rowHeights = MeasureRowHeights(layout, widths);
        var totalWidth = SumWithGaps(widths, gap);
        var totalHeight = SumWithGaps(rowHeights, gap);
        return new Size(totalWidth, totalHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var layout = BuildCellLayout();
        if (layout.Cells.Count == 0 || layout.Columns <= 0)
        {
            ResetLayoutState(cancelInteraction: true);
            ArrangeSplitterIndicator(0d, 0d);
            return finalSize;
        }

        var gap = EffectiveGap;
        var widths = ResolveDisplayWidths(layout.Columns);
        var rowHeights = new double[layout.Rows];
        for (var row = 0; row < rowHeights.Length; row++)
        {
            rowHeights[row] = EffectiveMinRowHeight;
        }

        foreach (var (cell, row, column) in layout.Cells)
        {
            if (row < 0 || row >= rowHeights.Length || column < 0 || column >= widths.Length)
            {
                continue;
            }

            var desired = cell.DesiredSize.Height;
            if (double.IsFinite(desired) && desired > rowHeights[row])
            {
                rowHeights[row] = desired;
            }
        }

        var columnLefts = new double[layout.Columns];
        double x = 0d;
        for (var column = 0; column < layout.Columns; column++)
        {
            columnLefts[column] = x;
            x += widths[column] + gap;
        }

        var boundaries = new double[Math.Max(0, layout.Columns - 1)];
        for (var column = 0; column < boundaries.Length; column++)
        {
            boundaries[column] = columnLefts[column] + widths[column] + gap / 2d;
        }

        var rowTops = new double[layout.Rows];
        double y = 0d;
        for (var row = 0; row < rowHeights.Length; row++)
        {
            rowTops[row] = y;
            foreach (var (cell, cellRow, column) in layout.Cells)
            {
                if (cellRow != row || column < 0 || column >= widths.Length)
                {
                    continue;
                }

                cell.Arrange(new Rect(columnLefts[column], y, widths[column], rowHeights[row]));
            }

            y += rowHeights[row] + gap;
        }

        var totalWidth = SumWithGaps(widths, gap);
        var totalHeight = SumWithGaps(rowHeights, gap);
        _layoutReady = true;
        _layoutColumns = layout.Columns;
        _layoutRows = layout.Rows;
        _layoutCellWidths = widths;
        _layoutColumnLefts = columnLefts;
        _layoutRowHeights = rowHeights;
        _layoutRowTops = rowTops;
        _layoutBoundaries = boundaries;
        _layoutHeight = totalHeight;
        _layoutWidth = totalWidth;
        _layoutGap = gap;
        ArrangeSplitterIndicator(totalWidth, totalHeight);
        return new Size(totalWidth, totalHeight);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsResizeEnabledProperty)
        {
            if (!IsResizeEnabled)
            {
                CancelActiveDrag(releaseCapture: true, invalidate: false);
                ClearHover(invalidate: false);
                InvalidateSplitterVisual();
            }

            return;
        }

        if (change.Property == ColumnWidthsProperty)
        {
            _committedWidthsVersion++;
            if (_dragPointer is not null)
            {
                CancelActiveDrag(releaseCapture: true, invalidate: false);
            }
            else
            {
                _previewWidths = null;
            }

            InvalidateMeasure();
            InvalidateSplitterVisual();
        }
        else if (change.Property == GapProperty ||
            change.Property == MinColumnWidthProperty ||
            change.Property == MinRowHeightProperty ||
            change.Property == DefaultColumnWidthProperty ||
            change.Property == ColumnsProperty ||
            change.Property == RowsProperty)
        {
            CancelActiveDrag(releaseCapture: true, invalidate: false);
            ClearHover(invalidate: false);
            InvalidateMeasure();
            InvalidateSplitterVisual();
        }
        else if (change.Property == ViewportWidthProperty)
        {
            InvalidateMeasure();
            InvalidateSplitterVisual();
        }
        else if (change.Property == SplitterBrushProperty ||
            change.Property == SplitterActiveBrushProperty ||
            change.Property == SplitterThicknessProperty)
        {
            InvalidateSplitterVisual();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.Handled || _dragPointer is not null)
        {
            return;
        }

        var pointer = e.Pointer;
        if (pointer.Type == PointerType.Touch || !pointer.IsPrimary)
        {
            return;
        }

        var current = e.GetCurrentPoint(this);
        if (!current.Properties.IsLeftButtonPressed)
        {
            return;
        }

        var position = current.Position;
        if (!TryHitSplitter(position, out var index))
        {
            return;
        }

        e.Handled = true;
        if (IsDoubleClick(index, position, e.ClickCount))
        {
            _lastSplitterClickIndex = null;
            _lastSplitterClickTime = DateTime.MinValue;
            ResetRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        RecordSplitterClick(index, position);
        StartDrag(pointer, index, position);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (_dragPointer is null || !ReferenceEquals(e.Pointer, _dragPointer))
        {
            base.OnPointerReleased(e);
            return;
        }

        e.Handled = true;
        var pointer = _dragPointer;
        var position = e.GetCurrentPoint(this).Position;
        UpdateDragPreview(position);

        double[]? candidate = null;
        var moved = _dragHasMoved;
        var preview = _previewWidths;
        var start = _dragStartWidths;
        if (moved &&
            preview is not null &&
            start is not null &&
            !ColumnLayout.WidthsAreEquivalent(preview, start, tolerance: 1e-9d))
        {
            candidate = preview.ToArray();
        }

        ResetDragState(releaseCapture: true);
        if (moved)
        {
            _lastSplitterClickIndex = null;
            _lastSplitterClickTime = DateTime.MinValue;
        }

        if (candidate is null)
        {
            _previewWidths = null;
            InvalidateMeasure();
            UpdateHoverFromRelease(position, pointer.Type);
            base.OnPointerReleased(e);
            return;
        }

        _previewWidths = candidate;
        InvalidateMeasure();
        var versionBefore = _committedWidthsVersion;
        ResizeCommitted?.Invoke(this, new ColumnResizeEventArgs(candidate));
        if (_committedWidthsVersion == versionBefore)
        {
            _previewWidths = null;
            InvalidateMeasure();
        }

        UpdateHoverFromRelease(position, pointer.Type);
        base.OnPointerReleased(e);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_dragPointer is null)
        {
            ClearHover();
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        if (_dragPointer is not null && ReferenceEquals(e.Pointer, _dragPointer))
        {
            CancelActiveDrag(releaseCapture: false);
        }

        base.OnPointerCaptureLost(e);
    }

    private void OnPanelPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragPointer is not null)
        {
            if (!ReferenceEquals(e.Pointer, _dragPointer))
            {
                return;
            }

            UpdateDragPreview(e.GetPosition(this));
            e.Handled = true;
            return;
        }

        if (e.Pointer.Type == PointerType.Touch)
        {
            ClearHover();
            return;
        }

        UpdateHover(e.GetPosition(this));
    }

    private void StartDrag(IPointer pointer, int index, Point position)
    {
        var count = _layoutColumns;
        if (!_layoutReady ||
            count < 2 ||
            index < 0 ||
            index > count - 2)
        {
            return;
        }

        var widths = ResolveDisplayWidths(count);
        if (widths.Length != count)
        {
            return;
        }

        _dragPointer = pointer;
        _dragSplitterIndex = index;
        _dragStartWidths = widths;
        _dragStartPoint = position;
        _dragHasMoved = false;
        _previewWidths = null;
        _hoveredSplitterIndex = null;
        ApplySplitterCursor(true);
        InvalidateSplitterVisual();
        HookEscape();
        pointer.Capture(this);
    }

    private void UpdateDragPreview(Point position)
    {
        if (_dragPointer is null ||
            _dragStartWidths is null ||
            _dragSplitterIndex < 0 ||
            _dragSplitterIndex >= _dragStartWidths.Length)
        {
            return;
        }

        var start = _dragStartWidths;
        var leftIndex = _dragSplitterIndex;
        var dx = position.X - _dragStartPoint.X;
        if (Math.Abs(dx) <= 1e-9d)
        {
            if (_previewWidths is not null)
            {
                _previewWidths = null;
                InvalidateMeasure();
            }

            _dragHasMoved = false;
            return;
        }

        var minWidth = EffectiveMinColumnWidth;
        var left = Math.Max(minWidth, start[leftIndex] + dx);
        if (!double.IsFinite(left) || Math.Abs(left - start[leftIndex]) <= 1e-9d)
        {
            if (_previewWidths is not null)
            {
                _previewWidths = null;
                InvalidateMeasure();
            }

            _dragHasMoved = false;
            return;
        }

        var preview = new double[start.Length];
        Array.Copy(start, preview, start.Length);
        preview[leftIndex] = left;
        _previewWidths = preview;
        _dragHasMoved = true;
        InvalidateMeasure();
    }

    private void ResetDragState(bool releaseCapture)
    {
        var pointer = _dragPointer;
        _dragPointer = null;
        _dragSplitterIndex = -1;
        _dragStartWidths = null;
        _dragHasMoved = false;
        UnhookEscape();
        if (releaseCapture &&
            pointer is not null &&
            ReferenceEquals(pointer.Captured, this))
        {
            pointer.Capture(null);
        }
    }

    private void CancelActiveDrag(bool releaseCapture, bool invalidate = true)
    {
        if (_dragPointer is null)
        {
            if (_previewWidths is not null)
            {
                _previewWidths = null;
                if (invalidate)
                {
                    InvalidateMeasure();
                }
            }

            return;
        }

        ResetDragState(releaseCapture);
        _previewWidths = null;
        _lastSplitterClickIndex = null;
        _lastSplitterClickTime = DateTime.MinValue;
        _hoveredSplitterIndex = null;
        ApplySplitterCursor(false);
        if (invalidate)
        {
            InvalidateMeasure();
            InvalidateSplitterVisual();
        }
    }

    private void UpdateHover(Point position)
    {
        if (TryHitSplitter(position, out var index))
        {
            ApplySplitterCursor(true);
            if (_hoveredSplitterIndex != index)
            {
                _hoveredSplitterIndex = index;
                InvalidateSplitterVisual();
            }

            return;
        }

        ClearHover();
    }

    private void UpdateHoverFromRelease(Point position, PointerType pointerType)
    {
        if (pointerType == PointerType.Touch)
        {
            ClearHover();
            return;
        }

        UpdateHover(position);
    }

    private void ClearHover(bool invalidate = true)
    {
        ApplySplitterCursor(false);
        if (_hoveredSplitterIndex is null)
        {
            return;
        }

        _hoveredSplitterIndex = null;
        if (invalidate)
        {
            InvalidateSplitterVisual();
        }
    }

    private void ApplySplitterCursor(bool active)
    {
        if (active)
        {
            if (_splitterCursorActive)
            {
                return;
            }

            _cursorBeforeSplitter = Cursor;
            Cursor = EditorCursors.ResizeHorizontal;
            _splitterCursorActive = true;
            return;
        }

        if (!_splitterCursorActive)
        {
            return;
        }

        Cursor = _cursorBeforeSplitter;
        _cursorBeforeSplitter = null;
        _splitterCursorActive = false;
    }

    private void RecordSplitterClick(int index, Point position)
    {
        _lastSplitterClickIndex = index;
        _lastSplitterClickPoint = position;
        _lastSplitterClickTime = _clock();
    }

    private bool IsDoubleClick(int index, Point position, int clickCount)
    {
        if (clickCount >= 2)
        {
            return true;
        }

        if (_lastSplitterClickIndex != index)
        {
            return false;
        }

        var now = _clock();
        if (now < _lastSplitterClickTime || now - _lastSplitterClickTime > DoubleClickInterval)
        {
            return false;
        }

        var dx = position.X - _lastSplitterClickPoint.X;
        var dy = position.Y - _lastSplitterClickPoint.Y;
        return Math.Sqrt(dx * dx + dy * dy) <= DoubleClickDistance;
    }

    private void HookEscape()
    {
        UnhookEscape();
        _keyHookTopLevel = TopLevel.GetTopLevel(this);
        _keyHookTopLevel?.AddHandler(
            KeyDownEvent,
            OnDragKeyDown,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    private void UnhookEscape()
    {
        if (_keyHookTopLevel is null)
        {
            return;
        }

        _keyHookTopLevel.RemoveHandler(KeyDownEvent, OnDragKeyDown);
        _keyHookTopLevel = null;
    }

    private void OnDragKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || _dragPointer is null)
        {
            return;
        }

        e.Handled = true;
        CancelActiveDrag(releaseCapture: true);
    }

    private void ResetLayoutState(bool cancelInteraction)
    {
        _layoutReady = false;
        _layoutColumns = 0;
        _layoutRows = 0;
        _layoutCellWidths = Array.Empty<double>();
        _layoutColumnLefts = Array.Empty<double>();
        _layoutRowHeights = Array.Empty<double>();
        _layoutRowTops = Array.Empty<double>();
        _layoutBoundaries = Array.Empty<double>();
        _layoutHeight = 0d;
        _layoutWidth = 0d;
        if (!cancelInteraction)
        {
            return;
        }

        CancelActiveDrag(releaseCapture: true, invalidate: false);
        ClearHover(invalidate: false);
        InvalidateSplitterVisual();
    }

    private void InvalidateSplitterVisual()
    {
        _splitterIndicator.InvalidateVisual();
    }

    private void ArrangeSplitterIndicator(double width, double height)
    {
        var arrangedWidth = double.IsFinite(width) && width > 0d ? width : 0d;
        var arrangedHeight = double.IsFinite(height) && height > 0d ? height : 0d;
        _splitterIndicator.Arrange(new Rect(0d, 0d, arrangedWidth, arrangedHeight));
        _splitterIndicator.InvalidateVisual();
    }

    private void RenderSplitterIndicator(DrawingContext context)
    {
        if (!_layoutReady || _layoutColumns < 2 || _layoutBoundaries.Length == 0)
        {
            return;
        }

        var activeIndex = _dragPointer is not null &&
            _dragSplitterIndex >= 0 &&
            _dragSplitterIndex < _layoutBoundaries.Length
                ? _dragSplitterIndex
                : (int?)null;
        var hoverIndex = _hoveredSplitterIndex is int hovered &&
            hovered >= 0 &&
            hovered < _layoutBoundaries.Length
                ? hovered
                : (int?)null;
        var index = activeIndex ?? hoverIndex;
        if (!index.HasValue)
        {
            return;
        }

        var thickness = SplitterThickness;
        var brush = activeIndex.HasValue ? SplitterActiveBrush : SplitterBrush;
        if (!double.IsFinite(thickness) || thickness <= 0d || brush is null)
        {
            return;
        }

        var height = Math.Max(0d, _layoutHeight);
        var x = _layoutBoundaries[index.Value];
        if (!double.IsFinite(x) || height <= 0d)
        {
            return;
        }

        context.DrawLine(
            new Pen(brush, thickness),
            new Point(x, 0d),
            new Point(x, height));
    }

    private double EffectiveGap
    {
        get
        {
            var gap = Gap;
            return double.IsFinite(gap) && gap > 0d ? gap : 0d;
        }
    }

    private double EffectiveMinColumnWidth
    {
        get
        {
            var width = MinColumnWidth;
            return double.IsFinite(width) && width > 0d ? width : 0d;
        }
    }

    private double EffectiveMinRowHeight
    {
        get
        {
            var height = MinRowHeight;
            return double.IsFinite(height) && height > 0d ? height : 0d;
        }
    }

    private double EffectiveDefaultColumnWidth
    {
        get
        {
            var width = DefaultColumnWidth;
            return double.IsFinite(width) && width > 0d ? width : 220d;
        }
    }

    private int GetEffectiveColumnCount()
    {
        if (_layoutColumns > 0)
        {
            return _layoutColumns;
        }

        if (_layoutReady && _layoutColumns > 0)
        {
            return _layoutColumns;
        }

        if (Columns > 0)
        {
            return Columns;
        }

        var layout = BuildCellLayout();
        return Math.Max(1, layout.Columns);
    }

    private double[] ResolveIntrinsicWidths(int count)
    {
        var minWidth = EffectiveMinColumnWidth;
        double[] candidate;
        if (_previewWidths is { Length: var previewCount } preview &&
            previewCount == count &&
            IsValidWidthList(preview))
        {
            candidate = preview.ToArray();
        }
        else if (ColumnWidths is { } widths &&
            widths.Count == count &&
            IsValidWidthList(widths))
        {
            candidate = new double[count];
            for (var i = 0; i < count; i++)
            {
                candidate[i] = widths[i];
            }
        }
        else
        {
            candidate = new double[count];
            Array.Fill(candidate, EffectiveDefaultColumnWidth);
        }

        for (var i = 0; i < candidate.Length; i++)
        {
            if (candidate[i] < minWidth)
            {
                candidate[i] = minWidth;
            }
        }

        return candidate;
    }

    private double[] ResolveDisplayWidths(int count)
    {
        var intrinsic = ResolveIntrinsicWidths(count);
        var viewport = ViewportWidth;
        if (!double.IsFinite(viewport) || viewport <= 0d)
        {
            return intrinsic;
        }

        return TableColumnSizing.ResolveDisplayWidths(
            intrinsic,
            viewport,
            EffectiveGap,
            EffectiveMinColumnWidth);
    }

    private static bool IsValidWidthList(IReadOnlyList<double> widths)
    {
        for (var i = 0; i < widths.Count; i++)
        {
            if (!double.IsFinite(widths[i]) || widths[i] <= 0d)
            {
                return false;
            }
        }

        return true;
    }

    private static double SumWithGaps(double[] sizes, double gap)
    {
        if (sizes.Length == 0)
        {
            return 0d;
        }

        double total = gap * Math.Max(0, sizes.Length - 1);
        foreach (var size in sizes)
        {
            total += size;
        }

        return double.IsFinite(total) ? Math.Max(0d, total) : 0d;
    }

    private double[] MeasureRowHeights(CellLayout layout, double[] widths)
    {
        var rowHeights = new double[layout.Rows];
        for (var row = 0; row < rowHeights.Length; row++)
        {
            rowHeights[row] = EffectiveMinRowHeight;
        }

        foreach (var (cell, row, column) in layout.Cells)
        {
            if (row < 0 || row >= rowHeights.Length || column < 0 || column >= widths.Length)
            {
                continue;
            }

            cell.Measure(new Size(widths[column], double.PositiveInfinity));
            var desired = cell.DesiredSize.Height;
            if (double.IsFinite(desired) && desired > rowHeights[row])
            {
                rowHeights[row] = desired;
            }
        }

        return rowHeights;
    }

    private CellLayout BuildCellLayout()
    {
        var controls = new List<Control>();
        foreach (var child in Children)
        {
            if (child is Control control &&
                control is not SplitterIndicatorVisual &&
                control.IsVisible &&
                (control is TableCellView || control.DataContext is TableCellBlockViewModel))
            {
                controls.Add(control);
            }
        }

        if (controls.Count == 0)
        {
            return new CellLayout(
                new List<(Control Control, int Row, int Column)>(),
                Math.Max(0, Rows),
                Math.Max(0, Columns));
        }

        var columnsHint = Columns > 0 ? Columns : 1;
        var occupied = new HashSet<(int Row, int Column)>();
        var placed = new List<(Control Control, int Row, int Column)>(controls.Count);
        var maxRow = -1;
        var maxColumn = -1;
        var sequential = 0;
        foreach (var control in controls)
        {
            int row;
            int column;
            if (control.DataContext is TableCellBlockViewModel cell)
            {
                row = cell.Row;
                column = cell.Column;
            }
            else
            {
                row = sequential / columnsHint;
                column = sequential % columnsHint;
                sequential++;
            }

            if (row < 0)
            {
                row = 0;
            }

            if (column < 0)
            {
                column = 0;
            }

            while (occupied.Contains((row, column)))
            {
                column++;
            }

            occupied.Add((row, column));
            placed.Add((control, row, column));
            maxRow = Math.Max(maxRow, row);
            maxColumn = Math.Max(maxColumn, column);
        }

        var rows = Math.Max(Math.Max(1, Rows), maxRow + 1);
        var columns = Math.Max(Math.Max(1, Columns), maxColumn + 1);
        return new CellLayout(placed, rows, columns);
    }

    private readonly record struct CellLayout(
        List<(Control Control, int Row, int Column)> Cells,
        int Rows,
        int Columns);

    private sealed class SplitterIndicatorVisual : Control
    {
        private readonly TableBlockPanel _owner;

        public SplitterIndicatorVisual(TableBlockPanel owner)
        {
            _owner = owner;
            IsHitTestVisible = false;
            Focusable = false;
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            _owner.RenderSplitterIndicator(context);
        }
    }
}
