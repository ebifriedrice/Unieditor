using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Notion-style page header hosted above the block list: optional cover, emoji icon with a
/// reusable picker flyout, and a borderless title that edits the page root attributes through
/// the editor view model. All brushes and typography come from theme tokens; the view only
/// owns the title TextBox sync guard and its transient flyout state.
/// </summary>
public partial class PageHeaderView : UserControl
{
    public const string DefaultCoverKey = "violet";

    public static readonly StyledProperty<EditorViewModel?> EditorProperty =
        AvaloniaProperty.Register<PageHeaderView, EditorViewModel?>(nameof(Editor));

    private EditorViewModel? _subscribedEditor;
    private Flyout? _openedFlyout;
    private bool _syncingTitle;

    public PageHeaderView()
    {
        InitializeComponent();
    }

    public EditorViewModel? Editor
    {
        get => GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    private EditorViewModel? ActiveEditor => Editor ?? DataContext as EditorViewModel;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == EditorProperty)
        {
            AttachEditor(change.GetNewValue<EditorViewModel?>(), assignDataContext: true);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (Editor is not null)
        {
            AttachEditor(Editor, assignDataContext: true);
        }
        else if (DataContext is EditorViewModel external)
        {
            AttachEditor(external, assignDataContext: false);
        }
        else
        {
            AttachEditor(null, assignDataContext: false);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DetachEditor();
        base.OnDetachedFromVisualTree(e);
    }

    private void AttachEditor(EditorViewModel? editor, bool assignDataContext)
    {
        if (!ReferenceEquals(_subscribedEditor, editor))
        {
            if (_subscribedEditor is not null)
            {
                _subscribedEditor.PropertyChanged -= OnEditorPropertyChanged;
            }

            _subscribedEditor = editor;
            if (_subscribedEditor is not null)
            {
                _subscribedEditor.PropertyChanged += OnEditorPropertyChanged;
            }
        }

        if (assignDataContext)
        {
            DataContext = editor;
        }

        if (TitleBox is null)
        {
            return;
        }

        if (HeaderRoot is not null)
        {
            HeaderRoot.IsVisible = editor is not null;
        }

        SyncTitleFromEditor();
        UpdateHeaderClasses();
        UpdateReadOnlyState();
    }

    private void DetachEditor()
    {
        if (_subscribedEditor is not null)
        {
            _subscribedEditor.PropertyChanged -= OnEditorPropertyChanged;
            _subscribedEditor = null;
        }
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (ActiveEditor is null)
        {
            return;
        }

        switch (e.PropertyName)
        {
            case nameof(EditorViewModel.PageTitle):
                SyncTitleFromEditor();
                break;
            case nameof(EditorViewModel.IsEditable):
                UpdateReadOnlyState();
                SyncTitleFromEditor();
                break;
            case nameof(EditorViewModel.PageCover):
            case nameof(EditorViewModel.HasPageCover):
                UpdateHeaderClasses();
                break;
        }
    }

    private void SyncTitleFromEditor()
    {
        if (TitleBox is null || _syncingTitle)
        {
            return;
        }

        var title = ActiveEditor?.PageTitle ?? string.Empty;
        if (string.Equals(TitleBox.Text, title, StringComparison.Ordinal))
        {
            return;
        }

        _syncingTitle = true;
        try
        {
            int caret = TitleBox.CaretIndex;
            TitleBox.Text = title;
            TitleBox.CaretIndex = Math.Clamp(caret, 0, title.Length);
        }
        finally
        {
            _syncingTitle = false;
        }
    }

    private void UpdateReadOnlyState()
    {
        if (TitleBox is not null)
        {
            var editor = ActiveEditor;
            TitleBox.IsReadOnly = editor is null || !editor.IsEditable;
        }
    }

    private void UpdateHeaderClasses()
    {
        if (HeaderRoot is null)
        {
            return;
        }

        var hasCover = ActiveEditor?.HasPageCover == true;
        if (hasCover)
        {
            if (!HeaderRoot.Classes.Contains("has-cover"))
            {
                HeaderRoot.Classes.Add("has-cover");
            }
        }
        else
        {
            HeaderRoot.Classes.Remove("has-cover");
        }
    }

    private void OnTitleTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_syncingTitle)
        {
            return;
        }

        var editor = ActiveEditor;
        if (editor is null || TitleBox is null)
        {
            return;
        }

        if (!editor.IsEditable)
        {
            SyncTitleFromEditor();
            return;
        }

        var text = TitleBox.Text ?? string.Empty;
        if (string.Equals(text, editor.PageTitle, StringComparison.Ordinal))
        {
            return;
        }

        if (!editor.SetPageTitle(text))
        {
            SyncTitleFromEditor();
        }
    }

    private void OnTitleKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        var surface = this.FindAncestorOfType<EditorSurface>();
        if (surface is not null)
        {
            e.Handled = true;
            surface.FocusFirstBlock();
        }
    }

    private void OnAddCoverClick(object? sender, RoutedEventArgs e)
    {
        ActiveEditor?.SetPageCover(DefaultCoverKey);
        FocusEditorSurface();
    }

    private void OnRemoveCoverClick(object? sender, RoutedEventArgs e)
    {
        ActiveEditor?.SetPageCover(null);
        FocusEditorSurface();
    }

    private void OnIconButtonClick(object? sender, RoutedEventArgs e)
    {
        OpenIconPicker(IconButton);
    }

    private void OnAddIconClick(object? sender, RoutedEventArgs e)
    {
        OpenIconPicker(AddIconButton);
    }

    private void OpenIconPicker(Button button)
    {
        if (button.Flyout is Flyout flyout && !flyout.IsOpen)
        {
            flyout.ShowAt(button);
        }
    }

    private void OnEmojiFlyoutOpened(object? sender, EventArgs e)
    {
        _openedFlyout = sender as Flyout;
    }

    private void OnEmojiSelected(object? sender, EmojiSelectedEventArgs e)
    {
        ActiveEditor?.SetPageIcon(e.Emoji);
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
