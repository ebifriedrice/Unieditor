using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Unieditor.ViewModels.Toolbar;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Persistent touch editing toolbar docked at the bottom of <see cref="UnieditorView"/>, above
/// the soft keyboard. The action strip scrolls horizontally with hidden scrollbars and a
/// touch-drag recognizer that cancels button clicks once movement passes a small threshold;
/// the keyboard-hide button stays pinned on the right. No control in this view accepts focus,
/// so tapping actions keeps the editor surface focused and the IME attached.
/// </summary>
public partial class MobileToolbarView : UserControl
{
    private const double ScrollDragSlop = 6d;
    private const double OffsetEpsilon = 0.01d;

    public static readonly StyledProperty<MobileToolbarViewModel?> ToolbarProperty =
        AvaloniaProperty.Register<MobileToolbarView, MobileToolbarViewModel?>(nameof(Toolbar));

    private IPointer? _scrollPointer;
    private Point _scrollStartPoint;
    private Vector _scrollStartOffset;
    private bool _scrollCandidate;
    private bool _scrollDragging;

    public MobileToolbarView()
    {
        InitializeComponent();
        PART_Scroller.AddHandler(
            PointerPressedEvent,
            OnScrollerPointerPressed,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        PART_Scroller.AddHandler(
            PointerMovedEvent,
            OnScrollerPointerMoved,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        PART_Scroller.AddHandler(
            PointerReleasedEvent,
            OnScrollerPointerReleased,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        PART_Scroller.PointerCaptureLost += OnScrollerPointerCaptureLost;
    }

    public MobileToolbarViewModel? Toolbar
    {
        get => GetValue(ToolbarProperty);
        set => SetValue(ToolbarProperty, value);
    }

    public MobileToolbarViewModel? ActiveToolbar =>
        Toolbar ?? DataContext as MobileToolbarViewModel;

    public ScrollViewer Scroller => PART_Scroller;

    public Button InsertButton => PART_InsertButton;

    public Button TurnIntoButton => PART_TurnIntoButton;

    public Border ContentEditableIndicator => PART_ContentEditableIndicator;

    public Button LinkButton => PART_LinkButton;

    public Button ColorButton => PART_ColorButton;

    public Button MoreButton => PART_MoreButton;

    public Button HideKeyboardButton => PART_HideKeyboardButton;

    public event EventHandler? InsertRequested;

    public event EventHandler? TurnIntoRequested;

    public event EventHandler? ColorRequested;

    public event EventHandler? MoreRequested;

    public event EventHandler? HideKeyboardRequested;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ToolbarProperty)
        {
            var toolbar = change.GetNewValue<MobileToolbarViewModel?>();
            if (toolbar is not null)
            {
                DataContext = toolbar;
            }
            else if (DataContext is MobileToolbarViewModel)
            {
                DataContext = null;
            }
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ClearScrollDrag(releaseCapture: true);
        base.OnDetachedFromVisualTree(e);
    }

    private void OnInsertClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        InsertRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnTurnIntoClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        TurnIntoRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnColorClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        ColorRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnMoreClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        MoreRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnHideKeyboardClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        HideKeyboardRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnScrollerPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Touch)
        {
            return;
        }

        var current = e.GetCurrentPoint(PART_Scroller);
        if (!current.Properties.IsLeftButtonPressed || !e.Pointer.IsPrimary)
        {
            return;
        }

        _scrollPointer = e.Pointer;
        _scrollStartPoint = e.GetPosition(PART_Scroller);
        _scrollStartOffset = PART_Scroller.Offset;
        _scrollCandidate = true;
        _scrollDragging = false;
    }

    private void OnScrollerPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_scrollCandidate ||
            _scrollPointer is null ||
            !ReferenceEquals(e.Pointer, _scrollPointer) ||
            e.Pointer.Type != PointerType.Touch)
        {
            return;
        }

        var point = e.GetPosition(PART_Scroller);
        double dx = point.X - _scrollStartPoint.X;
        if (!_scrollDragging)
        {
            double dy = point.Y - _scrollStartPoint.Y;
            if (Math.Abs(dx) < ScrollDragSlop || Math.Abs(dx) <= Math.Abs(dy))
            {
                return;
            }

            _scrollDragging = true;
            e.Pointer.Capture(PART_Scroller);
        }

        e.Handled = true;
        var extent = PART_Scroller.Extent;
        var viewport = PART_Scroller.Viewport;
        double maxX = Math.Max(0d, extent.Width - viewport.Width);
        double x = Math.Clamp(_scrollStartOffset.X - dx, 0d, maxX);
        if (Math.Abs(x - PART_Scroller.Offset.X) > OffsetEpsilon)
        {
            PART_Scroller.Offset = new Vector(x, PART_Scroller.Offset.Y);
        }
    }

    private void OnScrollerPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_scrollCandidate ||
            _scrollPointer is null ||
            !ReferenceEquals(e.Pointer, _scrollPointer))
        {
            return;
        }

        bool wasDragging = _scrollDragging;
        ClearScrollDrag(releaseCapture: true);
        if (wasDragging)
        {
            e.Handled = true;
        }
    }

    private void OnScrollerPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (_scrollPointer is not null && ReferenceEquals(e.Pointer, _scrollPointer))
        {
            ClearScrollDrag(releaseCapture: false);
        }
    }

    private void ClearScrollDrag(bool releaseCapture)
    {
        var pointer = _scrollPointer;
        _scrollPointer = null;
        _scrollCandidate = false;
        _scrollDragging = false;
        if (releaseCapture &&
            pointer is not null &&
            ReferenceEquals(pointer.Captured, PART_Scroller))
        {
            pointer.Capture(null);
        }
    }
}
