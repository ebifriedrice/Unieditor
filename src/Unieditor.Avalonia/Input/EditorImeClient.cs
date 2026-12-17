using Avalonia;
using Avalonia.Input.TextInput;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Input;

/// <summary>
/// Bridges an <see cref="EditorSurface"/> and its <see cref="EditorViewModel"/> input
/// session to Avalonia's text input method contract. Flat surrounding text and selection
/// offsets come from <see cref="InputSession"/>; preedit updates flow through the session so
/// composition overlays and undo grouping stay coherent. An empty preedit commits the
/// active composition, while a reset request discards it; immediate duplicate text input
/// delivered for the just-committed preedit is ignored once.
/// </summary>
public sealed class EditorImeClient : TextInputMethodClient
{
    private const double FallbackCaretWidth = 1d;
    private const double FallbackCaretHeight = 16d;

    private EditorSurface? _surface;
    private EditorViewModel? _editor;
    private int _operationDepth;
    private bool _isNotifying;
    private bool _pendingNotification;
    private bool _pendingForceNotification;
    private bool _hasSnapshot;
    private string? _lastSurroundingText;
    private TextSelection _lastSelection;
    private Rect _lastCursorRectangle;
    private string? _pendingCommittedText;

    internal EditorImeClient(EditorSurface surface)
    {
        _surface = surface ?? throw new ArgumentNullException(nameof(surface));
        ResetRequested += OnResetRequested;
    }

    public override Visual TextViewVisual => _surface!;

    public override bool SupportsPreedit => true;

    public override bool SupportsSurroundingText => true;

    public override string SurroundingText => _editor?.Input.Text ?? string.Empty;

    public override Rect CursorRectangle
    {
        get
        {
            var editor = _editor;
            return editor is null || _surface is null
                ? GetFallbackCaretRectangle()
                : ComputeCursorRectangle(editor);
        }
    }

    public override TextSelection Selection
    {
        get
        {
            var editor = _editor;
            return editor is null
                ? default
                : new TextSelection(editor.Input.SelectionStart, editor.Input.SelectionEnd);
        }
        set
        {
            var editor = _editor;
            if (editor is null || !editor.IsEditable || !editor.IsSelectionContentEditable)
            {
                return;
            }

            var input = editor.Input;
            if (input.IsComposing || editor.State.Composition is not null)
            {
                return;
            }

            int length = input.Text.Length;
            int start = Math.Clamp(value.Start, 0, length);
            int end = Math.Clamp(value.End, 0, length);
            if (start > end)
            {
                (start, end) = (end, start);
            }

            var selection = new DocumentSelection(
                input.FromFlatOffset(start),
                input.FromFlatOffset(end));
            if (editor.Selection == selection)
            {
                return;
            }

            _pendingCommittedText = null;
            editor.SetSelection(selection);
        }
    }

    internal EditorViewModel? Editor => _editor;

    internal void AttachEditor(EditorViewModel? editor)
    {
        if (ReferenceEquals(_editor, editor))
        {
            ResetSnapshot();
            return;
        }

        CommitBeforeSwitching();
        if (_editor is not null)
        {
            _editor.State.Changed -= OnEditorStateChanged;
        }

        _editor = editor;
        if (_editor is not null)
        {
            _editor.State.Changed += OnEditorStateChanged;
        }

        ClearTransientState();
        ResetSnapshot();
    }

    internal void DetachEditor()
    {
        CommitBeforeSwitching();
        if (_editor is not null)
        {
            _editor.State.Changed -= OnEditorStateChanged;
        }

        _editor = null;
        ClearTransientState();
        ResetSnapshot();
    }

    internal void Release()
    {
        DetachEditor();
        _surface = null;
    }

    internal void HandleFocusLost()
    {
        _pendingCommittedText = null;
        CommitActiveComposition(forceNotify: true);
    }

    internal void NotifyViewportChanged()
    {
        if (_surface is null)
        {
            return;
        }

        if (_operationDepth > 0)
        {
            _pendingNotification = true;
            return;
        }

        if (_isNotifying)
        {
            return;
        }

        FlushNotifications(force: false);
    }

    internal void NotifyInputPaneActivationRequested()
    {
        RaiseInputPaneActivationRequested();
    }

    internal void RaiseResetRequest()
    {
        RequestReset();
    }

