using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Controls;

public partial class EditorSurface
{
    private const double MultiClickDistance = 6d;

    private static readonly TimeSpan MultiClickInterval = TimeSpan.FromMilliseconds(500);

    private readonly Func<DateTime> _clock;

    private IPointer? _activePointer;
    private bool _isPointerDown;
    private bool _isDragging;
    private DateTime _lastClickTime = DateTime.MinValue;
    private Point _lastClickPoint;
    private int _clickCount;

    public EditorSurface()
        : this(static () => DateTime.UtcNow)
    {
    }

    internal EditorSurface(Func<DateTime> clock)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    partial void OnEditorChangedPointerPartial(EditorViewModel? oldEditor, EditorViewModel? newEditor)
    {
        EndPointerDrag(releaseCapture: true);
    }

    partial void OnDetachedPointerPartial()
    {
        EndPointerDrag(releaseCapture: true);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var editor = Editor;
        if (e.Handled || editor is null || IsFromInteractiveControl(e.Source))
        {
            base.OnPointerPressed(e);
            return;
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

        Focus();
        ResetVerticalGoalPartial();

        if (!editor.IsEditable)
        {
            base.OnPointerPressed(e);
            return;
        }

        RequestInputPaneActivation();

        if (!TryResolvePointerPosition(point, out var position))
        {
            base.OnPointerPressed(e);
            return;
        }

        _pointerInteractionActive = true;
        bool shifted = (e.KeyModifiers & global::Avalonia.Input.KeyModifiers.Shift) != 0;
        int clickCount = UpdateClickCount(point);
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
        if (!_isPointerDown ||
            _activePointer is null ||
            !ReferenceEquals(e.Pointer, _activePointer))
        {
            base.OnPointerReleased(e);
            return;
        }

        EndPointerDrag(releaseCapture: true);
        e.Handled = true;
        base.OnPointerReleased(e);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        if (_activePointer is not null && ReferenceEquals(e.Pointer, _activePointer))
        {
            EndPointerDrag(releaseCapture: false);
        }

        base.OnPointerCaptureLost(e);
    }

    private void EndPointerDrag(bool releaseCapture)
    {
        var pointer = _activePointer;
        _activePointer = null;
        _isPointerDown = false;
        _isDragging = false;
        _pointerInteractionActive = false;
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
                || current is RangeBase)
            {
                return true;
            }
        }

        return false;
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
