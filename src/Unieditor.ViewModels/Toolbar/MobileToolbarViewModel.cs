using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Menus;

namespace Unieditor.ViewModels.Toolbar;

/// <summary>
/// Touch editing state and actions for the persistent mobile toolbar and its full-screen
/// sheets. The editor remains the source of truth: formatting items come straight from the
/// owned selection toolbar, structural commands operate on the block at the caret or leading
/// selection edge, and every availability flag is recomputed from the current editor state.
/// The view model also owns the compact mobile link editor so touch editing never opens the
/// desktop anchored popover twice, while reusing the same link normalization and editor
/// commands.
/// </summary>
public partial class MobileToolbarViewModel : ObservableObject, IDisposable
{
    private const string InvalidLinkMessage = "Enter a valid http, https, or mailto link.";
    private const string ApplyLinkFailedMessage = "The link could not be applied to the current selection.";

    private readonly List<IRelayCommand> _commandStates = new();
    private DocumentSelection? _lastSelection;
    private bool _disposed;

    [ObservableProperty]
    private bool _isLinkEditorOpen;

    [ObservableProperty]
    private string _linkUrl = string.Empty;

    [ObservableProperty]
    private bool _canRemoveLink;

    [ObservableProperty]
    private string? _linkError;

    public MobileToolbarViewModel(EditorViewModel editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        Editor = editor;
        FormatItems = editor.Toolbar.FormatItems;
        InsertMenu = new BlockInsertMenuViewModel(BlockMenuCatalog.CreateDefault());
        TurnIntoMenu = new BlockInsertMenuViewModel(BlockMenuCatalog.CreateTurnInto());
        IndentCommand = new RelayCommand(Indent, () => CanIndent);
        OutdentCommand = new RelayCommand(Outdent, () => CanOutdent);
        MoveUpCommand = new RelayCommand(() => MoveUp(), () => CanMoveUp);
        MoveDownCommand = new RelayCommand(() => MoveDown(), () => CanMoveDown);
        DuplicateCommand = new RelayCommand(() => Duplicate(), () => CanDuplicate);
        DeleteCommand = new RelayCommand(() => Delete(), () => CanDelete);
        InsertBelowCommand = new RelayCommand(() => InsertBelow(), () => CanInsertBlock);
        OpenLinkEditorCommand = new RelayCommand(OpenLinkEditor, () => Editor.CanEditSelection);
        ApplyLinkCommand = new RelayCommand(ApplyLink, () => Editor.CanEditSelection);
        RemoveLinkCommand = new RelayCommand(RemoveLink, () => Editor.CanEditSelection);
        CancelLinkEditorCommand = new RelayCommand(CancelLinkEditor);
        _commandStates.Add(IndentCommand);
        _commandStates.Add(OutdentCommand);
        _commandStates.Add(MoveUpCommand);
        _commandStates.Add(MoveDownCommand);
        _commandStates.Add(DuplicateCommand);
        _commandStates.Add(DeleteCommand);
        _commandStates.Add(InsertBelowCommand);
        _commandStates.Add(OpenLinkEditorCommand);
        _commandStates.Add(ApplyLinkCommand);
        _commandStates.Add(RemoveLinkCommand);

        _lastSelection = editor.State.Selection;
        editor.State.Changed += OnStateChanged;
        editor.PropertyChanged += OnEditorPropertyChanged;
        Refresh();
    }

    public EditorViewModel Editor { get; }

    /// <summary>Inline format items shared with the desktop selection toolbar.</summary>
    public ObservableCollection<ToolbarItemViewModel> FormatItems { get; }

    /// <summary>Filter state over the shared insert catalog used by the Insert block sheet.</summary>
    public BlockInsertMenuViewModel InsertMenu { get; }

    /// <summary>Filter state over the shared turn-into catalog used by the Turn into sheet.</summary>
    public BlockInsertMenuViewModel TurnIntoMenu { get; }

    public SelectionToolbarViewModel SelectionToolbar => Editor.Toolbar;

    public IRelayCommand UndoCommand => Editor.UndoCommand;

    public IRelayCommand RedoCommand => Editor.RedoCommand;

    public IRelayCommand IndentCommand { get; }

    public IRelayCommand OutdentCommand { get; }

    public IRelayCommand MoveUpCommand { get; }

    public IRelayCommand MoveDownCommand { get; }

    public IRelayCommand DuplicateCommand { get; }

    public IRelayCommand DeleteCommand { get; }

    public IRelayCommand InsertBelowCommand { get; }

    public IRelayCommand OpenLinkEditorCommand { get; }

    public IRelayCommand ApplyLinkCommand { get; }

    public IRelayCommand RemoveLinkCommand { get; }

    public IRelayCommand CancelLinkEditorCommand { get; }

