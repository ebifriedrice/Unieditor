using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Unieditor.Avalonia.Input;
using Unieditor.ViewModels;

namespace Unieditor.Avalonia.Controls;

public partial class EditorSurface
{
    private EditorImeClient? _imeClient;
    private ScrollViewer? _imeScrollViewer;
    private bool _imeAttached;
    private bool _imeLayoutHooked;
    private bool _imeScrollHooked;

    internal EditorImeClient? ImeClient => _imeClient;

    partial void OnApplyTemplateImePartial()
    {
        HookImeScrollViewer(ScrollViewer);
    }

    partial void OnEditorChangedImePartial(EditorViewModel? oldEditor, EditorViewModel? newEditor)
    {
        if (!_imeAttached)
        {
            return;
        }

        var client = EnsureImeClient();
        client.AttachEditor(newEditor);
        if (IsFocused && newEditor is not null)
        {
            RequestImeClient();
        }
    }

    partial void OnAttachedImePartial()
    {
        _imeAttached = true;
        var client = EnsureImeClient();
        client.AttachEditor(Editor);
        HookImeViewport();
        if (IsFocused && Editor is not null)
        {
            RequestImeClient();
        }
    }

    partial void OnDetachedImePartial()
    {
        _imeAttached = false;
        UnhookImeViewport();
        var client = _imeClient;
        _imeClient = null;
        client?.Release();
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        // Raising the routed request after focus is established, and again when an Editor is
        // bound to an already focused surface, lets platform input methods such as the
        // Android soft keyboard discover this client.
        RequestImeClient();
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        _imeClient?.HandleFocusLost();
        base.OnLostFocus(e);
    }

    private EditorImeClient EnsureImeClient()
    {
        return _imeClient ??= new EditorImeClient(this);
    }

    private void RequestImeClient()
    {
        if (!_imeAttached || !IsFocused || Editor is null)
        {
            return;
        }

        var client = EnsureImeClient();
        var args = new TextInputMethodClientRequestedEventArgs
        {
            RoutedEvent = InputElement.TextInputMethodClientRequestedEvent,
            Client = client,
        };
        RaiseEvent(args);
        if (Editor.IsEditable)
        {
            client.NotifyInputPaneActivationRequested();
        }
    }

    private bool TryConsumeDuplicateImeText(string text)
    {
        return _imeClient?.TryConsumeDuplicateText(text) ?? false;
    }

    private void HookImeViewport()
    {
        if (!_imeLayoutHooked)
        {
            LayoutUpdated += OnImeLayoutUpdated;
            _imeLayoutHooked = true;
        }

        HookImeScrollViewer(ScrollViewer);
    }

    private void UnhookImeViewport()
    {
        if (_imeLayoutHooked)
        {
            LayoutUpdated -= OnImeLayoutUpdated;
            _imeLayoutHooked = false;
        }

        HookImeScrollViewer(null);
    }

    private void HookImeScrollViewer(ScrollViewer? viewer)
    {
        if (!ReferenceEquals(_imeScrollViewer, viewer))
        {
            if (_imeScrollViewer is not null && _imeScrollHooked)
            {
                _imeScrollViewer.ScrollChanged -= OnImeScrollChanged;
                _imeScrollHooked = false;
            }

            _imeScrollViewer = viewer;
        }

        bool shouldHook = _imeAttached && _imeScrollViewer is not null;
        if (shouldHook && !_imeScrollHooked)
        {
            _imeScrollViewer!.ScrollChanged += OnImeScrollChanged;
            _imeScrollHooked = true;
        }
        else if (!shouldHook && _imeScrollHooked)
        {
            _imeScrollViewer!.ScrollChanged -= OnImeScrollChanged;
            _imeScrollHooked = false;
        }
    }

    private void OnImeLayoutUpdated(object? sender, EventArgs e)
    {
        if (_imeAttached)
        {
            _imeClient?.NotifyViewportChanged();
        }
    }

    private void OnImeScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (_imeAttached)
        {
            _imeClient?.NotifyViewportChanged();
        }
    }
}
