using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Views;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Controls;

public partial class EditorSurface
{
    private bool _cursorHandlersInstalled;
    private EditorViewModel? _cursorSubscribedEditor;
    private bool _hasCursorHoverPoint;
    private Point _lastCursorPoint;
    private PointerType _lastCursorPointerType = PointerType.Mouse;
    private bool _cursorOverInteractiveControl;
    private bool _dragCursorActive;
    private ScrollViewer? _cursorScrollViewer;
    private EditorCursorKind _currentCursorKind = EditorCursorKind.Arrow;

    /// <summary>The semantic cursor currently applied to the surface by hover or drag state.</summary>
    public EditorCursorKind CurrentCursorKind => _currentCursorKind;

    /// <summary>True while the surface is showing the text I-beam cursor.</summary>
    public bool IsTextCursorActive => _currentCursorKind == EditorCursorKind.IBeam;

    partial void OnApplyTemplateCursorPartial()
    {
        if (!_cursorHandlersInstalled)
        {
            _cursorHandlersInstalled = true;
            AddHandler(
                PointerMovedEvent,
                OnCursorPointerMoved,
                RoutingStrategies.Tunnel,
                handledEventsToo: true);
            AddHandler(
                PointerExitedEvent,
                OnCursorPointerExited,
                RoutingStrategies.Tunnel,
                handledEventsToo: true);
            AttachedToVisualTree += OnCursorAttachedToVisualTree;
            DetachedFromVisualTree += OnCursorDetachedFromVisualTree;
        }

        HookCursorEditor(Editor);
        HookCursorScrollViewer();
        ApplyCursor(EditorCursorKind.Arrow);
    }

    partial void OnEditorChangedCursorPartial()
    {
        HookCursorEditor(Editor);
        _dragCursorActive = false;
        _hasCursorHoverPoint = false;
        _cursorOverInteractiveControl = false;
        ApplyCursor(EditorCursorKind.Arrow);
    }

    /// <summary>
    /// Clears the stored hover position and restores the arrow cursor when the pointer has
    /// moved onto chrome layered above the surface, such as the gutter buttons or menus.
    /// An active block drag keeps the grabbing cursor until the drag is torn down.
    /// </summary>
    internal void ClearHoverCursor()
    {
        _hasCursorHoverPoint = false;
        _cursorOverInteractiveControl = false;
        if (!_dragCursorActive)
        {
            ApplyCursor(EditorCursorKind.Arrow);
        }
    }

    /// <summary>
    /// Applies the grabbing cursor across the surface while a gutter block drag is active
    /// and recomputes the ordinary hover cursor when the drag ends. Called by
    /// <see cref="UneditorView"/> at drag threshold crossing and every drag teardown path.
    /// </summary>
    internal void SetBlockDragCursor(bool active)
    {
        if (_dragCursorActive == active)
        {
            return;
        }

        _dragCursorActive = active;
        if (active)
        {
            ApplyCursor(EditorCursorKind.Grabbing);
            return;
        }

        RecomputeCursorFromHover();
    }