    public bool CanUndo => Editor.CanUndo;

    public bool CanRedo => Editor.CanRedo;

    /// <summary>True when a selection exists and every block it intersects is editable.</summary>
    public bool IsSelectionContentEditable => Editor.IsSelectionContentEditable;

    /// <summary>True when the current selection may be formatted or linked.</summary>
    public bool CanEditSelection => Editor.CanEditSelection;

    /// <summary>True when the target block is effectively editable.</summary>
    public bool TargetBlockIsContentEditable =>
        TryGetTargetPath(out var path) && Editor.IsContentEditable(path);

    /// <summary>True when the target block can have its contenteditable state toggled.</summary>
    public bool CanToggleContentEditable =>
        TryGetTargetBlock(out var block) && BlockMenuRules.CanToggleContentEditable(Editor, block);

    public bool CanInsertBlock =>
        Editor.IsEditable &&
        TryGetTargetPath(out var path) &&
        Editor.IsContentEditable(path) &&
        Editor.IsParentContentEditable(path);

    public bool CanTurnInto
    {
        get
        {
            if (!Editor.IsEditable ||
                !TryGetTargetPath(out var path) ||
                !Editor.IsContentEditable(path) ||
                !Editor.TryFindBlock(path, out var block))
            {
                return false;
            }

            foreach (var item in BlockMenuCatalog.CreateTurnInto())
            {
                if (BlockMenuRules.IsConversionAvailable(Editor, block, item))
                {
                    return true;
                }
            }

            return false;
        }
    }

    public bool CanIndent =>
        Editor.IsEditable &&
        Editor.IsSelectionContentEditable &&
        BlockCommands.CanIndent(Editor.State);

    public bool CanOutdent =>
        Editor.IsEditable &&
        Editor.IsSelectionContentEditable &&
        BlockCommands.CanOutdent(Editor.State);

    public bool CanMoveUp => TryGetTargetPath(out var path) && BlockMenuRules.CanMove(Editor, path, -1);

    public bool CanMoveDown => TryGetTargetPath(out var path) && BlockMenuRules.CanMove(Editor, path, 1);

    public bool CanDuplicate =>
        Editor.IsEditable &&
        TryGetTargetPath(out var path) &&
        Editor.IsContentEditable(path) &&
        Editor.IsParentContentEditable(path);

    public bool CanDelete =>
        Editor.IsEditable &&
        TryGetTargetPath(out var path) &&
        Editor.IsSubtreeContentEditable(path) &&
        Editor.IsParentContentEditable(path);

    /// <summary>The block path targeted by structural toolbar and actions-sheet commands.</summary>
    public NodePath? TargetBlockPath => TryGetTargetPath(out var path) ? path : null;

    /// <summary>The footer summary for the current target block, or empty when missing.</summary>
    public string TargetBlockCountText => BlockTextStatistics.Format(GetTargetBlock());

    /// <summary>
    /// Resolves the current target block path: the leading selection endpoint when a range
    /// is selected, or the caret block when collapsed. Returns false when there is no usable
    /// selection or the path no longer addresses a document node.
    /// </summary>
    public bool TryGetTargetPath(out NodePath path)
    {
        path = default;
        var selection = Editor.Selection;
        if (selection is null)
        {
            return false;
        }

        var candidate = selection.Start.Path;
        if (candidate.IsRoot ||
            !Editor.State.Document.TryGetNode(candidate, out var node) ||
            node is null)
        {
            return false;
        }

        path = candidate;
        return true;
    }

    /// <summary>
    /// Returns the block view model addressed by <see cref="TryGetTargetPath"/>.
    /// </summary>
    public bool TryGetTargetBlock([NotNullWhen(true)] out BlockViewModel? block)
    {
        if (!TryGetTargetPath(out var path) || !Editor.TryFindBlock(path, out var found))
        {
            block = null;
            return false;
        }

        block = found;
        return true;
    }

    /// <summary>
    /// Rebuilds every availability flag and link-removal state from the current editor state.
    /// </summary>
    public void Refresh()
    {
        if (_disposed)
        {
            return;
        }

        var state = Editor.State;
        var selection = state.Selection;
        var selectionChanged = !Equals(_lastSelection, selection);
        _lastSelection = selection;

        var isEditable = Editor.IsEditable;
        var canEditSelection = Editor.CanEditSelection;
        CanRemoveLink = FormattingCommands.GetLinkAtSelection(state) is not null;
        if (IsLinkEditorOpen && (selectionChanged || !isEditable || !canEditSelection))
        {
            IsLinkEditorOpen = false;
            LinkError = null;
        }

        OnPropertyChanged(nameof(IsSelectionContentEditable));
        OnPropertyChanged(nameof(CanEditSelection));
        OnPropertyChanged(nameof(TargetBlockIsContentEditable));
        OnPropertyChanged(nameof(CanToggleContentEditable));
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        OnPropertyChanged(nameof(CanInsertBlock));
        OnPropertyChanged(nameof(CanTurnInto));
        OnPropertyChanged(nameof(CanIndent));
        OnPropertyChanged(nameof(CanOutdent));
        OnPropertyChanged(nameof(CanMoveUp));
        OnPropertyChanged(nameof(CanMoveDown));
        OnPropertyChanged(nameof(CanDuplicate));
        OnPropertyChanged(nameof(CanDelete));
        OnPropertyChanged(nameof(TargetBlockPath));
        OnPropertyChanged(nameof(TargetBlockCountText));

        foreach (var command in _commandStates)
        {
            command.NotifyCanExecuteChanged();
        }
    }

