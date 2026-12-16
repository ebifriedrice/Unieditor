using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using CoreBlockTypes = Unieditor.Core.Documents.BlockTypes;

namespace Unieditor.ViewModels.Toolbar;

/// <summary>
/// View model for the floating toolbar shown over a non-empty text selection. It owns stable
/// collections of inline format items, block type choices and palette swatches, tracks the
/// editor state so active, enabled and popover flags stay current, and exposes the anchored
/// block, link and color popover state. The view model never mutates the document directly;
/// every command forwards through <see cref="EditorViewModel"/> and lets the resulting state
/// change drive the next refresh.
/// </summary>
public partial class SelectionToolbarViewModel : ObservableObject, IDisposable
{
    private const string InvalidLinkMessage = "Enter a valid http, https, or mailto link.";
    private const string ApplyLinkFailedMessage = "The link could not be applied to the current selection.";

    private static readonly (string Key, string Label, string TextColor, string BackgroundColor)[] ColorPalette =
    [
        ("gray", "Gray", "#787774", "#4D787774"),
        ("brown", "Brown", "#9F6B53", "#4D9F6B53"),
        ("yellow", "Yellow", "#CB912F", "#4DCB912F"),
        ("green", "Green", "#448361", "#4D448361"),
        ("blue", "Blue", "#337EA9", "#4D337EA9"),
        ("purple", "Purple", "#9065B0", "#4D9065B0"),
        ("pink", "Pink", "#C14C8A", "#4DC14C8A"),
        ("red", "Red", "#D44C47", "#4DD44C47"),
    ];

    private readonly List<IRelayCommand> _commandStates = new();
    private DocumentSelection? _lastSelection;
    private bool _disposed;

    [ObservableProperty]
    private bool _isVisible;

    [ObservableProperty]
    private bool _isBlockTypePickerOpen;

    [ObservableProperty]
    private bool _isLinkEditorOpen;

    [ObservableProperty]
    private bool _isColorMenuOpen;

    [ObservableProperty]
    private ColorMenuTarget _colorTarget;

    [ObservableProperty]
    private ColorSelectionState _textColorState;

    [ObservableProperty]
    private ColorSelectionState _backgroundColorState;

    [ObservableProperty]
    private string? _textColor;

    [ObservableProperty]
    private string? _backgroundColor;

    [ObservableProperty]
    private string _linkUrl = string.Empty;

    [ObservableProperty]
    private bool _canRemoveLink;

    [ObservableProperty]
    private string? _linkError;

