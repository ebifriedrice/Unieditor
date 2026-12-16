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
/// collections of inline format items and block type choices, tracks the editor state so
/// active and enabled flags stay current, and exposes the link editing popover state. The
/// view model never mutates the document directly; every command forwards through
/// <see cref="EditorViewModel"/> and lets the resulting state change drive the next refresh.
/// </summary>
public partial class SelectionToolbarViewModel : ObservableObject, IDisposable
{
    private readonly List<IRelayCommand> _commandStates = new();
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
        BlockTypes =
        [
            CreateBlockType("paragraph", "Paragraph", CoreBlockTypes.Paragraph, null),
            CreateBlockType("heading1", "Heading 1", CoreBlockTypes.Heading, 1),
            CreateBlockType("heading2", "Heading 2", CoreBlockTypes.Heading, 2),
            CreateBlockType("heading3", "Heading 3", CoreBlockTypes.Heading, 3),
            CreateBlockType("bulleted", "Bulleted list", CoreBlockTypes.BulletedList, null),
            CreateBlockType("numbered", "Numbered list", CoreBlockTypes.NumberedList, null),
            CreateBlockType("todo", "To-do list", CoreBlockTypes.TodoList, null),
            CreateBlockType("quote", "Quote", CoreBlockTypes.Quote, null),
        ];

        editor.State.Changed += OnStateChanged;
        editor.PropertyChanged += OnEditorPropertyChanged;
        Refresh();
    }

    public EditorViewModel Editor { get; }

    public ObservableCollection<ToolbarItemViewModel> FormatItems { get; }

    public ObservableCollection<BlockTypeItemViewModel> BlockTypes { get; }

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

        var selectedNodes = GetSelectedBlockNodes(state, selection, slices);
        foreach (var item in BlockTypes)
        {
            item.IsActive = IsBlockTypeActive(item, selectedNodes);
            item.IsEnabled = isEditable;
        }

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

    private BlockTypeItemViewModel CreateBlockType(string key, string label, string type, int? headingLevel)
    {
        var command = new RelayCommand(
            () => Editor.SetBlockType(type, headingLevel),
            () => Editor.IsEditable);
        _commandStates.Add(command);
        return new BlockTypeItemViewModel(key, label, type, headingLevel, command);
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