    /// <summary>Formats a summary line for the current target block.</summary>
    public string GetCurrentBlockCountText()
    {
        return TargetBlockCountText;
    }

    /// <summary>
    /// Projects the shared insert catalog into rows for the full-screen Insert block sheet,
    /// preserving catalog groups and shortcut hints.
    /// </summary>
    public IReadOnlyList<MobileSheetItem> GetInsertSheetItems()
    {
        var canInsert = Editor.IsEditable &&
            Editor.IsSelectionContentEditable &&
            Editor.Selection is { } selection &&
            Editor.IsParentContentEditable(selection.Start.Path);
        var items = new List<MobileSheetItem>(InsertMenu.AllItems.Count);
        foreach (var item in InsertMenu.AllItems)
        {
            items.Add(new MobileSheetItem(item.Key, item.Title, item.IconKey, item.Group)
            {
                ShortcutHint = item.ShortcutHint,
                IsEnabled = canInsert && item.IsAvailable,
                ActionKey = "insert",
                BlockItem = item,
            });
        }

        return items;
    }

    /// <summary>
    /// Projects the shared turn-into catalog into grouped rows where the current type is
    /// marked active and unavailable conversions are disabled.
    /// </summary>
    public IReadOnlyList<MobileSheetItem> GetTurnIntoSheetItems()
    {
        var hasTarget = TryGetTargetPath(out var path);
        var targetEditable = hasTarget && Editor.IsContentEditable(path);
        var items = new List<MobileSheetItem>(TurnIntoMenu.AllItems.Count);
        foreach (var item in TurnIntoMenu.AllItems)
        {
            var isCurrent = hasTarget &&
                BlockMenuRules.IsConversionCurrent(Editor, path, item);
            var isAvailable = hasTarget &&
                BlockMenuRules.IsConversionAvailable(Editor, path, item);
            items.Add(new MobileSheetItem(item.Key, item.Title, item.IconKey, item.Group)
            {
                IsActive = isCurrent,
                IsEnabled = Editor.IsEditable && targetEditable && (isCurrent || isAvailable),
                ActionKey = "convert",
                BlockItem = item,
            });
        }

        return items;
    }

    /// <summary>
    /// Projects the supported actions sheet rows, grouped into text conversions and block
    /// operations with availability taken from the current target block.
    /// </summary>
    public IReadOnlyList<MobileSheetItem> GetActionSheetItems()
    {
        var hasTarget = TryGetTargetPath(out var path);
        var targetEditable = hasTarget && Editor.IsContentEditable(path);
        const string contentEditableKey = "toggle-contenteditable";
        var contentEditableIcon = targetEditable ? "pencil" : "pencil-off";

        return
        [
            new MobileSheetItem("turn-into", "Turn into", "turn-into", "Text")
            {
                IsEnabled = CanTurnInto,
                ShowChevron = true,
                ActionKey = "turn-into",
            },
            new MobileSheetItem("color", "Color", "color", "Text")
            {
                IsEnabled = CanEditSelection,
                ShowChevron = true,
                ActionKey = "color",
            },
            new MobileSheetItem("insert-below", "Insert below", "insert-below", "Text")
            {
                IsEnabled = CanInsertBlock,
                ActionKey = "insert-below",
            },
            new MobileSheetItem("duplicate", "Duplicate", "duplicate")
            {
                IsEnabled = CanDuplicate,
                ActionKey = "duplicate",
            },
            new MobileSheetItem("move-up", "Move up", "move-up")
            {
                IsEnabled = CanMoveUp,
                ActionKey = "move-up",
            },
            new MobileSheetItem("move-down", "Move down", "move-down")
            {
                IsEnabled = CanMoveDown,
                ActionKey = "move-down",
            },
            new MobileSheetItem(contentEditableKey, "Contenteditable", contentEditableIcon, "Block")
            {
                IsEnabled = CanToggleContentEditable,
                IsActive = targetEditable,
                ActionKey = contentEditableKey,
            },
            new MobileSheetItem("delete", "Delete", "trash")
            {
                IsEnabled = CanDelete,
                IsDestructive = true,
                ActionKey = "delete",
            },
        ];
    }

