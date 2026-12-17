using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Unieditor.ViewModels;

namespace Unieditor.Avalonia.Controls;

public partial class EditorSurface
{
    /// <summary>Interval between visible and hidden phases of the focused caret blink.</summary>
    internal static readonly TimeSpan CaretBlinkInterval = TimeSpan.FromMilliseconds(530);

    private ICaretBlinkScheduler _caretBlinkScheduler;
    private IDisposable? _caretBlinkTimer;
    private EditorViewModel? _caretSubscribedEditor;
    private WindowBase? _caretWindow;
    private bool _isCaretBlinkVisible = true;
    private bool _isCaretVisible;
    private bool _appliedCaretVisible = true;

    /// <summary>
    /// True while the blink cycle is in its visible phase. Focus, editability and attachment
    /// are reported by <see cref="IsCaretVisible"/>.
    /// </summary>
    public bool IsCaretBlinkVisible => _isCaretBlinkVisible;

    /// <summary>
    /// True when hosted lines are allowed to draw their caret: the surface is attached and
    /// visible, focused, editable, hosted by an active window and in the visible blink
    /// phase. Lines still need their own <c>HasCaret</c> flag, which covers collapsed
    /// selection and caret availability.
    /// </summary>
    public bool IsCaretVisible => _isCaretVisible;

    private bool IsCaretWindowActive => _caretWindow is null || _caretWindow.IsActive;

    private bool IsCaretBlinkActive =>
        _isAttached &&
        IsEffectivelyVisible &&
        IsFocused &&
        Editor is { IsEditable: true } &&
        Editor.IsSelectionContentEditable &&
        IsCaretWindowActive;

    partial void OnAttachedCaretPartial()
    {
        HookCaretWindow();
        HookCaretEditor(Editor);
        UpdateCaretBlinkState(reset: true);
    }

    partial void OnDetachedCaretPartial()
    {
        UnhookCaretWindow();
        HookCaretEditor(null);
        StopCaretBlinkTimer();
        _isCaretBlinkVisible = true;
        UpdateCaretVisibility();
    }

    partial void OnEditorChangedCaretPartial(EditorViewModel? oldEditor, EditorViewModel? newEditor)
    {
        HookCaretEditor(_isAttached ? newEditor : null);
        UpdateCaretBlinkState(reset: true);
    }

    private bool HookCaretWindow()
    {
        var window = _isAttached ? TopLevel.GetTopLevel(this) as WindowBase : null;
        if (ReferenceEquals(_caretWindow, window))
        {
            return false;
        }

        UnhookCaretWindow();
        _caretWindow = window;
        if (_caretWindow is not null)
        {
            _caretWindow.PropertyChanged += OnCaretWindowPropertyChanged;
        }

        return true;
    }

    private void UnhookCaretWindow()
    {
        var window = _caretWindow;
        _caretWindow = null;
        if (window is not null)
        {
            window.PropertyChanged -= OnCaretWindowPropertyChanged;
        }
    }

    private void OnCaretWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (!_isAttached ||
            e.Property != WindowBase.IsActiveProperty ||
            !ReferenceEquals(sender, _caretWindow))
        {
            return;
        }

        UpdateCaretBlinkState(reset: e.GetNewValue<bool>());
    }

    private void HookCaretEditor(EditorViewModel? editor)
    {
        if (ReferenceEquals(_caretSubscribedEditor, editor))
        {
            return;
        }

        if (_caretSubscribedEditor is not null)
        {
            _caretSubscribedEditor.PropertyChanged -= OnCaretEditorPropertyChanged;
        }

        _caretSubscribedEditor = editor;
        if (_caretSubscribedEditor is not null)
        {
            _caretSubscribedEditor.PropertyChanged += OnCaretEditorPropertyChanged;
        }
    }

    private void OnCaretEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_isAttached ||
            e.PropertyName != nameof(EditorViewModel.IsEditable) ||
            !ReferenceEquals(sender, Editor))
        {
            return;
        }

        UpdateCaretBlinkState(reset: true);
    }

    private void OnCaretFocusChanged(bool isFocused)
    {
        UpdateCaretBlinkState(reset: isFocused);
    }

    private void UpdateCaretBlinkState(bool reset)
    {
        reset |= HookCaretWindow();
        if (!IsCaretBlinkActive)
        {
            StopCaretBlinkTimer();
            _isCaretBlinkVisible = true;
            UpdateCaretVisibility();
            return;
        }

        if (reset || _caretBlinkTimer is null)
        {
            RestartCaretBlink();
        }
        else
        {
            UpdateCaretVisibility();
        }
    }

    private void ResetCaretBlink()
    {
        if (HookCaretWindow())
        {
            UpdateCaretBlinkState(reset: true);
            return;
        }

        if (IsCaretBlinkActive)
        {
            RestartCaretBlink();
        }
        else
        {
            UpdateCaretVisibility();
        }
    }

    private void RestartCaretBlink()
    {
        StopCaretBlinkTimer();
        _isCaretBlinkVisible = true;
        if (!IsCaretBlinkActive)
        {
            UpdateCaretVisibility();
            return;
        }

        _caretBlinkTimer = _caretBlinkScheduler.Schedule(CaretBlinkInterval, OnCaretBlinkTick);
        UpdateCaretVisibility();
    }

    private void StopCaretBlinkTimer()
    {
        var timer = _caretBlinkTimer;
        _caretBlinkTimer = null;
        timer?.Dispose();
    }

    private void OnCaretBlinkTick()
    {
        if (!IsCaretBlinkActive || _caretBlinkTimer is null)
        {
            if (!IsCaretBlinkActive)
            {
                StopCaretBlinkTimer();
                _isCaretBlinkVisible = true;
                UpdateCaretVisibility();
            }

            return;
        }

        _isCaretBlinkVisible = !_isCaretBlinkVisible;
        UpdateCaretVisibility();
    }

    private void UpdateCaretVisibility()
    {
        bool visible = IsCaretBlinkActive && _isCaretBlinkVisible;
        _isCaretVisible = visible;
        if (_appliedCaretVisible == visible)
        {
            return;
        }

        _appliedCaretVisible = visible;
        RichTextLine.SetIsCaretVisible(this, visible);
    }
}
