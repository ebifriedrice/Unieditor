using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Toolbar;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Reusable floating toolbar surface for <see cref="SelectionToolbarViewModel"/>. The view
/// renders a compact dark icon pill whose block type, link and color actions open anchored
/// popovers through theme tokens and semantic classes, and works whether the view model
/// arrives through the <see cref="Toolbar"/> styled property or a plain DataContext.
/// </summary>
public partial class SelectionToolbarView : UserControl
{
    public static readonly StyledProperty<SelectionToolbarViewModel?> ToolbarProperty =
        AvaloniaProperty.Register<SelectionToolbarView, SelectionToolbarViewModel?>(nameof(Toolbar));

    private TopLevel? _hookedTopLevel;
    private bool _dismissedByOutsidePointer;

    public SelectionToolbarView()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        HookTopLevel();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        UnhookTopLevel();
        _dismissedByOutsidePointer = false;
        base.OnDetachedFromVisualTree(e);
    }

    private void HookTopLevel()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (ReferenceEquals(_hookedTopLevel, topLevel))
        {
            return;
        }

        UnhookTopLevel();
        _hookedTopLevel = topLevel;
        _hookedTopLevel?.AddHandler(
            PointerPressedEvent,
            OnTopLevelPointerPressed,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    private void UnhookTopLevel()
    {
        if (_hookedTopLevel is null)
        {
            return;
        }

        _hookedTopLevel.RemoveHandler(PointerPressedEvent, OnTopLevelPointerPressed);
        _hookedTopLevel = null;
    }

    private void OnTopLevelPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Pointer.Type == PointerType.Touch || _dismissedByOutsidePointer)
        {
            return;
        }

        if (!BlockTypePopover.IsOpen && !ColorPopover.IsOpen && !LinkPopover.IsOpen)
        {
            return;
        }

        if (!IsInsideOpenPopover(e.Source as Visual))
        {
            _dismissedByOutsidePointer = true;
        }
    }

    private bool IsInsideOpenPopover(Visual? source)
    {
        if (source is null)
        {
            return false;
        }

        foreach (var popup in new[] { BlockTypePopover, ColorPopover, LinkPopover })
        {
            if (popup.IsOpen &&
                popup.Child is Visual child &&
                IsVisualWithin(source, child))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsVisualWithin(Visual source, Visual ancestor)
    {
        for (Visual? current = source; current is not null; current = current.GetVisualParent())
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }
        }

        return false;
    }

    public SelectionToolbarViewModel? Toolbar
    {
        get => GetValue(ToolbarProperty);
        set => SetValue(ToolbarProperty, value);
    }

    public SelectionToolbarViewModel? ActiveToolbar =>
        Toolbar ?? DataContext as SelectionToolbarViewModel;

    public bool IsBlockTypePickerOpen => ActiveToolbar?.IsBlockTypePickerOpen ?? false;

    public void OpenBlockTypePicker()
    {
        ActiveToolbar?.OpenBlockTypePicker();
    }

    public void CloseBlockTypePicker()
    {
        ActiveToolbar?.CloseBlockTypePicker();
    }

    public void ToggleBlockTypePicker()
    {
        ActiveToolbar?.ToggleBlockTypePicker();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ToolbarProperty)
        {
            var toolbar = change.GetNewValue<SelectionToolbarViewModel?>();
            if (toolbar is not null)
            {
                DataContext = toolbar;
            }
            else if (DataContext is SelectionToolbarViewModel)
            {
                DataContext = null;
            }
        }
    }

    private void OnPopoverOpened(object? sender, EventArgs e)
    {
        _dismissedByOutsidePointer = false;
        RestoreEditorFocus();
    }

    private void OnLinkPopoverOpened(object? sender, EventArgs e)
    {
        if (LinkUrlTextBox is null)
        {
            return;
        }

        _dismissedByOutsidePointer = false;
        if (!LinkUrlTextBox.Focus())
        {
            Dispatcher.UIThread.Post(
                () =>
                {
                    if (LinkPopover.IsOpen &&
                        !_dismissedByOutsidePointer &&
                        LinkUrlTextBox is not null &&
                        !LinkUrlTextBox.IsFocused)
                    {
                        LinkUrlTextBox.Focus();
                    }
                },
                DispatcherPriority.Input);
        }
    }

    private void OnPopoverClosed(object? sender, EventArgs e)
    {
        var dismissedByOutsidePointer = _dismissedByOutsidePointer;
        _dismissedByOutsidePointer = false;
        if (!dismissedByOutsidePointer)
        {
            RestoreEditorFocus();
        }
    }

    private void RestoreEditorFocus()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        var surface = topLevel?.GetVisualDescendants().OfType<EditorSurface>().FirstOrDefault();
        if (surface is not null && surface.IsAttachedToVisualTree() && !surface.IsFocused)
        {
            surface.Focus();
        }
    }

    private void OnLinkInputKeyDown(object? sender, KeyEventArgs e)
    {
        var toolbar = ActiveToolbar;
        if (toolbar is null)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            if (toolbar.ApplyLinkCommand.CanExecute(null))
            {
                toolbar.ApplyLinkCommand.Execute(null);
            }

            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (toolbar.CancelLinkEditorCommand.CanExecute(null))
            {
                toolbar.CancelLinkEditorCommand.Execute(null);
            }

            e.Handled = true;
        }
    }
}