    public SelectionToolbarViewModel(EditorViewModel editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        Editor = editor;
        FormatItems =
        [
            new ToolbarItemViewModel("bold", "Bold", "Bold (Ctrl+B)", editor.ToggleBoldCommand, iconKey: "bold"),
            new ToolbarItemViewModel("italic", "Italic", "Italic (Ctrl+I)", editor.ToggleItalicCommand, iconKey: "italic"),
            new ToolbarItemViewModel(
                "underline",
                "Underline",
                "Underline (Ctrl+U)",
                editor.ToggleUnderlineCommand,
                iconKey: "underline"),
            new ToolbarItemViewModel(
                "strikethrough",
                "Strikethrough",
                "Strikethrough (Ctrl+Shift+X)",
                editor.ToggleStrikethroughCommand,
                iconKey: "strikethrough"),
            new ToolbarItemViewModel(
                "code",
                "Inline code",
                "Inline code (Ctrl+E)",
                editor.ToggleInlineCodeCommand,
                iconKey: "code-inline"),
        ];
        BlockTypes =
        [
            CreateBlockType("paragraph", "Paragraph", CoreBlockTypes.Paragraph, null, "text"),
            CreateBlockType("heading1", "Heading 1", CoreBlockTypes.Heading, 1, "heading1"),
            CreateBlockType("heading2", "Heading 2", CoreBlockTypes.Heading, 2, "heading2"),
            CreateBlockType("heading3", "Heading 3", CoreBlockTypes.Heading, 3, "heading3"),
            CreateBlockType("bulleted", "Bulleted list", CoreBlockTypes.BulletedList, null, "bulleted"),
            CreateBlockType("numbered", "Numbered list", CoreBlockTypes.NumberedList, null, "numbered"),
            CreateBlockType("todo", "To-do list", CoreBlockTypes.TodoList, null, "todo"),
            CreateBlockType("quote", "Quote", CoreBlockTypes.Quote, null, "quote"),
            CreateBlockType("callout", "Callout", CoreBlockTypes.Callout, null, "callout"),
            CreateBlockType("code", "Code block", CoreBlockTypes.Code, null, "code"),
        ];
        ColorSwatches = [];
        foreach (var entry in ColorPalette)
        {
            ColorSwatches.Add(CreateSwatch(entry));
        }

        OpenBlockTypePickerCommand = new RelayCommand(OpenBlockTypePicker, () => Editor.IsEditable);
        CloseBlockTypePickerCommand = new RelayCommand(CloseBlockTypePicker);
        ToggleBlockTypePickerCommand = new RelayCommand(ToggleBlockTypePicker, () => Editor.IsEditable);
        OpenLinkEditorCommand = new RelayCommand(OpenLinkEditor, () => Editor.IsEditable);
        ApplyLinkCommand = new RelayCommand(ApplyLink, () => Editor.IsEditable);
        RemoveLinkCommand = new RelayCommand(RemoveLink, () => Editor.IsEditable);
        CancelLinkEditorCommand = new RelayCommand(CancelLinkEditor);
        ToggleColorMenuCommand = new RelayCommand(ToggleColorMenu, () => Editor.IsEditable);
        OpenColorMenuCommand = new RelayCommand(OpenColorMenu, () => Editor.IsEditable);
        CloseColorMenuCommand = new RelayCommand(CloseColorMenu);
        SelectTextColorCommand = new RelayCommand(SelectTextColorTarget);
        SelectBackgroundColorCommand = new RelayCommand(SelectBackgroundColorTarget);
        ResetColorCommand = new RelayCommand(ResetColor, () => Editor.IsEditable);
        _commandStates.Add(OpenBlockTypePickerCommand);
        _commandStates.Add(CloseBlockTypePickerCommand);
        _commandStates.Add(ToggleBlockTypePickerCommand);
        _commandStates.Add(OpenLinkEditorCommand);
        _commandStates.Add(ApplyLinkCommand);
        _commandStates.Add(RemoveLinkCommand);
        _commandStates.Add(ToggleColorMenuCommand);
        _commandStates.Add(OpenColorMenuCommand);
        _commandStates.Add(CloseColorMenuCommand);
        _commandStates.Add(ResetColorCommand);

        _lastSelection = editor.State.Selection;
        editor.State.Changed += OnStateChanged;
        editor.PropertyChanged += OnEditorPropertyChanged;
        Refresh();
    }

    public EditorViewModel Editor { get; }

    public ObservableCollection<ToolbarItemViewModel> FormatItems { get; }

    public ObservableCollection<BlockTypeItemViewModel> BlockTypes { get; }

    public ObservableCollection<ColorSwatchViewModel> ColorSwatches { get; }

    public IRelayCommand OpenBlockTypePickerCommand { get; }

    public IRelayCommand CloseBlockTypePickerCommand { get; }

    public IRelayCommand ToggleBlockTypePickerCommand { get; }

    public IRelayCommand OpenLinkEditorCommand { get; }

    public IRelayCommand ApplyLinkCommand { get; }

    public IRelayCommand RemoveLinkCommand { get; }

    public IRelayCommand CancelLinkEditorCommand { get; }

    public IRelayCommand ToggleColorMenuCommand { get; }

    public IRelayCommand OpenColorMenuCommand { get; }

    public IRelayCommand CloseColorMenuCommand { get; }

    public IRelayCommand SelectTextColorCommand { get; }

    public IRelayCommand SelectBackgroundColorCommand { get; }

    public IRelayCommand ResetColorCommand { get; }

    /// <summary>The color attribute edited by the active tab of the color menu.</summary>
    public ColorSelectionState ActiveColorState =>
        ColorTarget == ColorMenuTarget.Text ? TextColorState : BackgroundColorState;

    /// <summary>The common color for the active tab, or null when none or mixed.</summary>
    public string? CurrentColor =>
        ColorTarget == ColorMenuTarget.Text ? TextColor : BackgroundColor;

    /// <summary>True when the selection carries a text or background color.</summary>
    public bool IsColorActive =>
        TextColorState != ColorSelectionState.None || BackgroundColorState != ColorSelectionState.None;

    public bool IsTextColorTarget => ColorTarget == ColorMenuTarget.Text;

    public bool IsBackgroundColorTarget => ColorTarget == ColorMenuTarget.Background;

    /// <summary>True when the active tab has no color, making the Default row current.</summary>
    public bool IsDefaultColorActive => ActiveColorState == ColorSelectionState.None;

