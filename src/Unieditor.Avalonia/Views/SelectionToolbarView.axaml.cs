using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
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

    public SelectionToolbarView()
    {
        InitializeComponent();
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
        RestoreEditorFocus();
    }

    private void OnLinkPopoverOpened(object? sender, EventArgs e)
    {
        if (LinkUrlTextBox is null)
        {
            return;
        }

        if (!LinkUrlTextBox.Focus())
        {
            Dispatcher.UIThread.Post(
                () =>
                {
                    if (LinkPopover.IsOpen && LinkUrlTextBox is not null && !LinkUrlTextBox.IsFocused)
                    {
                        LinkUrlTextBox.Focus();
                    }
                },
                DispatcherPriority.Input);
        }
    }

    private void OnPopoverClosed(object? sender, EventArgs e)
    {
        RestoreEditorFocus();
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
