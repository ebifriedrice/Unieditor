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
/// Lays <see cref="TableCellView"/> children out as a grid with proportional column widths
/// and auto-height rows, keeping at least <see cref="MinColumnWidth"/> per column and
/// drawing crisp hairline gridlines by exposing its gridline brush through the gap between
/// cells. The panel fills <see cref="ViewportWidth"/> when known (or the available finite
/// width), expands beyond it when the minimum column widths need more room, and leaves the
/// enclosing ScrollViewer to provide horizontal scrolling on narrow screens.
///
/// In mouse input mode, column boundaries act as splitter hit zones: hovering shows a
/// vertical indicator line and the horizontal resize cursor, dragging previews new ratio
/// widths live, releasing raises <see cref="ResizeCommitted"/> with normalized widths and
/// double-clicking a splitter raises <see cref="ResetRequested"/>. Touch input never grabs
/// splitters so cell taps, selection and scrolling keep working on mobile. Gap, minimum
/// widths, splitter colors and thickness are styled properties so styles can bind them to
/// theme tokens without constants in views.
/// </summary>
public class TableBlockPanel : Panel
{
    public static readonly StyledProperty<int> ColumnsProperty =
        AvaloniaProperty.Register<TableBlockPanel, int>(nameof(Columns), 1);

    public static readonly StyledProperty<int> RowsProperty =
        AvaloniaProperty.Register<TableBlockPanel, int>(nameof(Rows), 1);

    public static readonly StyledProperty<IReadOnlyList<double>?> ColumnWidthsProperty =
        AvaloniaProperty.Register<TableBlockPanel, IReadOnlyList<double>?>(nameof(ColumnWidths));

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
    private double[] _layoutRowHeights = Array.Empty<double>();
    private double[] _layoutBoundaries = Array.Empty<double>();
    private double _layoutHeight;
    private double _layoutContentWidth;
    private IPointer? _dragPointer;
    private int _dragSplitterIndex = -1;
    private double[]? _dragStartRatios;
    private Point _dragStartPoint;
    private double _dragContentWidth;
    private bool _dragMoved;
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
    /// Raised when a splitter drag is released with changed widths. The event carries
    /// normalized final shares; the panel keeps the preview visible until the owner updates
    /// <see cref="ColumnWidths"/>, then falls back to committed widths if the update is
    /// rejected.
    /// </summary>
    public event EventHandler<ColumnResizeEventArgs>? ResizeCommitted;

