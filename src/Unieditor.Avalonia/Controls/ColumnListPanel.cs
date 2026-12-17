using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using Unieditor.Core.Documents;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Lays out column children side by side with proportional widths and a gap when the
/// available width is finite and at least <see cref="Breakpoint"/>. Width shares come from
/// <see cref="ColumnWidths"/> and fall back to equal shares when the list is unset, malformed
/// or has the wrong length. Narrower or infinite widths stack children vertically at full
/// width. Gap, breakpoint, minimum width and splitter appearance are styled properties so
/// styles can bind them to theme tokens without visual constants in code. In row layout
/// splitters between adjacent columns can be hovered and dragged to preview and commit new
/// width shares; double-clicking a splitter requests a reset to equal widths.
/// </summary>
public class ColumnListPanel : Panel
{
    public static readonly StyledProperty<double> GapProperty =
        AvaloniaProperty.Register<ColumnListPanel, double>(nameof(Gap));

    public static readonly StyledProperty<double> BreakpointProperty =
        AvaloniaProperty.Register<ColumnListPanel, double>(nameof(Breakpoint));

    public static readonly StyledProperty<IReadOnlyList<double>?> ColumnWidthsProperty =
        AvaloniaProperty.Register<ColumnListPanel, IReadOnlyList<double>?>(nameof(ColumnWidths));

    public static readonly StyledProperty<double> MinColumnWidthProperty =
        AvaloniaProperty.Register<ColumnListPanel, double>(nameof(MinColumnWidth), 96d);

    public static readonly StyledProperty<IBrush?> SplitterBrushProperty =
        AvaloniaProperty.Register<ColumnListPanel, IBrush?>(nameof(SplitterBrush), Brushes.Transparent);

    public static readonly StyledProperty<IBrush?> SplitterActiveBrushProperty =
        AvaloniaProperty.Register<ColumnListPanel, IBrush?>(nameof(SplitterActiveBrush), Brushes.Transparent);

    public static readonly StyledProperty<double> SplitterThicknessProperty =
        AvaloniaProperty.Register<ColumnListPanel, double>(nameof(SplitterThickness), 2d);

    public static readonly StyledProperty<bool> IsResizeEnabledProperty =
        AvaloniaProperty.Register<ColumnListPanel, bool>(nameof(IsResizeEnabled), defaultValue: true);

    private const double SplitterHitWidth = 10d;
    private const double DoubleClickDistance = 6d;
    private static readonly TimeSpan DoubleClickInterval = TimeSpan.FromMilliseconds(500);

    private readonly Func<DateTime> _clock;
    private readonly SplitterIndicatorVisual _splitterIndicator;
    private double[]? _previewWidths;
    private bool _layoutIsRow;
    private double[] _layoutSplitterCenters = Array.Empty<double>();
    private double _layoutGap;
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

    static ColumnListPanel()
    {
        BackgroundProperty.OverrideDefaultValue<ColumnListPanel>(Brushes.Transparent);
    }

    public ColumnListPanel()
        : this(static () => DateTime.UtcNow)
    {
    }

    internal ColumnListPanel(Func<DateTime> clock)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _splitterIndicator = new SplitterIndicatorVisual(this);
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

    public double Gap
    {
        get => GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    public double Breakpoint
    {
        get => GetValue(BreakpointProperty);
        set => SetValue(BreakpointProperty, value);
    }

    /// <summary>
    /// Optional normalized or raw width shares for the visible column children. Null, empty,
    /// mismatched, non-finite or non-positive lists fall back to equal shares.
    /// </summary>
    public IReadOnlyList<double>? ColumnWidths
    {
        get => GetValue(ColumnWidthsProperty);
        set => SetValue(ColumnWidthsProperty, value);
    }

    /// <summary>
    /// Minimum rendered width for each of the two columns adjacent to a splitter while
    /// dragging. Defaults to 96 DIP; non-finite or negative values are treated as zero.
    /// </summary>
    public double MinColumnWidth
    {
        get => GetValue(MinColumnWidthProperty);
        set => SetValue(MinColumnWidthProperty, value);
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
            var count = GetVisibleChildren().Count;
            return count == 0 ? Array.Empty<double>() : ResolveEffectiveWidths(count);
        }
    }

    /// <summary>True while a splitter drag is in progress.</summary>
    public bool IsDragging => _dragPointer is not null;

    /// <summary>Index of the hovered splitter between visible columns, or null.</summary>
    public int? HoveredSplitterIndex => _hoveredSplitterIndex;

    /// <summary>Index of the splitter being dragged, or null when idle.</summary>
    public int? ActiveSplitterIndex => _dragPointer is null ? null : _dragSplitterIndex;