    /// <summary>
    /// Recomputes visibility, popover lifetimes and item state from the current editor
    /// state. Collections and item instances are never replaced; only observable properties
    /// are updated.
    /// </summary>
    public void Refresh()
    {
        var state = Editor.State;
        var selection = state.Selection;
        var selectionChanged = !Equals(_lastSelection, selection);
        _lastSelection = selection;

        var isEditable = Editor.IsEditable;
        IReadOnlyList<TextBlockSlice> slices =
            selection is not null && !selection.IsCollapsed
                ? DocumentText.GetSelectionSlices(state)
                : Array.Empty<TextBlockSlice>();
        IsVisible = isEditable && slices.Any(slice => slice.Length > 0);

        if ((IsLinkEditorOpen || IsBlockTypePickerOpen || IsColorMenuOpen) &&
            (selectionChanged || !IsVisible || !isEditable))
        {
            IsLinkEditorOpen = false;
            IsBlockTypePickerOpen = false;
            IsColorMenuOpen = false;
            LinkError = null;
        }

        CanRemoveLink = FormattingCommands.GetLinkAtSelection(state) is not null;

        foreach (var item in FormatItems)
        {
            item.IsActive = IsFormatActive(state, item.Key);
            item.IsEnabled = isEditable;
        }

        var selectedNodes = GetSelectedBlockNodes(state, selection, slices);
        foreach (var item in BlockTypes)
        {
            item.IsActive = IsBlockTypeActive(item, selectedNodes);
            item.IsEnabled = isEditable;
        }

        UpdateColorState(state);

        foreach (var command in _commandStates)
        {
            command.NotifyCanExecuteChanged();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Editor.State.Changed -= OnStateChanged;
        Editor.PropertyChanged -= OnEditorPropertyChanged;
        GC.SuppressFinalize(this);
    }

    public void OpenBlockTypePicker()
    {
        if (!Editor.IsEditable)
        {
            return;
        }

        IsLinkEditorOpen = false;
        IsColorMenuOpen = false;
        IsBlockTypePickerOpen = true;
    }

    public void CloseBlockTypePicker()
    {
        IsBlockTypePickerOpen = false;
    }

    public void ToggleBlockTypePicker()
    {
        if (IsBlockTypePickerOpen)
        {
            CloseBlockTypePicker();
        }
        else
        {
            OpenBlockTypePicker();
        }
    }

    public void OpenColorMenu()
    {
        if (!Editor.IsEditable)
        {
            return;
        }

        IsBlockTypePickerOpen = false;
        IsLinkEditorOpen = false;
        LinkError = null;
        IsColorMenuOpen = true;
        UpdateColorSwatches();
    }

    public void CloseColorMenu()
    {
        IsColorMenuOpen = false;
    }

    public void ToggleColorMenu()
    {
        if (IsColorMenuOpen)
        {
            CloseColorMenu();
        }
        else
        {
            OpenColorMenu();
        }
    }

    public void SelectTextColorTarget()
    {
        ColorTarget = ColorMenuTarget.Text;
    }

    public void SelectBackgroundColorTarget()
    {
        ColorTarget = ColorMenuTarget.Background;
    }

    public void ApplyColor(ColorSwatchViewModel swatch)
    {
        ArgumentNullException.ThrowIfNull(swatch);
        if (!Editor.IsEditable)
        {
            return;
        }

        if (ColorTarget == ColorMenuTarget.Text)
        {
            Editor.SetTextColor(swatch.TextColor);
        }
        else
        {
            Editor.SetBackgroundColor(swatch.BackgroundColor);
        }

        CloseColorMenu();
    }

    public void ResetColor()
    {
        if (!Editor.IsEditable)
        {
            return;
        }

        if (ColorTarget == ColorMenuTarget.Text)
        {
            Editor.RemoveTextColor();
        }
        else
        {
            Editor.RemoveBackgroundColor();
        }

        CloseColorMenu();
    }

    public void OpenLinkEditor()
    {
        if (!Editor.IsEditable)
        {
            return;
        }

        IsBlockTypePickerOpen = false;
        IsColorMenuOpen = false;
        var existing = FormattingCommands.GetLinkAtSelection(Editor.State);
        LinkUrl = existing ?? string.Empty;
        CanRemoveLink = existing is not null;
        LinkError = null;
        IsLinkEditorOpen = true;
    }

    public void ApplyLink()
    {
        if (!Editor.IsEditable)
        {
            return;
        }

        var trimmed = LinkUrl.Trim();
        if (trimmed.Length == 0)
        {
            RemoveLink();
            return;
        }

        if (!TryNormalizeLink(trimmed, out var normalized))
        {
            LinkError = InvalidLinkMessage;
            return;
        }

        if (!Editor.SetLink(normalized))
        {
            LinkError = ApplyLinkFailedMessage;
            return;
        }

        LinkUrl = normalized;
        LinkError = null;
        IsLinkEditorOpen = false;
    }

    public void RemoveLink()
    {
        if (!Editor.IsEditable)
        {
            return;
        }

        Editor.RemoveLink();
        CanRemoveLink = false;
        LinkError = null;
        IsLinkEditorOpen = false;
    }

    public void CancelLinkEditor()
    {
        IsLinkEditorOpen = false;
        LinkError = null;
    }

    partial void OnColorTargetChanged(ColorMenuTarget value)
    {
        OnPropertyChanged(nameof(IsTextColorTarget));
        OnPropertyChanged(nameof(IsBackgroundColorTarget));
        OnPropertyChanged(nameof(ActiveColorState));
        OnPropertyChanged(nameof(CurrentColor));
        OnPropertyChanged(nameof(IsDefaultColorActive));
        UpdateColorSwatches();
    }

    partial void OnTextColorStateChanged(ColorSelectionState value)
    {
        OnPropertyChanged(nameof(ActiveColorState));
        OnPropertyChanged(nameof(IsColorActive));
        OnPropertyChanged(nameof(IsDefaultColorActive));
    }

    partial void OnBackgroundColorStateChanged(ColorSelectionState value)
    {
        OnPropertyChanged(nameof(ActiveColorState));
        OnPropertyChanged(nameof(IsColorActive));
        OnPropertyChanged(nameof(IsDefaultColorActive));
    }

    partial void OnTextColorChanged(string? value)
    {
        OnPropertyChanged(nameof(CurrentColor));
    }

    partial void OnBackgroundColorChanged(string? value)
    {
        OnPropertyChanged(nameof(CurrentColor));
    }

    partial void OnIsLinkEditorOpenChanged(bool value)
    {
        if (!value)
        {
            LinkError = null;
        }
    }

    private static bool IsFormatActive(EditorState state, string key)
    {
        return key switch
        {
            "bold" => FormattingCommands.IsBoldActive(state),
            "italic" => FormattingCommands.IsItalicActive(state),
            "underline" => FormattingCommands.IsUnderlineActive(state),
            "strikethrough" => FormattingCommands.IsStrikethroughActive(state),
            "code" => FormattingCommands.IsCodeActive(state),
            _ => false,
        };
    }

    private static IReadOnlyList<Node> GetSelectedBlockNodes(
        EditorState state,
        DocumentSelection? selection,
        IReadOnlyList<TextBlockSlice> slices)
    {
        if (selection is null)
        {
            return Array.Empty<Node>();
        }

        if (!selection.IsCollapsed)
        {
            var nodes = new Node[slices.Count];
            for (var i = 0; i < slices.Count; i++)
            {
                nodes[i] = slices[i].Node;
            }

            return nodes;
        }

        return DocumentText.TryGetTextBlock(state.Document, selection.Start.Path, out var block)
            ? [block.Node]
            : Array.Empty<Node>();
    }

    private static bool IsBlockTypeActive(BlockTypeItemViewModel item, IReadOnlyList<Node> nodes)
    {
        if (nodes.Count == 0)
        {
            return false;
        }

        foreach (var node in nodes)
        {
            if (!string.Equals(node.Type, item.Type, StringComparison.Ordinal))
            {
                return false;
            }

            if (item.HeadingLevel is { } level &&
                node.Attributes.GetInt(AttributeKeys.Level, 1) != level)
            {
                return false;
            }
        }

        return true;
    }

    private BlockTypeItemViewModel CreateBlockType(
        string key,
        string label,
        string type,
        int? headingLevel,
        string iconKey)
    {
        var command = new RelayCommand(
            () =>
            {
                Editor.SetBlockType(type, headingLevel);
                CloseBlockTypePicker();
            },
            () => Editor.IsEditable);
        _commandStates.Add(command);
        return new BlockTypeItemViewModel(key, label, type, headingLevel, command, iconKey);
    }

    private ColorSwatchViewModel CreateSwatch(
        (string Key, string Label, string TextColor, string BackgroundColor) entry)
    {
        ColorSwatchViewModel? swatch = null;
        var command = new RelayCommand(() => ApplyColor(swatch!), () => Editor.IsEditable);
        _commandStates.Add(command);
        swatch = new ColorSwatchViewModel(
            entry.Key,
            entry.Label,
            entry.TextColor,
            entry.BackgroundColor,
            command);
        return swatch;
    }

    private void UpdateColorState(EditorState state)
    {
        var textColor = Editor.GetTextColorAtSelection();
        var backgroundColor = Editor.GetBackgroundColorAtSelection();
        TextColor = textColor;
        BackgroundColor = backgroundColor;
        TextColorState = GetColorSelectionState(state, InlineKeys.FontColor, textColor);
        BackgroundColorState = GetColorSelectionState(state, InlineKeys.BgColor, backgroundColor);
        UpdateColorSwatches();
    }

    private static ColorSelectionState GetColorSelectionState(
        EditorState state,
        string attributeKey,
        string? commonColor)
    {
        if (commonColor is not null)
        {
            return ColorSelectionState.Current;
        }

        if (state.Selection is null)
        {
            return ColorSelectionState.None;
        }

        foreach (var slice in DocumentText.GetSelectionSlices(state))
        {
            if (slice.Length == 0 || slice.Node.Delta is null)
            {
                continue;
            }

            var position = 0;
            foreach (var run in slice.Node.Delta.Runs)
            {
                var end = position + run.Text.Length;
                if (end > slice.Start && position < slice.End &&
                    !string.IsNullOrEmpty(run.Attributes.GetString(attributeKey)))
                {
                    return ColorSelectionState.Mixed;
                }

                position = end;
            }
        }

        return ColorSelectionState.None;
    }

    private void UpdateColorSwatches()
    {
        var target = ColorTarget;
        var state = target == ColorMenuTarget.Text ? TextColorState : BackgroundColorState;
        var current = target == ColorMenuTarget.Text ? TextColor : BackgroundColor;
        var targetLabel = target == ColorMenuTarget.Text ? "text color" : "background color";
        foreach (var swatch in ColorSwatches)
        {
            var value = target == ColorMenuTarget.Text ? swatch.TextColor : swatch.BackgroundColor;
            swatch.SwatchColor = value;
            swatch.AccessibleName = $"{swatch.Label} {targetLabel}";
            swatch.IsActive = state == ColorSelectionState.Current &&
                current is not null &&
                string.Equals(value, current.Trim(), StringComparison.OrdinalIgnoreCase);
        }
    }

    private static bool TryNormalizeLink(string trimmed, out string normalized)
    {
        normalized = string.Empty;
        if (trimmed.Any(char.IsWhiteSpace))
        {
            return false;
        }

        if (TryGetScheme(trimmed, out var scheme))
        {
            if (IsAllowedLinkScheme(scheme))
            {
                if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
                    IsAllowedLinkScheme(uri.Scheme) &&
                    HasLinkTarget(uri))
                {
                    normalized = trimmed;
                    return true;
                }

                return false;
            }

            var colon = trimmed.IndexOf(':');
            if (!trimmed.Contains("://", StringComparison.Ordinal) &&
                colon >= 0 &&
                IsAllDigits(trimmed.AsSpan(colon + 1)))
            {
                return TryPrefixHttps(trimmed, out normalized);
            }

            return false;
        }

        return TryPrefixHttps(trimmed, out normalized);
    }