    internal bool TryConsumeDuplicateText(string text)
    {
        var pending = _pendingCommittedText;
        if (pending is null)
        {
            return false;
        }

        _pendingCommittedText = null;
        return string.Equals(pending, text, StringComparison.Ordinal);
    }

    public override void SetPreeditText(string? preeditText)
    {
        SetPreeditText(preeditText, cursorPos: null);
    }

    public override void SetPreeditText(string? preeditText, int? cursorPos = null)
    {
        var editor = _editor;
        if (editor is null || !editor.IsEditable || !editor.IsSelectionContentEditable)
        {
            return;
        }

        if (string.IsNullOrEmpty(preeditText))
        {
            CommitEmptyPreedit(editor);
            return;
        }

        // cursorPos is accepted for protocol compatibility only; the input session keeps the
        // composition caret at the end of the composed run and CursorRectangle reflects the
        // real document selection.
        _pendingCommittedText = null;
        _operationDepth++;
        bool changed = false;
        try
        {
            changed = editor.Input.Preedit(preeditText);
            BringImeCaretIntoView();
        }
        finally
        {
            CompleteOperation(changed);
        }
    }

    public override void ExecuteContextMenuAction(ContextMenuAction action)
    {
        var editor = _editor;
        if (editor is null)
        {
            return;
        }

        switch (action)
        {
            case ContextMenuAction.Copy:
                if (editor.CanCopy)
                {
                    _ = editor.CopyAsync();
                }

                break;

            case ContextMenuAction.Cut:
                if (editor.CanCut)
                {
                    _ = editor.CutAsync();
                }

                break;

            case ContextMenuAction.Paste:
                if (editor.CanPaste)
                {
                    _ = editor.PasteAsync();
                }

                break;

            case ContextMenuAction.SelectAll:
                editor.SelectAll();
                break;
        }
    }

    private void CommitEmptyPreedit(EditorViewModel editor)
    {
        if (!editor.Input.IsComposing)
        {
            return;
        }

        var committedText = GetActivePreeditText(editor);
        _operationDepth++;
        bool force = false;
        try
        {
            editor.Input.Commit();
            force = true;
            BringImeCaretIntoView();
        }
        finally
        {
            _pendingCommittedText = committedText.Length > 0 ? committedText : null;
            CompleteOperation(force);
        }
    }

    private void CommitActiveComposition(bool forceNotify)
    {
        var editor = _editor;
        if (editor is null || !editor.Input.IsComposing)
        {
            return;
        }

        _operationDepth++;
        bool force = false;
        try
        {
            editor.Input.Commit();
            force = true;
            BringImeCaretIntoView();
        }
        finally
        {
            CompleteOperation(forceNotify || force);
        }
    }

    private void CommitBeforeSwitching()
    {
        var editor = _editor;
        if (editor is null || !editor.Input.IsComposing)
        {
            return;
        }

        _operationDepth++;
        try
        {
            editor.Input.Commit();
        }
        finally
        {
            _operationDepth--;
            _pendingNotification = false;
            _pendingForceNotification = false;
        }
    }

    private void OnResetRequested(object? sender, EventArgs e)
    {
        var editor = _editor;
        if (editor is null)
        {
            ClearTransientState();
            return;
        }

        bool wasComposing = editor.Input.IsComposing;
        _operationDepth++;
        bool cancelled = false;
        try
        {
            if (wasComposing)
            {
                cancelled = editor.Input.Cancel();
                BringImeCaretIntoView();
            }
        }
        finally
        {
            ClearTransientState();
            CompleteOperation(wasComposing || cancelled);
        }
    }

    private void OnEditorStateChanged(object? sender, EditorStateChangedEventArgs e)
    {
        if (!ReferenceEquals(sender, _editor))
        {
            return;
        }

        if (_operationDepth > 0)
        {
            _pendingNotification = true;
            return;
        }

        if (!_isNotifying)
        {
            _pendingCommittedText = null;
        }

        FlushNotifications(force: false);
    }

    private void CompleteOperation(bool force)
    {
        if (_operationDepth > 0)
        {
            _operationDepth--;
        }

        if (_operationDepth > 0)
        {
            _pendingNotification = true;
            _pendingForceNotification |= force;
            return;
        }

        if (_pendingNotification || force)
        {
            FlushNotifications(force || _pendingForceNotification);
        }
    }