    /// <summary>
    /// Hit-tests a point in panel coordinates against the splitter zones of the current row
    /// layout. Returns false when the panel is stacked, has fewer than two visible columns or
    /// the point is outside the gap-centered hit zone. The returned index identifies the
    /// splitter between visible children <c>index</c> and <c>index + 1</c>.
    /// </summary>
    public bool TryHitSplitter(Point point, out int splitterIndex)
    {
        splitterIndex = -1;
        if (!IsResizeEnabled)
        {
            return false;
        }

        if (!_layoutIsRow || _layoutSplitterCenters.Length == 0)
        {
            return false;
        }

        var hitWidth = Math.Min(SplitterHitWidth, _layoutGap);
        if (!double.IsFinite(hitWidth) || hitWidth <= 0d)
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

        var halfWidth = hitWidth / 2d;
        for (var i = 0; i < _layoutSplitterCenters.Length; i++)
        {
            if (Math.Abs(point.X - _layoutSplitterCenters[i]) <= halfWidth)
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

    private void RenderSplitterIndicator(DrawingContext context)
    {
        if (!_layoutIsRow || _layoutSplitterCenters.Length == 0)
        {
            return;
        }

        var activeIndex = _dragPointer is not null &&
            _dragSplitterIndex >= 0 &&
            _dragSplitterIndex < _layoutSplitterCenters.Length
                ? _dragSplitterIndex
                : (int?)null;
        var hoverIndex = _hoveredSplitterIndex is int hovered &&
            hovered >= 0 &&
            hovered < _layoutSplitterCenters.Length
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
        var x = _layoutSplitterCenters[index.Value];
        if (!double.IsFinite(x) || height <= 0d)
        {
            return;
        }

        context.DrawLine(
            new Pen(brush, thickness),
            new Point(x, 0d),
            new Point(x, height));
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var children = GetVisibleChildren();
        _splitterIndicator.Measure(availableSize);
        if (children.Count == 0)
        {
            return default;
        }

        var gap = EffectiveGap;
        if (IsRow(availableSize.Width))
        {
            var widths = ComputeColumnWidths(
                availableSize.Width,
                children.Count,
                gap,
                ResolveEffectiveWidths(children.Count),
                out _);
            double height = 0d;
            for (var i = 0; i < children.Count; i++)
            {
                children[i].Measure(new Size(widths[i], availableSize.Height));
                height = Math.Max(height, children[i].DesiredSize.Height);
            }

            return new Size(availableSize.Width, height);
        }

        var finiteWidth = double.IsFinite(availableSize.Width);
        var childWidth = finiteWidth ? Math.Max(0d, availableSize.Width) : double.PositiveInfinity;
        double maxChildWidth = 0d;
        double stackedHeight = 0d;
        for (var i = 0; i < children.Count; i++)
        {
            var child = children[i];
            child.Measure(new Size(childWidth, availableSize.Height));
            maxChildWidth = Math.Max(maxChildWidth, child.DesiredSize.Width);
            if (i > 0)
            {
                stackedHeight += gap;
            }

            stackedHeight += child.DesiredSize.Height;
        }

        return new Size(finiteWidth ? availableSize.Width : maxChildWidth, stackedHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var children = GetVisibleChildren();
        var finiteWidth = double.IsFinite(finalSize.Width);
        var finiteHeight = double.IsFinite(finalSize.Height);
        if (children.Count == 0)
        {
            ResetLayoutState(cancelInteraction: true);
            ArrangeSplitterIndicator(
                finiteWidth ? finalSize.Width : 0d,
                finiteHeight ? finalSize.Height : 0d);
            return finalSize;
        }

        var gap = EffectiveGap;
        var width = finiteWidth
            ? finalSize.Width
            : children.Max(child => child.DesiredSize.Width);
        if (IsRow(width))
        {
            var widths = ComputeColumnWidths(
                width,
                children.Count,
                gap,
                ResolveEffectiveWidths(children.Count),
                out var contentWidth);
            var rowHeight = finiteHeight
                ? finalSize.Height
                : children.Max(child => child.DesiredSize.Height);
            var centers = new double[Math.Max(0, children.Count - 1)];
            double x = 0d;
            for (var i = 0; i < children.Count; i++)
            {
                var columnWidth = widths[i];
                children[i].Arrange(new Rect(x, 0d, columnWidth, rowHeight));
                if (i < centers.Length)
                {
                    centers[i] = x + columnWidth + gap / 2d;
                }

                x += columnWidth + gap;
            }

            _layoutIsRow = true;
            _layoutGap = gap;
            _layoutHeight = rowHeight;
            _layoutContentWidth = contentWidth;
            _layoutSplitterCenters = centers;
            ArrangeSplitterIndicator(width, rowHeight);
            return new Size(width, finiteHeight ? finalSize.Height : rowHeight);
        }

        ResetLayoutState(cancelInteraction: true);
        double y = 0d;
        foreach (var child in children)
        {
            var childHeight = child.DesiredSize.Height;
            child.Arrange(new Rect(0d, y, width, childHeight));
            y += childHeight + gap;
        }

        if (children.Count > 0)
        {
            y -= gap;
        }

        ArrangeSplitterIndicator(width, finiteHeight ? finalSize.Height : y);
        return new Size(width, finiteHeight ? finalSize.Height : y);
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
        else if (change.Property == GapProperty || change.Property == BreakpointProperty)
        {
            CancelActiveDrag(releaseCapture: true, invalidate: false);
            ClearHover(invalidate: false);
            InvalidateMeasure();
            InvalidateSplitterVisual();
        }
        else if (change.Property == MinColumnWidthProperty ||
            change.Property == SplitterBrushProperty ||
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

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        EditorCursors.UseCustomCursorsChanged -= OnCursorModeChanged;
        CancelActiveDrag(releaseCapture: true, invalidate: false);
        ClearHover(invalidate: false);
        UnhookEscape();
        base.OnDetachedFromVisualTree(e);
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
        var count = GetVisibleChildren().Count;
        if (!_layoutIsRow ||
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

        var minWidth = MinColumnWidth;
        if (!double.IsFinite(minWidth) || minWidth < 0d)
        {
            minWidth = 0d;
        }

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
        _layoutIsRow = false;
        _layoutGap = 0d;
        _layoutHeight = 0d;
        _layoutContentWidth = 0d;
        _layoutSplitterCenters = Array.Empty<double>();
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

    private double EffectiveGap
    {
        get
        {
            var gap = Gap;
            return double.IsFinite(gap) && gap > 0d ? gap : 0d;
        }
    }

    private double[] ResolveEffectiveWidths(int count)
    {
        if (_previewWidths is { Length: var previewCount } preview &&
            previewCount == count &&
            TryNormalizePreview(preview, out var normalizedPreview))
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

    private static double[] ComputeColumnWidths(
        double availableWidth,
        int count,
        double gap,
        double[] ratios,
        out double contentWidth)
    {
        var totalGap = gap * (count - 1);
        contentWidth = Math.Max(0d, availableWidth - totalGap);
        if (!double.IsFinite(contentWidth))
        {
            contentWidth = 0d;
        }

        var widths = new double[count];
        for (var i = 0; i < count; i++)
        {
            var ratio = i < ratios.Length ? ratios[i] : 0d;
            var width = contentWidth * ratio;
            if (!double.IsFinite(width) || width <= 0d)
            {
                width = 0d;
            }

            widths[i] = width;
        }

        return widths;
    }

    private static bool TryNormalizePreview(IReadOnlyList<double> widths, out double[] normalized)
    {
        normalized = Array.Empty<double>();
        if (widths.Count == 0)
        {
            return false;
        }

        var sum = 0d;
        for (var i = 0; i < widths.Count; i++)
        {
            var width = widths[i];
            if (!double.IsFinite(width) || width < 0d)
            {
                return false;
            }

            sum += width;
        }

        if (!double.IsFinite(sum) || sum <= 0d)
        {
            return false;
        }

        normalized = new double[widths.Count];
        for (var i = 0; i < widths.Count; i++)
        {
            var ratio = widths[i] / sum;
            if (!double.IsFinite(ratio) || ratio < 0d)
            {
                normalized = Array.Empty<double>();
                return false;
            }

            normalized[i] = ratio;
        }

        return true;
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

    private bool IsRow(double width)
    {
        return double.IsFinite(width) && width >= Breakpoint;
    }

    private List<Control> GetVisibleChildren()
    {
        var result = new List<Control>();
        foreach (var child in Children)
        {
            if (child.IsVisible)
            {
                result.Add(child);
            }
        }

        return result;
    }

    private sealed class SplitterIndicatorVisual : Control
    {
        private readonly ColumnListPanel _owner;

        public SplitterIndicatorVisual(ColumnListPanel owner)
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

/// <summary>
/// Carries the normalized column ratios proposed by a splitter drag release.
/// </summary>
public sealed class ColumnResizeEventArgs : EventArgs
{
    public ColumnResizeEventArgs(IReadOnlyList<double> widths)
    {
        ArgumentNullException.ThrowIfNull(widths);
        Widths = widths.ToArray();
    }

    public IReadOnlyList<double> Widths { get; }
}