    /// <summary>
    /// Raised when a splitter is double-clicked, asking the owner to return the columns to
    /// equal widths.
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
    /// Optional normalized or raw width shares for the columns. Null, empty, mismatched,
    /// non-finite or non-positive lists fall back to equal shares.
    /// </summary>
    public IReadOnlyList<double>? ColumnWidths
    {
        get => GetValue(ColumnWidthsProperty);
        set => SetValue(ColumnWidthsProperty, value);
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
    /// Available viewport width in DIP. When finite and positive the panel fills at least this
    /// width (and expands when minimum column widths require scrolling). NaN falls back to
    /// the available measure width or the minimum table width.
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
    /// The ratios currently used for layout, including a live drag preview when one is
    /// active. Malformed committed widths fall back to equal shares.
    /// </summary>
    public IReadOnlyList<double> EffectiveWidths
    {
        get
        {
            var count = GetEffectiveColumnCount();
            return count <= 0 ? Array.Empty<double>() : ResolveEffectiveWidths(count);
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
        var ratios = ResolveEffectiveWidths(layout.Columns);
        var minWidth = EffectiveMinColumnWidth;
        var minTableWidth = ComputeMinimumTableWidth(layout.Columns, gap, minWidth);
        var targetWidth = ResolveTargetWidth(availableSize.Width, minTableWidth);
        var widths = ComputeColumnWidths(targetWidth, layout.Columns, ratios, gap, minWidth, out var actualWidth);
        var rowHeights = MeasureRowHeights(layout, widths, gap);
        var totalHeight = SumWithGaps(rowHeights, gap);
        return new Size(actualWidth, totalHeight);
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
        var ratios = ResolveEffectiveWidths(layout.Columns);
        var minWidth = EffectiveMinColumnWidth;
        var minTableWidth = ComputeMinimumTableWidth(layout.Columns, gap, minWidth);
        var finiteFinal = double.IsFinite(finalSize.Width) && finalSize.Width > 0d;
        var targetWidth = ResolveTargetWidth(finiteFinal ? finalSize.Width : double.PositiveInfinity, minTableWidth);
        if (finiteFinal)
        {
            targetWidth = Math.Max(finalSize.Width, minTableWidth);
        }

        var widths = ComputeColumnWidths(targetWidth, layout.Columns, ratios, gap, minWidth, out var actualWidth);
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

        var boundaries = new double[Math.Max(0, layout.Columns - 1)];
        double x = 0d;
        for (var column = 0; column < layout.Columns; column++)
        {
            if (column < boundaries.Length)
            {
                boundaries[column] = x + widths[column] + gap / 2d;
            }

            x += widths[column] + gap;
        }

        double y = 0d;
        for (var row = 0; row < rowHeights.Length; row++)
        {
            foreach (var (cell, cellRow, column) in layout.Cells)
            {
                if (cellRow != row || column < 0 || column >= widths.Length)
                {
                    continue;
                }

                double cellX = 0d;
                for (var index = 0; index < column; index++)
                {
                    cellX += widths[index] + gap;
                }

                cell.Arrange(new Rect(cellX, y, widths[column], rowHeights[row]));
            }

            y += rowHeights[row] + gap;
        }

        var totalHeight = SumWithGaps(rowHeights, gap);
        _layoutReady = true;
        _layoutColumns = layout.Columns;
        _layoutRows = layout.Rows;
        _layoutCellWidths = widths;
        _layoutRowHeights = rowHeights;
        _layoutBoundaries = boundaries;
        _layoutHeight = totalHeight;
        _layoutContentWidth = widths.Sum();
        ArrangeSplitterIndicator(Math.Max(actualWidth, finiteFinal ? finalSize.Width : 0d), totalHeight);
        return new Size(Math.Max(actualWidth, finiteFinal ? finalSize.Width : 0d), totalHeight);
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
            change.Property == ColumnsProperty ||
            change.Property == RowsProperty ||
            change.Property == ViewportWidthProperty)
        {
            CancelActiveDrag(releaseCapture: true, invalidate: false);
            ClearHover(invalidate: false);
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

        double[]? normalized = null;
        var moved = _dragMoved;
        var preview = _previewWidths;
        var start = _dragStartRatios;
        if (moved &&
            preview is not null &&
            start is not null &&
            ColumnLayout.TryNormalizeWidths(preview, out var candidate) &&
            ColumnLayout.TryNormalizeWidths(start, out var startNormalized) &&
            !ColumnLayout.WidthsAreEquivalent(candidate, startNormalized))
        {
            normalized = candidate;
        }

        ResetDragState(releaseCapture: true);
        if (moved)
        {
            _lastSplitterClickIndex = null;
            _lastSplitterClickTime = DateTime.MinValue;
        }

        if (normalized is null)
        {
            _previewWidths = null;
            InvalidateMeasure();
            UpdateHoverFromRelease(position, pointer.Type);
            base.OnPointerReleased(e);
            return;
        }

        _previewWidths = normalized;
        InvalidateMeasure();
        var versionBefore = _committedWidthsVersion;
        ResizeCommitted?.Invoke(this, new ColumnResizeEventArgs(normalized));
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
            index > count - 2 ||
            !double.IsFinite(_layoutContentWidth) ||
            _layoutContentWidth <= 0d)
        {
            return;
        }

        var ratios = ResolveEffectiveWidths(count);
        if (ratios.Length != count)
        {
            return;
        }

        _dragPointer = pointer;
        _dragSplitterIndex = index;
        _dragStartRatios = ratios;
        _dragStartPoint = position;
        _dragContentWidth = _layoutContentWidth;
        _dragMoved = false;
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
            _dragStartRatios is null ||
            _dragSplitterIndex < 0 ||
            _dragSplitterIndex + 1 >= _dragStartRatios.Length ||
            !double.IsFinite(_dragContentWidth) ||
            _dragContentWidth <= 0d)
        {
            return;
        }

        var start = _dragStartRatios;
        var leftIndex = _dragSplitterIndex;
        var rightIndex = leftIndex + 1;
        var combined = start[leftIndex] + start[rightIndex];
        if (!double.IsFinite(combined) || combined <= 0d)
        {
            return;
        }

        var dx = position.X - _dragStartPoint.X;
        if (Math.Abs(dx) <= 1e-9d)
        {
            if (_previewWidths is not null)
            {
                _previewWidths = null;
                InvalidateMeasure();
            }

            _dragMoved = false;
            return;
        }

        var candidateLeft = start[leftIndex] + dx / _dragContentWidth;
        if (!double.IsFinite(candidateLeft))
        {
            return;
        }

        var minWidth = EffectiveMinColumnWidth;
        var combinedWidth = combined * _dragContentWidth;
        if (!double.IsFinite(combinedWidth) || combinedWidth <= 0d)
        {
            return;
        }

        var effectiveMinWidth = Math.Min(minWidth, combinedWidth / 2d);
        var minRatio = effectiveMinWidth / _dragContentWidth;
        var halfCombined = combined / 2d;
        if (!double.IsFinite(minRatio) || minRatio < 0d || minRatio > halfCombined)
        {
            minRatio = halfCombined;
        }

        var left = Math.Clamp(candidateLeft, minRatio, combined - minRatio);
        var right = combined - left;
        if (!double.IsFinite(left) || !double.IsFinite(right) || left < 0d || right < 0d)
        {
            return;
        }

        var preview = new double[start.Length];
        for (var i = 0; i < start.Length; i++)
        {
            preview[i] = start[i];
        }

        preview[leftIndex] = left;
        preview[rightIndex] = right;
        if (WidthsEqualExactly(preview, start))
        {
            if (_previewWidths is not null)
            {
                _previewWidths = null;
                InvalidateMeasure();
            }

            _dragMoved = false;
            return;
        }

        _previewWidths = preview;
        _dragMoved = true;
        InvalidateMeasure();
    }