    private void FlushNotifications(bool force)
    {
        if (_operationDepth > 0 || _isNotifying)
        {
            _pendingNotification = true;
            _pendingForceNotification |= force;
            return;
        }

        _isNotifying = true;
        try
        {
            bool currentForce = force || _pendingForceNotification;
            for (int i = 0; i < 8; i++)
            {
                _pendingNotification = false;
                _pendingForceNotification = false;
                RaiseSnapshotChanges(currentForce);
                if (!_pendingNotification)
                {
                    break;
                }

                currentForce = _pendingForceNotification;
            }
        }
        finally
        {
            _isNotifying = false;
        }
    }

    private void RaiseSnapshotChanges(bool force)
    {
        var editor = _editor;
        if (editor is null)
        {
            _hasSnapshot = false;
            return;
        }

        var text = editor.Input.Text;
        var selection = GetSelection(editor);
        var cursor = ComputeCursorRectangle(editor);
        bool textChanged = force ||
            !_hasSnapshot ||
            !string.Equals(_lastSurroundingText, text, StringComparison.Ordinal);
        bool selectionChanged = force || !_hasSnapshot || _lastSelection != selection;
        bool cursorChanged = force || !_hasSnapshot || _lastCursorRectangle != cursor;

        _lastSurroundingText = text;
        _lastSelection = selection;
        _lastCursorRectangle = cursor;
        _hasSnapshot = true;

        if (textChanged)
        {
            RaiseSurroundingTextChanged();
        }

        if (selectionChanged)
        {
            RaiseSelectionChanged();
        }

        if (cursorChanged)
        {
            RaiseCursorRectangleChanged();
        }
    }

    private void ResetSnapshot()
    {
        _hasSnapshot = false;
        _lastSurroundingText = null;
        _lastSelection = default;
        _lastCursorRectangle = default;
        var editor = _editor;
        if (editor is null)
        {
            return;
        }

        _lastSurroundingText = editor.Input.Text;
        _lastSelection = GetSelection(editor);
        _lastCursorRectangle = ComputeCursorRectangle(editor);
        _hasSnapshot = true;
    }

    private void ClearTransientState()
    {
        _pendingCommittedText = null;
    }

    private void BringImeCaretIntoView()
    {
        var surface = _surface;
        if (surface is null)
        {
            return;
        }

        surface.BringCaretIntoView();
        surface.RefreshImeLayout();
    }

    private Rect ComputeCursorRectangle(EditorViewModel editor)
    {
        var surface = _surface;
        if (surface is null)
        {
            return GetFallbackCaretRectangle();
        }

        var position = GetCursorPosition(editor);
        if (!position.HasValue)
        {
            return GetFallbackCaretRectangle();
        }

        if (editor.TryFindBlock(position.Value.Path, out var block) &&
            block is TextBlockViewModel textBlock &&
            surface.TryGetCaretRect(textBlock, position.Value.Offset, out var rect) &&
            rect.Height > 0)
        {
            return rect.Width > 0
                ? rect
                : new Rect(rect.X, rect.Y, FallbackCaretWidth, rect.Height);
        }

        return GetFallbackCaretRectangle();
    }

    private static DocumentPosition? GetCursorPosition(EditorViewModel editor)
    {
        var selection = editor.Selection;
        if (selection is null)
        {
            return null;
        }

        if (selection.IsCollapsed)
        {
            return selection.Start;
        }

        var anchor = editor.State.SelectionAnchor;
        if (anchor.HasValue)
        {
            if (anchor.Value == selection.Start)
            {
                return selection.End;
            }

            if (anchor.Value == selection.End)
            {
                return selection.Start;
            }
        }

        return selection.End;
    }

    private static string GetActivePreeditText(EditorViewModel editor)
    {
        var input = editor.Input;
        if (!input.IsComposing)
        {
            return string.Empty;
        }

        var text = input.Text;
        int start = Math.Clamp(input.PreeditStart, 0, text.Length);
        int length = Math.Clamp(input.PreeditLength, 0, text.Length - start);
        return text.Substring(start, length);
    }

    private static TextSelection GetSelection(EditorViewModel editor)
    {
        return new TextSelection(editor.Input.SelectionStart, editor.Input.SelectionEnd);
    }

    private static Rect GetFallbackCaretRectangle()
    {
        return new Rect(0, 0, FallbackCaretWidth, FallbackCaretHeight);
    }
}