    /// <summary>Inserts the catalog kind at the current caret block.</summary>
    public bool InsertBlockItem(BlockMenuItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return Editor.IsEditable &&
            Editor.IsSelectionContentEditable &&
            Editor.Selection is { } selection &&
            Editor.IsParentContentEditable(selection.Start.Path) &&
            Editor.InsertBlockKind(item.Kind);
    }

    /// <summary>
    /// Converts the target block to the catalog item's type using the existing conversion
    /// guards. Tapping the already-current type is a no-op returning false.
    /// </summary>
    public bool ConvertBlock(BlockMenuItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!Editor.IsEditable || !TryGetTargetPath(out var path))
        {
            return false;
        }

        if (!BlockMenuRules.TryMapConversion(item.Kind, out var type, out var headingLevel) ||
            BlockMenuRules.IsConversionCurrent(Editor, path, item))
        {
            return false;
        }

        return Editor.ConvertBlock(path, type, headingLevel);
    }

    /// <summary>Executes a supported actions-sheet entry by its stable action key.</summary>
    public bool ExecuteAction(string? actionKey)
    {
        switch (actionKey)
        {
            case "insert-below":
                return InsertBelow();
            case "duplicate":
                return Duplicate();
            case "move-up":
                return MoveUp();
            case "move-down":
                return MoveDown();
            case "toggle-contenteditable":
            case "contenteditable":
                return ToggleTargetBlockContentEditable();
            case "make-editable":
                return SetTargetBlockContentEditable(true);
            case "make-non-editable":
                return SetTargetBlockContentEditable(false);
            case "delete":
                return Delete();
            default:
                return false;
        }
    }

    /// <summary>Inserts an empty paragraph immediately after the target block.</summary>
    public bool InsertBelow()
    {
        if (!Editor.IsEditable ||
            !TryGetTargetPath(out var path) ||
            !Editor.IsContentEditable(path) ||
            !Editor.IsParentContentEditable(path))
        {
            return false;
        }

        return Editor.InsertBlockKind(BlockInsertKind.Paragraph, afterPath: path);
    }

    /// <summary>Sets the current target block editable or non-editable.</summary>
    public bool SetTargetBlockContentEditable(bool contentEditable)
    {
        if (!Editor.IsEditable || !TryGetTargetPath(out var path))
        {
            return false;
        }

        return Editor.SetBlockContentEditable(path, contentEditable);
    }

    /// <summary>Flips the effective contenteditable state of the current target block.</summary>
    public bool ToggleTargetBlockContentEditable()
    {
        if (!Editor.IsEditable || !TryGetTargetPath(out var path))
        {
            return false;
        }

        return Editor.ToggleBlockContentEditable(path);
    }

    public void OpenLinkEditor()
    {
        if (!Editor.CanEditSelection)
        {
            return;
        }

        var existing = FormattingCommands.GetLinkAtSelection(Editor.State);
        LinkUrl = existing ?? string.Empty;
        CanRemoveLink = existing is not null;
        LinkError = null;
        IsLinkEditorOpen = true;
    }

    public void ApplyLink()
    {
        if (!Editor.CanEditSelection)
        {
            return;
        }

        var trimmed = LinkUrl.Trim();
        if (trimmed.Length == 0)
        {
            RemoveLink();
            return;
        }

        if (!LinkUrlValidator.TryNormalizeLink(trimmed, out var normalized))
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
        if (!Editor.CanEditSelection)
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

    partial void OnIsLinkEditorOpenChanged(bool value)
    {
        if (!value)
        {
            LinkError = null;
        }
    }

    private BlockViewModel? GetTargetBlock()
    {
        return TryGetTargetBlock(out var block) ? block : null;
    }

    private void Indent()
    {
        Editor.Indent();
    }

    private void Outdent()
    {
        Editor.Outdent();
    }

    private bool MoveUp()
    {
        return TryGetTargetPath(out var path) && Editor.MoveBlockUp(path);
    }

    private bool MoveDown()
    {
        return TryGetTargetPath(out var path) && Editor.MoveBlockDown(path);
    }

    private bool Duplicate()
    {
        return TryGetTargetPath(out var path) && Editor.DuplicateBlock(path);
    }

    private bool Delete()
    {
        return TryGetTargetPath(out var path) && Editor.DeleteBlock(path);
    }

    private void OnStateChanged(object? sender, EditorStateChangedEventArgs e)
    {
        Refresh();
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(EditorViewModel.IsEditable)
            or nameof(EditorViewModel.CanUndo)
            or nameof(EditorViewModel.CanRedo))
        {
            Refresh();
        }
    }
}
