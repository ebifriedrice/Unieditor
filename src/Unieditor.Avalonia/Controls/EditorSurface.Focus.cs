using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Views;

namespace Unieditor.Avalonia.Controls;

public partial class EditorSurface
{
    private TopLevel? _clickAwayTopLevel;

    private void HookClickAwayTopLevel()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (ReferenceEquals(_clickAwayTopLevel, topLevel))
        {
            return;
        }

        UnhookClickAwayTopLevel();
        _clickAwayTopLevel = topLevel;
        if (_clickAwayTopLevel is not null)
        {
            _clickAwayTopLevel.AddHandler(
                PointerPressedEvent,
                OnTopLevelPointerPressedForClickAway,
                RoutingStrategies.Bubble,
                handledEventsToo: true);
        }
    }

    private void UnhookClickAwayTopLevel()
    {
        if (_clickAwayTopLevel is null)
        {
            return;
        }

        _clickAwayTopLevel.RemoveHandler(PointerPressedEvent, OnTopLevelPointerPressedForClickAway);
        _clickAwayTopLevel = null;
    }

    private void OnTopLevelPointerPressedForClickAway(object? sender, PointerPressedEventArgs e)
    {
        if (e.Pointer.Type == PointerType.Touch || !_isAttached)
        {
            return;
        }

        var focusManager = _clickAwayTopLevel?.FocusManager;
        if (focusManager is null)
        {
            return;
        }

        if (e.Source is Visual source && IsEditorTextInputOrCaretSource(source))
        {
            return;
        }

        var point = e.GetPosition(this);
        if (new Rect(Bounds.Size).Contains(point) && TryHitTest(point, out _))
        {
            return;
        }

        var focused = focusManager.GetFocusedElement();
        if (focused is null)
        {
            return;
        }

        if (!ReferenceEquals(focused, this) && focused is not TextBox)
        {
            return;
        }

        focusManager.Focus(null, NavigationMethod.Unspecified, KeyModifiers.None);
    }

    private bool IsEditorTextInputOrCaretSource(Visual source)
    {
        for (Visual? current = source; current is not null; current = current.GetVisualParent())
        {
            if (current is TextBox or RichTextLine or MathBlockView)
            {
                return true;
            }

            if (current is SelectionToolbarView)
            {
                return false;
            }

            if (current is UnieditorView)
            {
                return true;
            }

            if (ReferenceEquals(current, this) || current is TopLevel)
            {
                return false;
            }
        }

        return false;
    }
}
