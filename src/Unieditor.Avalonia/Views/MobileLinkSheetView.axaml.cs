using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.ViewModels.Toolbar;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Compact touch link editor anchored above the mobile toolbar. It binds to the mobile
/// toolbar view model's own link state so opening it never opens the desktop anchored
/// LinkPopover twice, while applying, removing and cancelling use the same editor commands
/// and URL normalization as the desktop editor. The URL field is the only focusable control,
/// letting the IME follow text entry into the field.
/// </summary>
public partial class MobileLinkSheetView : UserControl
{
    public static readonly StyledProperty<MobileToolbarViewModel?> ToolbarProperty =
        AvaloniaProperty.Register<MobileLinkSheetView, MobileToolbarViewModel?>(nameof(Toolbar));

    public MobileLinkSheetView()
    {
        InitializeComponent();
    }

    public MobileToolbarViewModel? Toolbar
    {
        get => GetValue(ToolbarProperty);
        set => SetValue(ToolbarProperty, value);
    }

    public MobileToolbarViewModel? ActiveToolbar =>
        Toolbar ?? DataContext as MobileToolbarViewModel;

    public TextBox UrlBox => PART_UrlBox;

    public TextBlock ErrorText => PART_ErrorText;

    public Button ApplyButton => PART_ApplyButton;

    public Button RemoveButton => PART_RemoveButton;

    public Button CancelButton => PART_CancelButton;

    public void FocusInput()
    {
        if (PART_UrlBox.Focus())
        {
            return;
        }

        Dispatcher.UIThread.Post(
            () =>
            {
                if (this.IsAttachedToVisualTree() && IsEffectivelyVisible && !PART_UrlBox.IsFocused)
                {
                    PART_UrlBox.Focus();
                }
            },
            DispatcherPriority.Input);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ToolbarProperty)
        {
            var toolbar = change.GetNewValue<MobileToolbarViewModel?>();
            if (toolbar is not null)
            {
                DataContext = toolbar;
            }
            else if (DataContext is MobileToolbarViewModel)
            {
                DataContext = null;
            }
        }
    }

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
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
            toolbar.CancelLinkEditorCommand.Execute(null);
            e.Handled = true;
        }
    }
}
