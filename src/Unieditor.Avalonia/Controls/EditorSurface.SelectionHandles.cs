using Avalonia;
using Avalonia.Controls;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Controls;

public partial class EditorSurface
{
    private SelectionHandleOverlay? _selectionHandleOverlay;
    private ScrollViewer? _selectionHandleScrollViewer;
    private bool _selectionHandlesAttached;
    private bool _selectionHandlesLayoutHooked;
    private bool _selectionHandlesSizeHooked;
    private bool _selectionHandlesScrollHooked;
    private bool _isUpdatingSelectionHandles;

    /// <summary>
    /// True while the editor surface currently has the touch-originated selection flag set.
    /// The flag survives toolbar commands and scrolling, and is cleared by a collapsing
    /// selection, mouse or keyboard input, detaching, or swapping the editor.
    /// </summary>
    internal bool IsTouchSelectionActive => _touchSelectionActive;

    /// <summary>
    /// Returns the visual knob centers for the currently displayed touch selection handles
    /// in surface coordinates. Returns false when handles are hidden, the selection is
    /// collapsed, or an endpoint cannot be resolved to a realized text line.
    /// </summary>
    public bool TryGetSelectionHandleCenters(out Point startCenter, out Point endCenter)
    {
        if (!TryComputeSelectionHandleAnchors(
                out var startAnchor,
                out var endAnchor,
                ensureLayout: true))
        {
            startCenter = default;
            endCenter = default;
            return false;
        }

        startCenter = SelectionHandleMetrics.GetKnobCenter(startAnchor);
        endCenter = SelectionHandleMetrics.GetKnobCenter(endAnchor);
        return true;
    }

    private void ConnectSelectionHandles(SelectionHandleOverlay? overlay)
    {
        _selectionHandleOverlay = overlay;
        RefreshSelectionHandles(ensureLayout: false);
    }

    private void HookSelectionHandlesViewport()
    {
        _selectionHandlesAttached = true;
        if (!_selectionHandlesLayoutHooked)
        {
            LayoutUpdated += OnSelectionHandlesLayoutUpdated;
            _selectionHandlesLayoutHooked = true;
        }

        if (!_selectionHandlesSizeHooked)
        {
            SizeChanged += OnSelectionHandlesSizeChanged;
            _selectionHandlesSizeHooked = true;
        }

        HookSelectionHandleScrollViewer(ScrollViewer);
        RefreshSelectionHandles(ensureLayout: false);
    }

    private void UnhookSelectionHandlesViewport()
    {
        _selectionHandlesAttached = false;
        if (_selectionHandlesLayoutHooked)
        {
            LayoutUpdated -= OnSelectionHandlesLayoutUpdated;
            _selectionHandlesLayoutHooked = false;
        }

        if (_selectionHandlesSizeHooked)
        {
            SizeChanged -= OnSelectionHandlesSizeChanged;
            _selectionHandlesSizeHooked = false;
        }

        HookSelectionHandleScrollViewer(null);
        HideSelectionHandles();
    }

    private void HookSelectionHandleScrollViewer(ScrollViewer? scrollViewer)
    {
        if (ReferenceEquals(_selectionHandleScrollViewer, scrollViewer))
        {
            return;
        }

        if (_selectionHandleScrollViewer is not null && _selectionHandlesScrollHooked)
        {
            _selectionHandleScrollViewer.ScrollChanged -= OnSelectionHandlesScrollChanged;
            _selectionHandlesScrollHooked = false;
        }

        _selectionHandleScrollViewer = scrollViewer;
        if (_selectionHandlesAttached &&
            _selectionHandleScrollViewer is not null &&
            !_selectionHandlesScrollHooked)
        {
            _selectionHandleScrollViewer.ScrollChanged += OnSelectionHandlesScrollChanged;
            _selectionHandlesScrollHooked = true;
        }
    }

    private void OnSelectionHandlesLayoutUpdated(object? sender, EventArgs e)
    {
        if (_selectionHandlesAttached && (_touchSelectionActive || IsSelectionHandleOverlayVisible()))
        {
            RefreshSelectionHandles(ensureLayout: false);
        }
    }

