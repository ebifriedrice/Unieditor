using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Renders a callout block: an accessible icon button that opens the reusable emoji picker
/// flyout, and the editable text line beside it. Selecting an emoji or Remove invokes
/// <see cref="CalloutBlockViewModel.SetIcon"/> (one undoable attribute patch), closes the
/// flyout, and returns focus to the surrounding editor surface without touching selection or
/// caret.
/// </summary>
public partial class CalloutBlockView : UserControl
{
    private Flyout? _openedFlyout;

    public CalloutBlockView()
    {
        InitializeComponent();
    }

    private void OnIconButtonClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is CalloutBlockViewModel { IsDocumentContentEditable: false })
        {
            return;
        }

        if (IconButton.Flyout is Flyout flyout && !flyout.IsOpen)
        {
            flyout.ShowAt(IconButton);
        }
    }

    private void OnEmojiFlyoutOpened(object? sender, EventArgs e)
    {
        _openedFlyout = sender as Flyout;
        if (_openedFlyout?.Content is EmojiPickerView picker)
        {
            picker.ResetFilter();
        }
    }

    private void OnEmojiSelected(object? sender, EmojiSelectedEventArgs e)
    {
        if (DataContext is CalloutBlockViewModel callout)
        {
            callout.SetIcon(e.Emoji);
        }

        _openedFlyout?.Hide();
        _openedFlyout = null;
        FocusEditorSurface();
    }

    private void FocusEditorSurface()
    {
        var surface = this.FindAncestorOfType<EditorSurface>();
        if (surface is not null && surface.IsAttachedToVisualTree())
        {
            surface.Focus();
        }
    }
}
