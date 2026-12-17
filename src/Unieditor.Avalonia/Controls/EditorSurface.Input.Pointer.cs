using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Controls;

public partial class EditorSurface
{
    private const double MultiClickDistance = 6d;
    private const double TouchScrollSlop = 8d;

    private static readonly TimeSpan MultiClickInterval = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan LongPressInterval = TimeSpan.FromMilliseconds(500);

    private enum TouchGestureState
    {
        None,
        PendingTap,
        Scrolling,
        HorizontalScrolling,
        Suppressed,
        LongPressArmed,
        BlockDragging,
        HandleDragging,
    }

    private readonly Func<DateTime> _clock;
    private ILongPressScheduler _longPressScheduler;

    private IPointer? _activePointer;
    private IPointer? _passiveTouchPointer;
    private Point _passiveTouchStartPoint;
    private Vector _passiveTouchStartOffset;
    private bool _passiveTouchScrolling;
    private bool _isPointerDown;
    private bool _isDragging;
    private bool _isTouchPointer;
    private TouchGestureState _touchGestureState;
    private Point _touchStartPoint;
    private Vector _touchStartOffset;
    private ScrollViewer? _touchHorizontalScroller;
    private Vector _touchHorizontalStartOffset;
    private DateTime _lastClickTime = DateTime.MinValue;
    private Point _lastClickPoint;
    private int _clickCount;
    private IDisposable? _longPressTimer;
    private BlockViewModel? _longPressBlock;
    private bool _touchSelectionActive;
    private DocumentPosition _handleDragAnchor;

    private ulong TouchStartTimestamp { get; set; }

    public EditorSurface()
        : this(static () => DateTime.UtcNow)
    {
    }

    internal EditorSurface(Func<DateTime> clock)
        : this(clock, longPressScheduler: null)
    {
    }