    private void OnSelectionHandlesSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (_selectionHandlesAttached && (_touchSelectionActive || IsSelectionHandleOverlayVisible()))
        {
            RefreshSelectionHandles(ensureLayout: false);
        }
    }

    private void OnSelectionHandlesScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (_selectionHandlesAttached && (_touchSelectionActive || IsSelectionHandleOverlayVisible()))
        {
            RefreshSelectionHandles(ensureLayout: false);
        }
    }

    private bool IsSelectionHandleOverlayVisible()
    {
        return _selectionHandleOverlay?.IsVisible == true;
    }

    private void RefreshSelectionHandles(bool ensureLayout)
    {
        if (_isUpdatingSelectionHandles)
        {
            return;
        }

        _isUpdatingSelectionHandles = true;
        try
        {
            var overlay = _selectionHandleOverlay;
            if (overlay is null)
            {
                return;
            }

            if (!TryComputeSelectionHandleAnchors(out var startAnchor, out var endAnchor, ensureLayout))
            {
                if (overlay.IsVisible)
                {
                    overlay.IsVisible = false;
                }

                return;
            }

            if (!overlay.IsVisible)
            {
                overlay.IsVisible = true;
            }

            if (overlay.StartAnchor != startAnchor)
            {
                overlay.StartAnchor = startAnchor;
            }

            if (overlay.EndAnchor != endAnchor)
            {
                overlay.EndAnchor = endAnchor;
            }
        }
        finally
        {
            _isUpdatingSelectionHandles = false;
        }
    }

    private void HideSelectionHandles()
    {
        if (_selectionHandleOverlay is not null && _selectionHandleOverlay.IsVisible)
        {
            _selectionHandleOverlay.IsVisible = false;
        }
    }

    private bool TryComputeSelectionHandleAnchors(
        out Point startAnchor,
        out Point endAnchor,
        bool ensureLayout)
    {
        startAnchor = default;
        endAnchor = default;
        var editor = Editor;
        if (!_touchSelectionActive || editor is null || !editor.IsEditable)
        {
            return false;
        }

        var selection = editor.Selection;
        if (selection is null || selection.IsCollapsed)
        {
            return false;
        }

        if (!TryResolveSelectionEndpointAnchor(selection.Start, out startAnchor, ensureLayout) ||
            !TryResolveSelectionEndpointAnchor(selection.End, out endAnchor, ensureLayout))
        {
            startAnchor = default;
            endAnchor = default;
            return false;
        }

        return true;
    }

    private bool TryResolveSelectionEndpointAnchor(
        DocumentPosition position,
        out Point anchor,
        bool ensureLayout)
    {
        anchor = default;
        var editor = Editor;
        if (editor is null ||
            !editor.TryFindBlock(position.Path, out var block) ||
            block is not TextBlockViewModel textBlock)
        {
            return false;
        }

        if (ensureLayout)
        {
            EnsureLayoutPass();
        }

        var line = FindLine(textBlock);
        if (line is null)
        {
            return false;
        }

        var caret = line.GetCaretRect(position.Offset);
        if (!TryTransformRect(caret, line, out var rectInSurface))
        {
            return false;
        }

        anchor = new Point(rectInSurface.X, rectInSurface.Bottom);
        return true;
    }

    private bool TryHitSelectionHandle(Point pointInSurface, out bool isStartHandle)
    {
        isStartHandle = false;
        if (!_touchSelectionActive)
        {
            return false;
        }

        if (!TryComputeSelectionHandleAnchors(out var startAnchor, out var endAnchor, ensureLayout: true))
        {
            return false;
        }

        var startCenter = SelectionHandleMetrics.GetKnobCenter(startAnchor);
        var endCenter = SelectionHandleMetrics.GetKnobCenter(endAnchor);
        double startDistance = Distance(pointInSurface, startCenter);
        double endDistance = Distance(pointInSurface, endCenter);
        bool withinStart = startDistance <= SelectionHandleMetrics.HitRadius;
        bool withinEnd = endDistance <= SelectionHandleMetrics.HitRadius;
        if (!withinStart && !withinEnd)
        {
            return false;
        }

        if (withinStart && withinEnd)
        {
            isStartHandle = startDistance <= endDistance;
            return true;
        }

        isStartHandle = withinStart;
        return true;
    }

    private void SyncTouchSelectionWithState()
    {
        if (!_touchSelectionActive)
        {
            RefreshSelectionHandles(ensureLayout: false);
            return;
        }

        var selection = Editor?.Selection;
        if (selection is null)
        {
            _touchSelectionActive = false;
        }
        else if (selection.IsCollapsed && !IsTouchSelectionDragInProgress())
        {
            _touchSelectionActive = false;
        }

        RefreshSelectionHandles(ensureLayout: false);
    }

    private void ResetTouchSelectionState()
    {
        CancelLongPressTimer();
        _longPressBaseSelection = null;
        _touchSelectionActive = false;
        HideSelectionHandles();
    }

    /// <summary>
    /// Clears the touch-selection origin when mouse or keyboard input is observed outside the
    /// surface event path, such as while tapping a toolbar button in a hosting view.
    /// </summary>
    internal void NotifyNonTouchInput()
    {
        ClearTouchSelectionForNonTouchInput();
    }

    private void ClearTouchSelectionForNonTouchInput()
    {
        if (!_touchSelectionActive)
        {
            return;
        }

        _touchSelectionActive = false;
        RefreshSelectionHandles(ensureLayout: false);
    }
}
