using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Commands;
using Unieditor.Core.Editing;

namespace Unieditor.ViewModels.Toolbar;

/// <summary>
/// View model for the floating toolbar shown over a non-empty text selection. It owns stable
/// collections of inline format items and block type choices, tracks the editor state so
/// active and enabled flags stay current, and exposes the link editing popover state. The
/// view model never mutates the document directly; every command forwards through
/// <see cref="EditorViewModel"/> and lets the resulting state change drive the next refresh.
/// </summary>
public partial class SelectionToolbarViewModel : ObservableObject, IDisposable
{
    private bool _disposed;

    [ObservableProperty]
    private bool _isVisible;

    public SelectionToolbarViewModel(EditorViewModel editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        Editor = editor;
        FormatItems =
        [
            new ToolbarItemViewModel("bold", "Bold", "Bold", editor.ToggleBoldCommand),
            new ToolbarItemViewModel("italic", "Italic", "Italic", editor.ToggleItalicCommand),
            new ToolbarItemViewModel("underline", "Underline", "Underline", editor.ToggleUnderlineCommand),
            new ToolbarItemViewModel(
                "strikethrough",
                "Strikethrough",
                "Strikethrough",
                editor.ToggleStrikethroughCommand),
            new ToolbarItemViewModel("code", "Inline code", "Inline code", editor.ToggleInlineCodeCommand),
        ];

        editor.State.Changed += OnStateChanged;
        editor.PropertyChanged += OnEditorPropertyChanged;
        Refresh();
    }

    public EditorViewModel Editor { get; }

    public ObservableCollection<ToolbarItemViewModel> FormatItems { get; }

    /// <summary>
    /// Recomputes visibility and item state from the current editor state. Collections and
    /// item instances are never replaced; only observable properties are updated.
    /// </summary>
    public void Refresh()
    {
        var state = Editor.State;
        var selection = state.Selection;
        var isEditable = Editor.IsEditable;
        IReadOnlyList<TextBlockSlice> slices =
            selection is not null && !selection.IsCollapsed
                ? DocumentText.GetSelectionSlices(state)
                : Array.Empty<TextBlockSlice>();
        IsVisible = isEditable && slices.Any(slice => slice.Length > 0);

        foreach (var item in FormatItems)
        {
            item.IsActive = IsFormatActive(state, item.Key);
            item.IsEnabled = isEditable;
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