    internal EditorSurface(
        Func<DateTime> clock,
        ILongPressScheduler? longPressScheduler,
        ICaretBlinkScheduler? caretBlinkScheduler = null)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _longPressScheduler = longPressScheduler ?? new DispatcherLongPressScheduler();
        _caretBlinkScheduler = caretBlinkScheduler ?? new DispatcherCaretBlinkScheduler();
        UpdateCaretVisibility();
        AddHandler(
            PointerPressedEvent,
            OnPassiveTouchPressed,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        AddHandler(
            PointerMovedEvent,
            OnPassiveTouchMoved,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        AddHandler(
            PointerReleasedEvent,
            OnPassiveTouchReleased,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    /// <summary>
    /// Raised when a touch gesture that has been held for the long-press interval moves far
    /// enough to become a block drag. The hosting view handles the request, takes over pointer
    /// capture and renders the drag ghost, drop indicator and auto-scroll; the surface does not
    /// alter the selection itself. Setting <see cref="TouchBlockDragRequestedEventArgs.Handled"/>
    /// tells the surface the host accepted the drag.
    /// </summary>
    public event EventHandler<TouchBlockDragRequestedEventArgs>? TouchBlockDragRequested;

    internal void SetLongPressScheduler(ILongPressScheduler longPressScheduler)
    {
        _longPressScheduler = longPressScheduler ?? throw new ArgumentNullException(nameof(longPressScheduler));
    }

    partial void OnEditorChangedPointerPartial(EditorViewModel? oldEditor, EditorViewModel? newEditor)
    {
        ReleaseLinkPointerCapture();
        EndPointerDrag(releaseCapture: true);
        ClearLinkPress();
        ClearPassiveTouch(releaseCapture: true);
        ResetTouchSelectionState();
    }

    partial void OnDetachedPointerPartial()
    {
        ReleaseLinkPointerCapture();
        EndPointerDrag(releaseCapture: true);
        ClearLinkPress();
        ClearPassiveTouch(releaseCapture: true);
        ResetTouchSelectionState();
    }

    private void ReleaseLinkPointerCapture()
    {
        if (_linkPressPointer is { } pointer && ReferenceEquals(pointer.Captured, this))
        {
            pointer.Capture(null);
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var editor = Editor;
        if (e.Handled || editor is null)
        {
            base.OnPointerPressed(e);
            return;
        }

        if (e.Pointer.Type != PointerType.Touch)
        {
            ClearTouchSelectionForNonTouchInput();
        }

        var currentPoint = e.GetCurrentPoint(this);
        if (!currentPoint.Properties.IsLeftButtonPressed || !e.Pointer.IsPrimary)
        {
            base.OnPointerPressed(e);
            return;
        }

        var point = currentPoint.Position;
        if (!new Rect(Bounds.Size).Contains(point))
        {
            base.OnPointerPressed(e);
            return;
        }

        if (e.Pointer.Type == PointerType.Touch &&
            editor.IsEditable &&
            TryHitSelectionHandle(point, out var isStartHandle))
        {
            Focus();
            ResetVerticalGoalPartial();
            ResetCaretBlink();
            if (TryBeginSelectionHandleDrag(e.Pointer, point, isStartHandle, e.Timestamp))
            {
                RequestInputPaneActivation();
                e.PreventGestureRecognition();
                e.Pointer.Capture(this);
                e.Handled = true;
                return;
            }
        }

        if (IsFromInteractiveControl(e.Source))
        {
            base.OnPointerPressed(e);
            return;
        }

        Focus();
        ResetVerticalGoalPartial();
        ResetCaretBlink();

        if (e.Pointer.Type == PointerType.Touch)
        {
            if (editor.IsEditable && !IsPointInNonEditableBlock(editor, point))
            {
                RequestInputPaneActivation();
            }

            e.PreventGestureRecognition();
            BeginTouchGesture(e.Pointer, point, e.Timestamp);
            _touchHorizontalScroller = FindHorizontalTouchScroller(e.Source as Visual);
            _touchHorizontalStartOffset = _touchHorizontalScroller?.Offset ?? default;
            if (editor.IsEditable)
            {
                StartLongPressTimer();
            }

            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        if (!editor.IsEditable)
        {
            int readOnlyClickCount = UpdateClickCount(point);
            TrackLinkPress(e.Pointer, point, readOnlyClickCount, e.KeyModifiers);
            if (_linkPressPointer is not null && ReferenceEquals(_linkPressPointer, e.Pointer))
            {
                _linkPressReadOnly = true;
                e.Pointer.Capture(this);
                e.Handled = true;
                return;
            }

            base.OnPointerPressed(e);
            return;
        }

        if (!TryResolvePointerPosition(point, out var position))
        {
            base.OnPointerPressed(e);
            return;
        }

        if (!IsNonEditablePath(editor, position.Path))
        {
            RequestInputPaneActivation();
        }

        _pointerInteractionActive = true;
        bool shifted = (e.KeyModifiers & global::Avalonia.Input.KeyModifiers.Shift) != 0;
        int clickCount = UpdateClickCount(point);
        TrackLinkPress(e.Pointer, point, clickCount, e.KeyModifiers);
        bool startDrag;
        if (shifted)
        {
            if (editor.Selection is not null)
            {
                editor.ExtendSelectionTo(position);
            }
            else
            {
                editor.BeginSelection(position);
            }

            startDrag = true;
        }
        else
        {
            switch (clickCount)
            {
                case 2:
                    editor.SelectWordAt(position);
                    startDrag = false;
                    break;
                case 3:
                    editor.SelectBlockAt(position);
                    startDrag = false;
                    break;
                default:
                    editor.BeginSelection(position);
                    startDrag = true;
                    break;
            }
        }

        _isDragging = startDrag;
        _isPointerDown = true;
        _activePointer = e.Pointer;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (_linkPressPointer is not null && ReferenceEquals(e.Pointer, _linkPressPointer))
        {
            var linkPoint = e.GetCurrentPoint(this);
            if (!linkPoint.Properties.IsLeftButtonPressed)
            {
                _linkPressMoved = true;
            }
            else
            {
                MarkLinkPressMovedIfNeeded(e.Pointer, linkPoint.Position);
            }
        }

        if (e.Pointer.Type != PointerType.Touch)
        {
            ClearTouchSelectionForNonTouchInput();
        }

        var editor = Editor;
        if (!_isPointerDown ||
            _activePointer is null ||
            !ReferenceEquals(e.Pointer, _activePointer) ||
            editor is null)
        {
            base.OnPointerMoved(e);
            return;
        }

        var currentPoint = e.GetCurrentPoint(this);
        if (_isTouchPointer)
        {
            e.PreventGestureRecognition();
            UpdateTouchGesture(currentPoint.Position);
            e.Handled = true;
            return;
        }

        if (!currentPoint.Properties.IsLeftButtonPressed)
        {
            EndPointerDrag(releaseCapture: true);
            base.OnPointerMoved(e);
            return;
        }

        if (!_isDragging)
        {
            e.Handled = true;
            return;
        }

        var point = currentPoint.Position;
        if (!new Rect(Bounds.Size).Contains(point))
        {
            return;
        }

        ResetVerticalGoalPartial();
        if (!editor.IsEditable)
        {
            return;
        }

        if (TryResolvePointerPosition(point, out var position))
        {
            editor.ExtendSelectionTo(position);
        }

        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (_linkPressReadOnly &&
            _linkPressPointer is not null &&
            ReferenceEquals(e.Pointer, _linkPressPointer))
        {
            var releasePoint = e.GetPosition(this);
            TryConsumeLinkClick(e.Pointer, releasePoint);
            if (ReferenceEquals(e.Pointer.Captured, this))
            {
                e.Pointer.Capture(null);
            }

            e.Handled = true;
            base.OnPointerReleased(e);
            return;
        }

        if (!_isPointerDown ||
            _activePointer is null ||
            !ReferenceEquals(e.Pointer, _activePointer))
        {
            base.OnPointerReleased(e);
            return;
        }

        if (_isTouchPointer)
        {
            var releasePoint = e.GetCurrentPoint(this).Position;
            var state = _touchGestureState;
            var pressPoint = _touchStartPoint;
            var longPressBlock = _longPressBlock;
            bool isTap = state == TouchGestureState.PendingTap &&
                IsWithinTouchSlop(releasePoint);
            bool selectWord = state == TouchGestureState.LongPressArmed &&
                IsWithinTouchSlop(releasePoint);
            bool keepSelection = state == TouchGestureState.HandleDragging;
            EndPointerDrag(releaseCapture: true);
            if (selectWord)
            {
                ApplyLongPressWordSelection(pressPoint, longPressBlock);
            }
            else if (keepSelection)
            {
                var selection = Editor?.Selection;
                _touchSelectionActive = selection is { IsCollapsed: false };
                RefreshSelectionHandles(ensureLayout: false);
            }
            else if (isTap)
            {
                ApplyTouchTap(releasePoint);
            }

            e.Handled = true;
            base.OnPointerReleased(e);
            return;
        }

        var mouseReleasePoint = e.GetPosition(this);
        TryConsumeLinkClick(e.Pointer, mouseReleasePoint);
        EndPointerDrag(releaseCapture: true);
        e.Handled = true;
        base.OnPointerReleased(e);
    }

    private void BeginTouchGesture(IPointer pointer, Point point, ulong timestamp)
    {
        CancelLongPressTimer();
        _longPressBlock = null;
        _activePointer = pointer;
        _isPointerDown = true;
        _isDragging = false;
        _isTouchPointer = true;
        _touchGestureState = TouchGestureState.PendingTap;
        _touchStartPoint = point;
        TouchStartTimestamp = timestamp;
        _touchStartOffset = ScrollViewer?.Offset ?? default;
        _touchHorizontalScroller = null;
        _touchHorizontalStartOffset = default;
        _pointerInteractionActive = false;
    }

    private void StartLongPressTimer()
    {
        CancelLongPressTimer();
        _longPressTimer = _longPressScheduler.Schedule(LongPressInterval, OnLongPressElapsed);
    }

    private void CancelLongPressTimer()
    {
        var timer = _longPressTimer;
        _longPressTimer = null;
        timer?.Dispose();
    }

    private void OnLongPressElapsed()
    {
        var timer = _longPressTimer;
        _longPressTimer = null;
        timer?.Dispose();

        if (!_isPointerDown ||
            !_isTouchPointer ||
            _touchGestureState != TouchGestureState.PendingTap)
        {
            return;
        }

        var editor = Editor;
        if (editor is null || !editor.IsEditable)
        {
            return;
        }

        if (!new Rect(Bounds.Size).Contains(_touchStartPoint))
        {
            return;
        }

        var block = HitTestTouchBlock(_touchStartPoint);
        if (block is null ||
            !editor.TryFindBlock(block.Path, out var live) ||
            !ReferenceEquals(live, block))
        {
            _touchGestureState = TouchGestureState.Suppressed;
            return;
        }

        _longPressBlock = block;
        _touchGestureState = TouchGestureState.LongPressArmed;
    }

    private void UpdateTouchGesture(Point point)
    {
        if (_touchGestureState == TouchGestureState.LongPressArmed)
        {
            if (!IsWithinTouchSlop(point))
            {
                BeginLongPressBlockDrag(point);
            }

            return;
        }

        if (_touchGestureState == TouchGestureState.BlockDragging)
        {
            return;
        }

        if (_touchGestureState == TouchGestureState.HandleDragging)
        {
            UpdateSelectionHandleDrag(point);
            return;
        }

        if (_touchGestureState == TouchGestureState.Scrolling)
        {
            ScrollForTouch(point);
            return;
        }

        if (_touchGestureState == TouchGestureState.HorizontalScrolling)
        {
            ScrollHorizontallyForTouch(point);
            return;
        }

        if (_touchGestureState != TouchGestureState.PendingTap)
        {
            return;
        }

        double dx = point.X - _touchStartPoint.X;
        double dy = point.Y - _touchStartPoint.Y;
        double absX = Math.Abs(dx);
        double absY = Math.Abs(dy);
        if (absY > TouchScrollSlop && absY >= absX)
        {
            CancelLongPressTimer();
            _touchGestureState = TouchGestureState.Scrolling;
            ScrollForTouch(point);
        }
        else if (absX > TouchScrollSlop && absX > absY)
        {
            CancelLongPressTimer();
            if (_touchHorizontalScroller is not null)
            {
                _touchGestureState = TouchGestureState.HorizontalScrolling;
                ScrollHorizontallyForTouch(point);
            }
            else
            {
                _touchGestureState = TouchGestureState.Suppressed;
            }
        }
    }

    private void BeginLongPressBlockDrag(Point currentPoint)
    {
        var editor = Editor;
        var block = _longPressBlock;
        _longPressBlock = null;
        if (editor is null ||
            !editor.IsEditable ||
            block is null ||
            !block.IsContentEditable ||
            !editor.IsSubtreeContentEditable(block.Path) ||
            !editor.IsParentContentEditable(block.Path) ||
            !IsHandleEligible(block) ||
            !editor.TryFindBlock(block.Path, out var live) ||
            !ReferenceEquals(live, block) ||
            _activePointer is not { } pointer)
        {
            _touchGestureState = TouchGestureState.Suppressed;
            return;
        }

        _touchGestureState = TouchGestureState.BlockDragging;
        _touchSelectionActive = false;
        if (editor.Selection is { IsCollapsed: false })
        {
            editor.BeginSelection(new DocumentPosition(block.Path, 0));
        }

        RefreshSelectionHandles(ensureLayout: false);
        var args = new TouchBlockDragRequestedEventArgs(
            pointer,
            block,
            _touchStartPoint,
            currentPoint);
        TouchBlockDragRequested?.Invoke(this, args);
        if (args.Handled)
        {
            if (_activePointer is not null)
            {
                EndPointerDrag(releaseCapture: false);
                if (ReferenceEquals(pointer.Captured, this))
                {
                    pointer.Capture(null);
                }
            }

            return;
        }

        _touchGestureState = TouchGestureState.Suppressed;
    }

    private void ApplyLongPressWordSelection(Point point, BlockViewModel? block)
    {
        var editor = Editor;
        if (editor is null || !editor.IsEditable)
        {
            return;
        }

        if (!new Rect(Bounds.Size).Contains(point) || block is not TextBlockViewModel)
        {
            _touchSelectionActive = false;
            RefreshSelectionHandles(ensureLayout: false);
            return;
        }

        if (!TryResolvePointerPosition(point, out var position))
        {
            _touchSelectionActive = false;
            RefreshSelectionHandles(ensureLayout: false);
            return;
        }

        Focus();
        ResetVerticalGoalPartial();
        _pointerInteractionActive = true;
        try
        {
            _touchSelectionActive = true;
            editor.SelectWordAt(position);
            if (editor.Selection is null || editor.Selection.IsCollapsed)
            {
                _touchSelectionActive = false;
            }
        }
        finally
        {
            _pointerInteractionActive = false;
        }

        RefreshSelectionHandles(ensureLayout: false);
    }

    private bool TryBeginSelectionHandleDrag(
        IPointer pointer,
        Point point,
        bool isStartHandle,
        ulong timestamp)
    {
        var editor = Editor;
        var selection = editor?.Selection;
        if (editor is null || !editor.IsEditable || selection is null || selection.IsCollapsed)
        {
            return false;
        }

        CancelLongPressTimer();
        _longPressBlock = null;
        _activePointer = pointer;
        _isPointerDown = true;
        _isDragging = false;
        _isTouchPointer = true;
        _touchGestureState = TouchGestureState.HandleDragging;
        _touchStartPoint = point;
        TouchStartTimestamp = timestamp;
        _touchStartOffset = ScrollViewer?.Offset ?? default;
        _pointerInteractionActive = true;
        _touchSelectionActive = true;
        _handleDragAnchor = isStartHandle ? selection.End : selection.Start;
        return true;
    }

    private void UpdateSelectionHandleDrag(Point point)
    {
        var editor = Editor;
        if (editor is null || !editor.IsEditable || !new Rect(Bounds.Size).Contains(point))
        {
            return;
        }

        ResetVerticalGoalPartial();
        if (!TryResolvePointerPosition(point, out var focus))
        {
            return;
        }

        _touchSelectionActive = true;
        var next = new DocumentSelection(_handleDragAnchor, focus);
        if (editor.Selection != next)
        {
            editor.SetSelection(next);
        }

        RefreshSelectionHandles(ensureLayout: false);
    }

    private bool IsTouchSelectionDragInProgress()
    {
        return _touchGestureState == TouchGestureState.HandleDragging;
    }

    private void ScrollForTouch(Point point)
    {
        var scrollViewer = ScrollViewer;
        if (scrollViewer is null)
        {
            return;
        }

        double deltaY = point.Y - _touchStartPoint.Y;
        SetScrollOffsetY(scrollViewer, _touchStartOffset.Y - deltaY);
    }

    private ScrollViewer? FindHorizontalTouchScroller(Visual? source)
    {
        for (var current = source; current is not null; current = current.GetVisualParent())
        {
            if (current is ScrollViewer scroller &&
                !ReferenceEquals(scroller, ScrollViewer) &&
                scroller.HorizontalScrollBarVisibility != ScrollBarVisibility.Disabled &&
                scroller.Extent.Width > scroller.Viewport.Width + 0.5d)
            {
                return scroller;
            }
        }

        return null;
    }

    private void ScrollHorizontallyForTouch(Point point)
    {
        var scroller = _touchHorizontalScroller;
        if (scroller is null)
        {
            return;
        }

        double deltaX = point.X - _touchStartPoint.X;
        double maxX = Math.Max(0d, scroller.Extent.Width - scroller.Viewport.Width);
        double newX = Math.Clamp(_touchHorizontalStartOffset.X - deltaX, 0d, maxX);
        var current = scroller.Offset;
        if (Math.Abs(newX - current.X) > 0.01d)
        {
            scroller.Offset = new Vector(newX, current.Y);
        }
    }

    private static double ClampScrollOffsetY(ScrollViewer scrollViewer, double offsetY)
    {
        double maxY = Math.Max(0d, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        return Math.Clamp(offsetY, 0d, maxY);
    }

    private static void SetScrollOffsetY(ScrollViewer scrollViewer, double offsetY)
    {
        double newY = ClampScrollOffsetY(scrollViewer, offsetY);
        var current = scrollViewer.Offset;
        if (Math.Abs(newY - current.Y) > 0.01d)
        {
            scrollViewer.Offset = new Vector(current.X, newY);
        }
    }

    private bool IsWithinTouchSlop(Point point)
    {
        double dx = Math.Abs(point.X - _touchStartPoint.X);
        double dy = Math.Abs(point.Y - _touchStartPoint.Y);
        return dx <= TouchScrollSlop && dy <= TouchScrollSlop;
    }

    private void ApplyTouchTap(Point point)
    {
        var editor = Editor;
        if (editor is null)
        {
            return;
        }

        if (!new Rect(Bounds.Size).Contains(point))
        {
            return;
        }

        if (!editor.IsEditable)
        {
            int readOnlyTapCount = UpdateClickCount(point);
            if (readOnlyTapCount == 1 && TryGetLaunchUriAt(point, out var readOnlyUri))
            {
                _ = OpenLinkAsync(readOnlyUri);
            }

            return;
        }

        if (!TryResolvePointerPosition(point, out var position))
        {
            return;
        }

        ResetVerticalGoalPartial();
        _pointerInteractionActive = true;
        try
        {
            int clickCount = UpdateClickCount(point);
            _touchSelectionActive = clickCount >= 2;
            switch (clickCount)
            {
                case 2:
                    editor.SelectWordAt(position);
                    break;
                case 3:
                    editor.SelectBlockAt(position);
                    break;
                default:
                    editor.BeginSelection(position);
                    if (TryGetLaunchUriAt(point, out var uri))
                    {
                        _ = OpenLinkAsync(uri);
                    }

                    break;
            }

            if (editor.Selection is null || editor.Selection.IsCollapsed)
            {
                _touchSelectionActive = false;
            }
        }
        finally
        {
            _pointerInteractionActive = false;
        }

        RefreshSelectionHandles(ensureLayout: false);
    }

    private void EndPointerDrag(bool releaseCapture)
    {
        var pointer = _activePointer;
        CancelLongPressTimer();
        _longPressBlock = null;
        _activePointer = null;
        _isPointerDown = false;
        _isDragging = false;
        _isTouchPointer = false;
        _touchGestureState = TouchGestureState.None;
        _touchHorizontalScroller = null;
        _touchHorizontalStartOffset = default;
        _pointerInteractionActive = false;
        ClearLinkPress();
        if (releaseCapture && pointer is not null && ReferenceEquals(pointer.Captured, this))
        {
            pointer.Capture(null);
        }
    }

    private int UpdateClickCount(Point point)
    {
        var now = _clock();
        bool withinTime = now >= _lastClickTime && now - _lastClickTime <= MultiClickInterval;
        bool withinDistance = Distance(point, _lastClickPoint) <= MultiClickDistance;
        if (_clickCount > 0 && withinTime && withinDistance)
        {
            _clickCount = _clickCount >= 3 ? 1 : _clickCount + 1;
        }
        else
        {
            _clickCount = 1;
        }

        _lastClickTime = now;
        _lastClickPoint = point;
        return _clickCount;
    }

    private static double Distance(Point left, Point right)
    {
        double dx = left.X - right.X;
        double dy = left.Y - right.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private void OnPassiveTouchPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Touch)
        {
            ClearTouchSelectionForNonTouchInput();
            return;
        }

        if (!e.Pointer.IsPrimary || !ShouldTrackPassiveTouch(e.Source))
        {
            return;
        }

        var scrollViewer = ScrollViewer;
        if (scrollViewer is null)
        {
            return;
        }

        _passiveTouchPointer = e.Pointer;
        _passiveTouchStartPoint = e.GetPosition(this);
        _passiveTouchStartOffset = scrollViewer.Offset;
        _passiveTouchScrolling = false;
        e.PreventGestureRecognition();
    }

    private void OnPassiveTouchMoved(object? sender, PointerEventArgs e)
    {
        if (_passiveTouchPointer is null ||
            !ReferenceEquals(e.Pointer, _passiveTouchPointer))
        {
            return;
        }

        var point = e.GetPosition(this);
        if (!_passiveTouchScrolling)
        {
            double dx = point.X - _passiveTouchStartPoint.X;
            double dy = point.Y - _passiveTouchStartPoint.Y;
            double absX = Math.Abs(dx);
            double absY = Math.Abs(dy);
            if (absY > TouchScrollSlop && absY >= absX)
            {
                _passiveTouchScrolling = true;
                if (!ReferenceEquals(e.Pointer.Captured, this))
                {
                    e.Pointer.Capture(this);
                }
            }
            else
            {
                return;
            }
        }

        ScrollForPassiveTouch(point);
        e.Handled = true;
    }

    private void OnPassiveTouchReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_passiveTouchPointer is null ||
            !ReferenceEquals(e.Pointer, _passiveTouchPointer))
        {
            return;
        }

        bool wasScrolling = _passiveTouchScrolling;
        ClearPassiveTouch(releaseCapture: true);
        if (wasScrolling)
        {
            e.Handled = true;
        }
    }

    private bool ShouldTrackPassiveTouch(object? source)
    {
        if (source is not Visual visual)
        {
            return false;
        }

        for (Visual? current = visual;
             current is not null && !ReferenceEquals(current, this);
             current = current.GetVisualParent())
        {
            if (current is MathBlockView)
            {
                return true;
            }
        }

        return IsFromInteractiveControl(source);
    }

    private void ScrollForPassiveTouch(Point point)
    {
        var scrollViewer = ScrollViewer;
        if (scrollViewer is null)
        {
            return;
        }

        double deltaY = point.Y - _passiveTouchStartPoint.Y;
        SetScrollOffsetY(scrollViewer, _passiveTouchStartOffset.Y - deltaY);
    }

    private void ClearPassiveTouch(bool releaseCapture)
    {
        var pointer = _passiveTouchPointer;
        _passiveTouchPointer = null;
        _passiveTouchScrolling = false;
        if (releaseCapture &&
            pointer is not null &&
            ReferenceEquals(pointer.Captured, this))
        {
            pointer.Capture(null);
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        if (_linkPressPointer is not null && ReferenceEquals(e.Pointer, _linkPressPointer))
        {
            ClearLinkPress();
        }

        if (_activePointer is not null && ReferenceEquals(e.Pointer, _activePointer))
        {
            EndPointerDrag(releaseCapture: false);
        }

        if (_passiveTouchPointer is not null && ReferenceEquals(e.Pointer, _passiveTouchPointer))
        {
            _passiveTouchPointer = null;
            _passiveTouchScrolling = false;
        }

        base.OnPointerCaptureLost(e);
    }

    private bool IsFromInteractiveControl(object? source)
    {
        if (source is not Visual visual)
        {
            return false;
        }

        for (Visual? current = visual;
             current is not null && !ReferenceEquals(current, this);
             current = current.GetVisualParent())
        {
            if (current is Button
                || current is TextBox
                || current is SelectingItemsControl
                || current is RangeBase
                || current is Views.PageHeaderView
                || current is ImageBlockView
                || current is FileBlockView)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsPointInNonEditableBlock(EditorViewModel editor, Point pointInSurface)
    {
        return TryResolvePointerPosition(pointInSurface, out var position) &&
            IsNonEditablePath(editor, position.Path);
    }

    private static bool IsNonEditablePath(EditorViewModel editor, NodePath path)
    {
        return !editor.IsContentEditable(path);
    }

    private bool TryResolvePointerPosition(Point pointInSurface, out DocumentPosition position)
    {
        EnsureLayoutPass();
        if (TryHitTest(pointInSurface, out position))
        {
            return true;
        }

        if (Bounds.Width <= 0d ||
            Bounds.Height <= 0d ||
            !new Rect(0, 0, Bounds.Width, Bounds.Height).Contains(pointInSurface))
        {
            position = default;
            return false;
        }

        var realized = EnumerateRealizedLines().ToList();
        if (realized.Count == 0)
        {
            position = default;
            return false;
        }

        var editor = Editor;
        if (editor is null)
        {
            position = default;
            return false;
        }

        double minTop = double.PositiveInfinity;
        double maxBottom = double.NegativeInfinity;
        RichTextLine? bestLine = null;
        TextBlockViewModel? bestBlock = null;
        double bestDistance = double.PositiveInfinity;
        foreach (var (line, block) in realized)
        {
            if (!TryTransformRect(new Rect(line.Bounds.Size), line, out var rect))
            {
                continue;
            }

            minTop = Math.Min(minTop, rect.Top);
            maxBottom = Math.Max(maxBottom, rect.Bottom);
            double distance = DistanceToRect(pointInSurface, rect);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestLine = line;
                bestBlock = block;
            }
        }

        if (bestLine is null || bestBlock is null)
        {
            position = default;
            return false;
        }

        if (pointInSurface.Y < minTop)
        {
            var start = DocumentText.GetDocumentStartPosition(editor.State.Document);
            if (start.HasValue)
            {
                position = start.Value;
                return true;
            }
        }
        else if (pointInSurface.Y > maxBottom)
        {
            var end = DocumentText.GetDocumentEndPosition(editor.State.Document);
            if (end.HasValue)
            {
                position = end.Value;
                return true;
            }
        }

        var localPoint = this.TranslatePoint(pointInSurface, bestLine);
        if (localPoint is null)
        {
            position = default;
            return false;
        }

        double width = Math.Max(0d, bestLine.Bounds.Width);
        double height = Math.Max(0d, bestLine.Bounds.Height);
        double x = Math.Clamp(localPoint.Value.X, 0d, width);
        double y = height > 0.01d
            ? Math.Clamp(localPoint.Value.Y, 0d, height - 0.01d)
            : 0d;
        int offset = bestLine.GetOffsetFromPoint(new Point(x, y));
        int length = bestBlock.Node.Delta?.Length ?? bestLine.LogicalLength;
        position = new DocumentPosition(bestBlock.Path, Math.Clamp(offset, 0, length));
        return true;
    }

    private static double DistanceToRect(Point point, Rect rect)
    {
        double dx = point.X < rect.Left
            ? rect.Left - point.X
            : point.X > rect.Right ? point.X - rect.Right : 0d;
        double dy = point.Y < rect.Top
            ? rect.Top - point.Y
            : point.Y > rect.Bottom ? point.Y - rect.Bottom : 0d;
        return dx * dx + dy * dy;
    }
}
