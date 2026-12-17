using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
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

    public const string FullWidthActionLabel = "Full width";

    public const string DefaultWidthActionLabel = "Default width";

    /// <summary>Cover presets in picker order. Violet keeps the original cover token key.</summary>
    public static readonly IReadOnlyList<string> CoverPresets =
    [
        "violet", "ocean", "sunset", "mint", "sand", "rose", "slate",
    ];

    public static readonly StyledProperty<EditorViewModel?> EditorProperty =
        AvaloniaProperty.Register<PageHeaderView, EditorViewModel?>(nameof(Editor));

    private EditorViewModel? _subscribedEditor;
    private Flyout? _openedFlyout;
    private bool _syncingTitle;

    /// <summary>
    /// Label and accessible name for the active page-width toggle action: a centered page
    /// offers <c>Full width</c>, while a wide page offers switching back to
    /// <c>Default width</c>.
    /// </summary>
    public static string FullWidthToggleLabel(bool isFullWidth)
    {
        return isFullWidth ? DefaultWidthActionLabel : FullWidthActionLabel;
    }

    /// <summary>
    /// Normalizes a stored cover attribute (or UI selection) to a known preset key. Empty or
    /// legacy unknown values fall back to the default violet preset.
    /// </summary>
    public static string NormalizeCoverPreset(string? cover)
    {
        if (string.IsNullOrWhiteSpace(cover))
        {
            return DefaultCoverKey;
        }

        var normalized = cover.Trim().ToLowerInvariant();
        return CoverPresets.Contains(normalized, StringComparer.Ordinal)
            ? normalized
            : DefaultCoverKey;
    }

    /// <summary>The theme brush resource key used to paint a cover preset.</summary>
    public static string CoverBrushResourceKeyForPreset(string? cover)
    {
        return NormalizeCoverPreset(cover) switch
        {
            "ocean" => "UnieditorPageCoverOceanBrush",
            "sunset" => "UnieditorPageCoverSunsetBrush",
            "mint" => "UnieditorPageCoverMintBrush",
            "sand" => "UnieditorPageCoverSandBrush",
            "rose" => "UnieditorPageCoverRoseBrush",
            "slate" => "UnieditorPageCoverSlateBrush",
            _ => "UnieditorPageCoverBrush",
        };
    }

    /// <summary>Human-readable label for a cover preset used by picker names and tooltips.</summary>
    public static string CoverDisplayName(string? cover)
    {
        return NormalizeCoverPreset(cover) switch
        {
            "ocean" => "Ocean",
            "sunset" => "Sunset",
            "mint" => "Mint",
            "sand" => "Sand",
            "rose" => "Rose",
            "slate" => "Slate",
            _ => "Violet",
        };
    }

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
        UpdateFullWidthState();
        UpdateEditabilityState();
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
            case nameof(EditorViewModel.IsPageContentEditable):
                UpdateEditabilityState();
                SyncTitleFromEditor();
                break;
            case nameof(EditorViewModel.PageIcon):
            case nameof(EditorViewModel.HasPageIcon):
            case nameof(EditorViewModel.PageCover):
            case nameof(EditorViewModel.HasPageCover):
                UpdateHeaderClasses();
                break;
            case nameof(EditorViewModel.IsFullWidth):
                UpdateFullWidthState();
                break;
        }
    }

    private void UpdateFullWidthState()
    {
        if (FullWidthButton is null)
        {
            return;
        }

        var isFullWidth = ActiveEditor?.IsFullWidth == true;
        var label = FullWidthToggleLabel(isFullWidth);
        if (FullWidthLabel is not null)
        {
            FullWidthLabel.Text = label;
        }

        if (FullWidthContent is not null)
        {
            FullWidthContent.Label = label;
        }

        if (FullWidthIcon is not null)
        {
            FullWidthIcon.IconKey = isFullWidth ? "minimize" : "maximize";
        }

        AutomationProperties.SetName(FullWidthButton, label);
        ToolTip.SetTip(FullWidthButton, label);
        if (isFullWidth)
        {
            if (!FullWidthButton.Classes.Contains("active"))
            {
                FullWidthButton.Classes.Add("active");
            }
        }
        else
        {
            FullWidthButton.Classes.Remove("active");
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

    private void UpdateEditabilityState()
    {
        var editor = ActiveEditor;
        var nonEditable = editor is null || !editor.IsEditable || !editor.IsPageContentEditable;
        if (TitleBox is not null)
        {
            TitleBox.IsReadOnly = nonEditable;
        }

        IconButton.IsEnabled = !nonEditable;
        AddCoverButton.IsEnabled = !nonEditable;
        ChangeCoverButton.IsEnabled = !nonEditable;
        RemoveCoverButton.IsEnabled = !nonEditable;
        AddIconButton.IsEnabled = !nonEditable;
        FullWidthButton.IsEnabled = !nonEditable;
        if (HeaderRoot is not null)
        {
            if (nonEditable)
            {
                if (!HeaderRoot.Classes.Contains("page-non-editable"))
                {
                    HeaderRoot.Classes.Add("page-non-editable");
                }
            }
            else
            {
                HeaderRoot.Classes.Remove("page-non-editable");
            }
        }
    }

    private void UpdateHeaderClasses()
    {
        if (HeaderRoot is not null)
        {
            SetHeaderClass("has-cover", ActiveEditor?.HasPageCover == true);
            SetHeaderClass("has-icon", ActiveEditor?.HasPageIcon == true);
            SetHeaderClass("no-icon", ActiveEditor?.HasPageIcon != true);
        }

        UpdateCoverClasses();
    }

    private void SetHeaderClass(string className, bool enabled)
    {
        if (HeaderRoot is null)
        {
            return;
        }

        if (enabled)
        {
            if (!HeaderRoot.Classes.Contains(className))
            {
                HeaderRoot.Classes.Add(className);
            }
        }
        else
        {
            HeaderRoot.Classes.Remove(className);
        }
    }

    private void UpdateCoverClasses()
    {
        if (Cover is null)
        {
            return;
        }

        foreach (var preset in CoverPresets)
        {
            Cover.Classes.Remove("cover-" + preset);
        }

        var editor = ActiveEditor;
        if (editor is null || !editor.HasPageCover)
        {
            return;
        }

        Cover.Classes.Add("cover-" + NormalizeCoverPreset(editor.PageCover));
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

        if (!editor.IsEditable || !editor.IsPageContentEditable)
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
        if (IsHeaderNonEditable())
        {
            return;
        }

        OpenCoverPicker(AddCoverButton);
    }

    private void OnChangeCoverClick(object? sender, RoutedEventArgs e)
    {
        if (IsHeaderNonEditable())
        {
            return;
        }

        OpenCoverPicker(ChangeCoverButton);
    }

    private void OnRemoveCoverClick(object? sender, RoutedEventArgs e)
    {
        if (IsHeaderNonEditable())
        {
            return;
        }

        ActiveEditor?.SetPageCover(null);
        FocusEditorSurface();
    }

    private void OnFullWidthButtonClick(object? sender, RoutedEventArgs e)
    {
        if (IsHeaderNonEditable())
        {
            return;
        }

        if (ActiveEditor?.ToggleFullWidth() != true)
        {
            return;
        }

        FocusEditorSurface();
    }

    private IPointer? _coverPointerDown;

    private void OnCoverPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (ActiveEditor?.HasPageCover != true || IsHeaderNonEditable())
        {
            _coverPointerDown = null;
            return;
        }

        if (!e.Pointer.IsPrimary ||
            e.Pointer.Type is not (PointerType.Mouse or PointerType.Touch or PointerType.Pen))
        {
            return;
        }

        var point = e.GetCurrentPoint(this);
        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        _coverPointerDown = e.Pointer;
        e.Handled = true;
    }

    private void OnCoverPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!ReferenceEquals(e.Pointer, _coverPointerDown))
        {
            return;
        }

        _coverPointerDown = null;
        if (ActiveEditor?.HasPageCover != true || Cover is null || IsHeaderNonEditable())
        {
            return;
        }

        if (!new Rect(Cover.Bounds.Size).Contains(e.GetPosition(Cover)))
        {
            return;
        }

        e.Handled = true;
        OpenCoverPicker(ChangeCoverButton, Cover);
    }

    private void OpenCoverPicker(Button button, Control? anchor = null)
    {
        if (IsHeaderNonEditable())
        {
            return;
        }

        if (button.Flyout is Flyout flyout && !flyout.IsOpen)
        {
            flyout.ShowAt(anchor ?? button);
        }
    }

    private void OnCoverFlyoutOpened(object? sender, EventArgs e)
    {
        if (sender is not Flyout flyout)
        {
            return;
        }

        _openedFlyout = flyout;
        if (flyout.Content is CoverPickerView picker)
        {
            var editor = ActiveEditor;
            picker.SetSelectedPreset(editor?.HasPageCover == true ? editor.PageCover : null);
        }
    }

    private void OnCoverSelected(object? sender, CoverSelectedEventArgs e)
    {
        ActiveEditor?.SetPageCover(e.Preset);
        _openedFlyout?.Hide();
        _openedFlyout = null;
        FocusEditorSurface();
    }

    private void OnIconButtonClick(object? sender, RoutedEventArgs e)
    {
        if (IsHeaderNonEditable())
        {
            return;
        }

        OpenIconPicker(IconButton);
    }

    private void OnAddIconClick(object? sender, RoutedEventArgs e)
    {
        if (IsHeaderNonEditable())
        {
            return;
        }

        OpenIconPicker(AddIconButton);
    }

    private void OpenIconPicker(Button button)
    {
        if (IsHeaderNonEditable())
        {
            return;
        }

        if (button.Flyout is Flyout flyout && !flyout.IsOpen)
        {
            flyout.ShowAt(button);
        }
    }

    private bool IsHeaderNonEditable()
    {
        var editor = ActiveEditor;
        return editor is null || !editor.IsEditable || !editor.IsPageContentEditable;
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