    private void ResetDragState(bool releaseCapture)
    {
        var pointer = _dragPointer;
        _dragPointer = null;
        _dragSplitterIndex = -1;
        _dragStartRatios = null;
        _dragContentWidth = 0d;
        _dragMoved = false;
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
        _layoutRowHeights = Array.Empty<double>();
        _layoutBoundaries = Array.Empty<double>();
        _layoutHeight = 0d;
        _layoutContentWidth = 0d;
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

    private int GetEffectiveColumnCount()
    {
        if (_layoutColumns > 0)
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

    private double[] ResolveEffectiveWidths(int count)
    {
        if (_previewWidths is { Length: var previewCount } preview &&
            previewCount == count &&
            ColumnLayout.TryNormalizeWidths(preview, out var normalizedPreview))
        {
            return normalizedPreview;
        }

        var widths = ColumnWidths;
        if (widths is not null &&
            widths.Count == count &&
            ColumnLayout.TryNormalizeWidths(widths, out var normalized))
        {
            return normalized;
        }

        return ColumnLayout.EqualWidths(count);
    }

    private static double ComputeMinimumTableWidth(int columns, double gap, double minColumnWidth)
    {
        return columns * minColumnWidth + gap * Math.Max(0, columns - 1);
    }

    private double ResolveTargetWidth(double availableWidth, double minTableWidth)
    {
        var viewport = ViewportWidth;
        if (double.IsFinite(viewport) && viewport > 0d)
        {
            return Math.Max(viewport, minTableWidth);
        }

        if (double.IsFinite(availableWidth) && availableWidth > 0d)
        {
            return Math.Max(availableWidth, minTableWidth);
        }

        return minTableWidth;
    }

    private static double[] ComputeColumnWidths(
        double targetWidth,
        int columns,
        double[] ratios,
        double gap,
        double minWidth,
        out double actualWidth)
    {
        var totalGap = gap * Math.Max(0, columns - 1);
        var contentWidth = Math.Max(0d, targetWidth - totalGap);
        if (!double.IsFinite(contentWidth))
        {
            contentWidth = 0d;
        }

        var widths = new double[columns];
        double sum = 0d;
        for (var i = 0; i < columns; i++)
        {
            var ratio = i < ratios.Length ? ratios[i] : 0d;
            var width = contentWidth * ratio;
            if (!double.IsFinite(width) || width < 0d)
            {
                width = 0d;
            }

            if (width < minWidth)
            {
                width = minWidth;
            }

            widths[i] = width;
            sum += width;
        }

        actualWidth = Math.Max(targetWidth, sum + totalGap);
        if (!double.IsFinite(actualWidth))
        {
            actualWidth = sum + totalGap;
        }

        return widths;
    }

    private double[] MeasureRowHeights(CellLayout layout, double[] widths, double gap)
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

    private static double SumWithGaps(double[] heights, double gap)
    {
        if (heights.Length == 0)
        {
            return 0d;
        }

        double total = gap * Math.Max(0, heights.Length - 1);
        foreach (var height in heights)
        {
            total += height;
        }

        return double.IsFinite(total) ? Math.Max(0d, total) : 0d;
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

    private static bool WidthsEqualExactly(IReadOnlyList<double> left, IReadOnlyList<double> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Count; i++)
        {
            if (Math.Abs(left[i] - right[i]) > 1e-12d)
            {
                return false;
            }
        }

        return true;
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