    private void OnCursorAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        EditorCursors.UseCustomCursorsChanged += OnCursorModeChanged;
        LayoutUpdated += OnCursorLayoutUpdated;
        HookCursorEditor(Editor);
        HookCursorScrollViewer();
        RecomputeCursorFromHover();
    }

    private void OnCursorDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        EditorCursors.UseCustomCursorsChanged -= OnCursorModeChanged;
        LayoutUpdated -= OnCursorLayoutUpdated;
        UnhookCursorScrollViewer();
        _dragCursorActive = false;
        _hasCursorHoverPoint = false;
        _cursorOverInteractiveControl = false;
        HookCursorEditor(null);
        ApplyCursor(EditorCursorKind.Arrow);
    }

    private void OnCursorModeChanged(object? sender, EventArgs e)
    {
        if (_dragCursorActive)
        {
            ApplyCursor(EditorCursorKind.Grabbing);
            return;
        }

        RecomputeCursorFromHover();
    }

    private void OnCursorLayoutUpdated(object? sender, EventArgs e)
    {
        if (_hasCursorHoverPoint && !_dragCursorActive)
        {
            RecomputeCursorFromHover();
        }
    }

    private void OnCursorScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (_hasCursorHoverPoint && !_dragCursorActive)
        {
            RecomputeCursorFromHover();
        }
    }

    private void HookCursorScrollViewer()
    {
        if (ReferenceEquals(_cursorScrollViewer, _scrollViewer))
        {
            return;
        }

        if (_cursorScrollViewer is not null)
        {
            _cursorScrollViewer.ScrollChanged -= OnCursorScrollChanged;
        }

        _cursorScrollViewer = _scrollViewer;
        if (_cursorScrollViewer is not null)
        {
            _cursorScrollViewer.ScrollChanged += OnCursorScrollChanged;
        }
    }

    private void UnhookCursorScrollViewer()
    {
        if (_cursorScrollViewer is null)
        {
            return;
        }

        _cursorScrollViewer.ScrollChanged -= OnCursorScrollChanged;
        _cursorScrollViewer = null;
    }

    partial void OnEditorStateChangedCursorPartial()
    {
        if (_hasCursorHoverPoint && !_dragCursorActive)
        {
            RecomputeCursorFromHover();
        }
    }

    private void HookCursorEditor(EditorViewModel? editor)
    {
        if (ReferenceEquals(_cursorSubscribedEditor, editor))
        {
            return;
        }

        if (_cursorSubscribedEditor is not null)
        {
            _cursorSubscribedEditor.PropertyChanged -= OnCursorEditorPropertyChanged;
        }

        _cursorSubscribedEditor = editor;
        if (_cursorSubscribedEditor is not null)
        {
            _cursorSubscribedEditor.PropertyChanged += OnCursorEditorPropertyChanged;
        }
    }

    private void OnCursorEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(EditorViewModel.IsEditable))
        {
            return;
        }

        RecomputeCursorFromHover();
    }

    private void OnCursorPointerMoved(object? sender, PointerEventArgs e)
    {
        var point = e.GetPosition(this);
        var withinBounds = Bounds.Width > 0d &&
            Bounds.Height > 0d &&
            new Rect(Bounds.Size).Contains(point);
        if (!withinBounds)
        {
            _hasCursorHoverPoint = false;
            if (!_dragCursorActive)
            {
                ApplyCursor(EditorCursorKind.Arrow);
            }

            return;
        }

        _lastCursorPoint = point;
        _lastCursorPointerType = e.Pointer.Type;
        _hasCursorHoverPoint = true;
        _cursorOverInteractiveControl = IsInteractiveCursorSource(e.Source);

        if (_dragCursorActive)
        {
            ApplyCursor(EditorCursorKind.Grabbing);
            return;
        }

        ApplyCursor(ComputeHoverCursor(e.Pointer.Type));
    }

    private void OnCursorPointerExited(object? sender, PointerEventArgs e)
    {
        _hasCursorHoverPoint = false;
        _cursorOverInteractiveControl = false;
        if (!_dragCursorActive)
        {
            ApplyCursor(EditorCursorKind.Arrow);
        }
    }

    private void RecomputeCursorFromHover()
    {
        if (_dragCursorActive)
        {
            ApplyCursor(EditorCursorKind.Grabbing);
            return;
        }

        if (!_hasCursorHoverPoint)
        {
            ApplyCursor(EditorCursorKind.Arrow);
            return;
        }

        ApplyCursor(ComputeHoverCursor(_lastCursorPointerType));
    }

    private EditorCursorKind ComputeHoverCursor(PointerType pointerType)
    {
        var editor = Editor;
        if (editor is null || pointerType == PointerType.Touch)
        {
            return EditorCursorKind.Arrow;
        }

        if (_cursorOverInteractiveControl)
        {
            return EditorCursorKind.Arrow;
        }

        if (!TryGetTextLineAtPoint(_lastCursorPoint, out var line, out _, out var localPoint))
        {
            return EditorCursorKind.Arrow;
        }

        // Link runs advertise the hand pointer even in read-only editors; editable body text
        // keeps the I-beam and read-only non-link text falls back to the arrow.
        if (line.TryGetLinkAt(localPoint, out _))
        {
            return EditorCursorKind.Pointer;
        }

        return editor.IsEditable ? EditorCursorKind.IBeam : EditorCursorKind.Arrow;
    }

    private bool IsInteractiveCursorSource(object? source)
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
                or TextBox
                or SelectingItemsControl
                or RangeBase
                or Thumb
                or PageHeaderView
                or MathBlockView)
            {
                return true;
            }
        }

        return false;
    }

    private bool TryGetTextLineAtPoint(
        Point pointInSurface,
        out RichTextLine line,
        out TextBlockViewModel block,
        out Point localPoint)
    {
        line = null!;
        block = null!;
        localPoint = default;
        if (Bounds.Width <= 0d ||
            Bounds.Height <= 0d ||
            !new Rect(Bounds.Size).Contains(pointInSurface))
        {
            return false;
        }

        if (_scrollViewer is not null)
        {
            var viewportTopLeft = _scrollViewer.TranslatePoint(default, this);
            var viewportBottomRight = _scrollViewer.TranslatePoint(
                new Point(_scrollViewer.Bounds.Width, _scrollViewer.Bounds.Height),
                this);
            if (viewportTopLeft is null ||
                viewportBottomRight is null ||
                !NormalizeRect(viewportTopLeft.Value, viewportBottomRight.Value).Contains(pointInSurface))
            {
                return false;
            }
        }

        foreach (var (candidate, candidateBlock) in EnumerateRealizedLines())
        {
            if (!candidate.IsEffectivelyVisible ||
                candidate.Bounds.Width <= 0d ||
                candidate.Bounds.Height <= 0d)
            {
                continue;
            }

            if (!TryTransformRect(new Rect(candidate.Bounds.Size), candidate, out var bounds))
            {
                continue;
            }

            if (!bounds.Contains(pointInSurface))
            {
                continue;
            }

            var translated = this.TranslatePoint(pointInSurface, candidate);
            if (translated is null)
            {
                return false;
            }

            line = candidate;
            block = candidateBlock;
            localPoint = translated.Value;
            return true;
        }

        return false;
    }

    private void ApplyCursor(EditorCursorKind kind)
    {
        var cursor = CursorFor(kind);
        if (_currentCursorKind == kind && ReferenceEquals(Cursor, cursor))
        {
            return;
        }

        _currentCursorKind = kind;
        if (!ReferenceEquals(Cursor, cursor))
        {
            Cursor = cursor;
        }
    }

    private static Cursor? CursorFor(EditorCursorKind kind)
    {
        return kind switch
        {
            EditorCursorKind.IBeam => EditorCursors.IBeam,
            EditorCursorKind.Grab => EditorCursors.Grab,
            EditorCursorKind.Grabbing => EditorCursors.Grabbing,
            EditorCursorKind.Pointer => EditorCursors.Pointer,
            EditorCursorKind.ResizeHorizontal => EditorCursors.ResizeHorizontal,
            _ => EditorCursors.Arrow,
        };
    }
}
