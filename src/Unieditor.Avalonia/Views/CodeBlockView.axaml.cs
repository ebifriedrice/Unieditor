using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Renders a code block as a rounded card with an accessible language selector and a syntax
/// highlighted text line. Selecting a language invokes
/// <see cref="CodeBlockViewModel.SetCodeLanguage"/> (one undoable attribute patch), closes
/// the picker flyout and returns focus to the editor surface without touching selection or
/// caret. Escape or a light-dismiss outside the flyout closes the picker the same way.
/// </summary>
public partial class CodeBlockView : UserControl
{
    private Flyout? _openedFlyout;
    private TopLevel? _hookedTopLevel;

    public CodeBlockView()
    {
        InitializeComponent();
    }

    private void OnLanguageButtonClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not CodeBlockViewModel { Editor.IsEditable: true })
        {
            return;
        }

        if (LanguageButton.Flyout is Flyout flyout && !flyout.IsOpen)
        {
            flyout.ShowAt(LanguageButton);
        }
    }

    private void OnLanguageFlyoutOpened(object? sender, EventArgs e)
    {
        _openedFlyout = sender as Flyout;
        if (_openedFlyout?.Content is CodeLanguagePickerView picker &&
            DataContext is CodeBlockViewModel block)
        {
            picker.ShowOptions(block);
            picker.FocusSelected();
        }

        HookTopLevel();
    }

    private void OnLanguageFlyoutClosed(object? sender, EventArgs e)
    {
        _openedFlyout = null;
        UnhookTopLevel();
    }

    private void OnLanguageSelected(object? sender, CodeLanguageSelectedEventArgs e)
    {
        if (DataContext is CodeBlockViewModel block)
        {
            block.SetCodeLanguage(e.Value);
        }

        CloseFlyoutAndFocusSurface();
    }

    private void OnLanguageDismissRequested(object? sender, EventArgs e)
    {
        CloseFlyoutAndFocusSurface();
    }

    private void OnTopLevelKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _openedFlyout is { IsOpen: true })
        {
            e.Handled = true;
            CloseFlyoutAndFocusSurface();
        }
    }

    private void HookTopLevel()
    {
        if (_hookedTopLevel is not null)
        {
            return;
        }

        _hookedTopLevel = TopLevel.GetTopLevel(this);
        _hookedTopLevel?.AddHandler(KeyDownEvent, OnTopLevelKeyDown, RoutingStrategies.Tunnel);
    }

    private void UnhookTopLevel()
    {
        if (_hookedTopLevel is null)
        {
            return;
        }

        _hookedTopLevel.RemoveHandler(KeyDownEvent, OnTopLevelKeyDown);
        _hookedTopLevel = null;
    }

    private void CloseFlyoutAndFocusSurface()
    {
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

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        UnhookTopLevel();
        _openedFlyout = null;
        base.OnDetachedFromVisualTree(e);
    }
}
