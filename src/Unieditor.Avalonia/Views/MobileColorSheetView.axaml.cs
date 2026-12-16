using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Unieditor.ViewModels.Toolbar;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Compact touch color picker anchored above the mobile toolbar. Tabs switch between text and
/// background color targets, swatches reuse the desktop
/// <see cref="SelectionToolbarViewModel.ColorSwatches"/> palette and commands, and the
/// Default row resets the active target. Applying or resetting closes the picker just like
/// the desktop popover does.
/// </summary>
public partial class MobileColorSheetView : UserControl
{
    public static readonly StyledProperty<SelectionToolbarViewModel?> ToolbarProperty =
        AvaloniaProperty.Register<MobileColorSheetView, SelectionToolbarViewModel?>(nameof(Toolbar));

    public MobileColorSheetView()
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

    public Button CloseButton => PART_CloseButton;

    public Button TextColorTab => PART_TextColorTab;

    public Button BackgroundColorTab => PART_BackgroundColorTab;

    public Button DefaultButton => PART_DefaultButton;

    /// <summary>Raised after a swatch, reset or close request should dismiss the picker.</summary>
    public event EventHandler? DismissRequested;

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

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        DismissRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnTextColorTabClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        ActiveToolbar?.SelectTextColorTarget();
    }

    private void OnBackgroundColorTabClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        ActiveToolbar?.SelectBackgroundColorTarget();
    }

    private void OnSwatchClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not Button { DataContext: ColorSwatchViewModel swatch })
        {
            return;
        }

        ActiveToolbar?.ApplyColor(swatch);
        DismissRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnDefaultClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        ActiveToolbar?.ResetColor();
        DismissRequested?.Invoke(this, EventArgs.Empty);
    }
}