    private static bool TryGetScheme(string value, out string scheme)
    {
        scheme = string.Empty;
        var colon = value.IndexOf(':');
        if (colon <= 0 || !char.IsAsciiLetter(value[0]))
        {
            return false;
        }

        for (var i = 1; i < colon; i++)
        {
            var c = value[i];
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('+' or '-' or '.'))
            {
                return false;
            }
        }

        scheme = value[..colon];
        return true;
    }

    private static bool IsAllowedLinkScheme(string scheme)
    {
        return string.Equals(scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || string.Equals(scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || string.Equals(scheme, "mailto", StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasLinkTarget(Uri uri)
    {
        if (string.Equals(uri.Scheme, "mailto", StringComparison.OrdinalIgnoreCase))
        {
            return uri.OriginalString.Length > uri.Scheme.Length + 1;
        }

        return !string.IsNullOrEmpty(uri.Host);
    }

    private static bool IsAllDigits(ReadOnlySpan<char> value)
    {
        if (value.IsEmpty)
        {
            return false;
        }

        foreach (var c in value)
        {
            if (!char.IsAsciiDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryPrefixHttps(string value, out string normalized)
    {
        normalized = string.Empty;
        var candidate = "https://" + value;
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrEmpty(uri.Host))
        {
            return false;
        }

        normalized = candidate;
        return true;
    }

    private void OnStateChanged(object? sender, EditorStateChangedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        Refresh();
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        if (e.PropertyName == nameof(EditorViewModel.IsEditable))
        {
            Refresh();
        }
    }
}
