using Avalonia;
using Avalonia.Input;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Input;
using Unieditor.Core.Commands;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.ViewModels;

namespace Unieditor.Avalonia.Controls;

public partial class EditorSurface
{
    private EditorViewModel? _subscribedEditor;
    private bool _isAttached;
    private bool _pointerInteractionActive = false;
    private int _externalPointerInteractionDepth;

    private bool IsPointerInteractionActive => _pointerInteractionActive || _externalPointerInteractionDepth > 0;

    /// <summary>
    /// Marks a pointer interaction owned by a nested control, such as a table handle drag, as
    /// active so document and selection updates raised during it do not scroll the page back to
    /// the caret. Dispose the returned scope when the interaction completes, is cancelled or
    /// loses pointer capture.
    /// </summary>
    internal IDisposable BeginExternalPointerInteraction()
    {
        _externalPointerInteractionDepth++;
        return new ExternalPointerInteractionScope(this);
    }

    private void EndExternalPointerInteraction()
    {
        if (_externalPointerInteractionDepth > 0)
        {
            _externalPointerInteractionDepth--;
        }
    }

    private sealed class ExternalPointerInteractionScope : IDisposable
    {
        private EditorSurface? _owner;

        public ExternalPointerInteractionScope(EditorSurface owner)
        {
            _owner = owner;
        }

        public void Dispose()
        {
            var owner = _owner;
            _owner = null;
            owner?.EndExternalPointerInteraction();
        }
    }

    private void OnEditorChanged(EditorViewModel? oldEditor, EditorViewModel? newEditor)
    {
        ResetVerticalGoalPartial();
        UpdateStateSubscription();
        OnEditorChangedPointerPartial(oldEditor, newEditor);
        OnEditorChangedClipboardPartial(oldEditor, newEditor);
        OnEditorChangedImePartial(oldEditor, newEditor);
        OnEditorChangedCaretPartial(oldEditor, newEditor);
    }

    partial void ResetVerticalGoalPartial();

    partial void TryHandleVerticalCommandPartial(EditorViewModel editor, string commandId, ref bool handled);

    partial void OnEditorChangedPointerPartial(EditorViewModel? oldEditor, EditorViewModel? newEditor);

    partial void OnEditorChangedClipboardPartial(EditorViewModel? oldEditor, EditorViewModel? newEditor);

    partial void OnEditorChangedImePartial(EditorViewModel? oldEditor, EditorViewModel? newEditor);

    partial void OnAttachedClipboardPartial();

    partial void OnDetachedClipboardPartial();

    partial void OnDetachedPointerPartial();

    partial void OnAttachedImePartial();

    partial void OnDetachedImePartial();

    partial void OnApplyTemplateImePartial();

    partial void OnAttachedCaretPartial();

    partial void OnDetachedCaretPartial();

    partial void OnEditorChangedCaretPartial(EditorViewModel? oldEditor, EditorViewModel? newEditor);

    private void UpdateStateSubscription()
    {
        var desired = _isAttached ? Editor : null;
        if (ReferenceEquals(_subscribedEditor, desired))
        {
            return;
        }

        if (_subscribedEditor is not null)
        {
            _subscribedEditor.State.Changed -= OnEditorStateChanged;
        }

        _subscribedEditor = desired;
        if (_subscribedEditor is not null)
        {
            _subscribedEditor.State.Changed += OnEditorStateChanged;
        }
    }

    partial void OnEditorStateChangedCursorPartial();

    private static bool HasCaretOrSelectionChange(EditorStateChangedEventArgs e)
    {
        return e.OldSelection != e.NewSelection
            || e.OldSelectionAnchor != e.NewSelectionAnchor
            || !e.OldPendingMarks.Equals(e.NewPendingMarks)
            || e.OldComposition != e.NewComposition;
    }

    private void OnEditorStateChanged(object? sender, EditorStateChangedEventArgs e)
    {
        if (!_isAttached)
        {
            return;
        }

        if (e.SelectionChanged || e.DocumentChanged)
        {
            ResetCaretBlink();
            SyncTouchSelectionWithState();
            if (!IsPointerInteractionActive && HasCaretOrSelectionChange(e))
            {
                BringCaretIntoView();
            }

            if (e.DocumentChanged)
            {
                OnEditorStateChangedCursorPartial();
            }
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        UpdateStateSubscription();
        AttachPageLayoutEditor(Editor);
        UpdatePageLayout();
        OnAttachedCaretPartial();
        OnAttachedClipboardPartial();
        OnAttachedImePartial();
        HookSelectionHandlesViewport();
        HookClickAwayTopLevel();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _isAttached = false;
        UpdateStateSubscription();
        AttachPageLayoutEditor(null);
        OnDetachedCaretPartial();
        OnDetachedClipboardPartial();
        OnDetachedPointerPartial();
        OnDetachedImePartial();
        UnhookSelectionHandlesViewport();
        UnhookClickAwayTopLevel();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var editor = Editor;
        if (e.Handled || editor is null || !ReferenceEquals(e.Source, this))
        {
            base.OnKeyDown(e);
            return;
        }

        ClearTouchSelectionForNonTouchInput();
        ResetCaretBlink();

        if (!AvaloniaKeyMapper.TryMapGesture(e.Key, e.KeyModifiers, out var gesture) ||
            !editor.Keymap.TryResolve(gesture, out var commandId))
        {
            base.OnKeyDown(e);
            return;
        }

        if (editor.Slash.IsOpen)
        {
            // The slash session owns Up/Down, Enter and Escape while its menu is open, so
            // give HandleKey the first look before vertical cursor navigation can move the
            // caret out from under the session.
            ResetVerticalGoalPartial();
            if (editor.HandleKey(gesture))
            {
                e.Handled = true;
                BringCaretIntoView();
                return;
            }
        }

        bool verticalHandled = false;
        TryHandleVerticalCommandPartial(editor, commandId, ref verticalHandled);
        if (verticalHandled)
        {
            e.Handled = true;
            return;
        }

        ResetVerticalGoalPartial();
        if (editor.HandleKey(gesture))
        {
            e.Handled = true;
            BringCaretIntoView();
            return;
        }

        base.OnKeyDown(e);
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        var editor = Editor;
        if (editor is null || !ReferenceEquals(e.Source, this))
        {
            base.OnTextInput(e);
            return;
        }

        ClearTouchSelectionForNonTouchInput();
        var text = e.Text;
        if (string.IsNullOrEmpty(text) || !editor.IsEditable || !editor.IsSelectionContentEditable)
        {
            base.OnTextInput(e);
            return;
        }

        ResetCaretBlink();

        if (text is "\r" or "\n" or "\r\n")
        {
            ResetVerticalGoalPartial();
            editor.InsertNewline();
            BringCaretIntoView();
            e.Handled = true;
            return;
        }

        if (TryConsumeDuplicateImeText(text))
        {
            e.Handled = true;
            return;
        }

        if (HasDisallowedControlCharacter(text))
        {
            base.OnTextInput(e);
            return;
        }

        ResetVerticalGoalPartial();
        if (editor.Input.IsComposing)
        {
            editor.Input.Commit(text);
        }
        else
        {
            editor.InsertText(text);
        }

        BringCaretIntoView();
        e.Handled = true;
    }

    private static bool HasDisallowedControlCharacter(string text)
    {
        foreach (var character in text)
        {
            if (character is '\r' or '\n')
            {
                continue;
            }

            if (char.IsControl(character))
            {
                return true;
            }
        }

        return false;
    }

}
