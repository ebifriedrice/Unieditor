using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Unieditor.ViewModels.Toolbar;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Reusable floating toolbar surface for <see cref="SelectionToolbarViewModel"/>. The view
/// renders compact format actions, a block type picker and an inline link editor entirely
/// through theme tokens and semantic classes, and works whether the view model arrives through
/// the <see cref="Toolbar"/> styled property or a plain DataContext.
/// </summary>
public partial class SelectionToolbarView : UserControl
{
    public static readonly StyledProperty<SelectionToolbarViewModel?> ToolbarProperty =
        AvaloniaProperty.Register<SelectionToolbarView, SelectionToolbarViewModel?>(nameof(Toolbar));

    private bool _isBlockTypePickerOpen;

    public SelectionToolbarView()
    {
        InitializeComponent();
    }

    public SelectionToolbarViewModel? Toolbar
    {
        get => GetValue(ToolbarProperty);
        set => SetValue(ToolbarProperty, value);
    }

    public bool IsBlockTypePickerOpen
    {
        get => _isBlockTypePickerOpen;
        private set
        {
            if (_isBlockTypePickerOpen == value)
            {
                return;
            }

            _isBlockTypePickerOpen = value;
            UpdateBlockTypePickerVisibility();
        }
    }

    public void OpenBlockTypePicker()
    {
        IsBlockTypePickerOpen = true;
    }

    public void CloseBlockTypePicker()
    {
        IsBlockTypePickerOpen = false;
    }

    public void ToggleBlockTypePicker()
    {
        IsBlockTypePickerOpen = !IsBlockTypePickerOpen;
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

            CloseBlockTypePicker();
        }
        else if (change.Property == DataContextProperty)
        {
            CloseBlockTypePicker();
        }
    }

    private void UpdateBlockTypePickerVisibility()
    {
        if (BlockTypePicker is not null)
        {
            BlockTypePicker.IsVisible = _isBlockTypePickerOpen;
        }
    }

    private void OnBlockTypeButtonClick(object? sender, RoutedEventArgs e)
    {
        ToggleBlockTypePicker();
    }

    private void OnBlockTypeItemClick(object? sender, RoutedEventArgs e)
    {
        CloseBlockTypePicker();
    }

    private void OnLinkInputKeyDown(object? sender, KeyEventArgs e)
    {
        var toolbar = Toolbar ?? DataContext as SelectionToolbarViewModel;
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
