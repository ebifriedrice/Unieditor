using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Menus;
using Unieditor.ViewModels.Toolbar;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Reusable block action menu surface for a single target block. The panel hosts a search
/// field that filters both the conversion items from <see cref="BlockMenuCatalog"/> and the
/// structural actions (duplicate, move up/down, delete), renders compact icon rows and shows a
/// word/character count footer computed from the block text. Actions execute directly through
/// <see cref="EditorViewModel"/> commands so every mutation is one undoable structural step;
/// the host listens to <see cref="ActionApplied"/> and <see cref="DismissRequested"/> to
/// close the overlay and return focus to the editor.
/// </summary>
public partial class BlockActionsMenuView : UserControl
{
    private enum ActionKind
    {
        TurnInto,
        Conversion,
        Duplicate,
        MoveUp,
        MoveDown,
        ToggleContentEditable,
        Delete,
    }

    private sealed class ActionEntry
    {
        public required ActionKind Kind { get; init; }

        public required string Key { get; init; }

        public required string Label { get; init; }

        public required string Description { get; init; }

        public required string IconKey { get; init; }

        public IReadOnlyList<string> Keywords { get; init; } = Array.Empty<string>();

        public string? Shortcut { get; init; }

        public BlockMenuItem? Conversion { get; init; }

        public bool IsDestructive { get; init; }

        public bool IsChecked { get; init; }
    }

    public static readonly StyledProperty<EditorViewModel?> EditorProperty =
        AvaloniaProperty.Register<BlockActionsMenuView, EditorViewModel?>(nameof(Editor));

    public static readonly StyledProperty<BlockViewModel?> TargetBlockProperty =
        AvaloniaProperty.Register<BlockActionsMenuView, BlockViewModel?>(nameof(TargetBlock));

    private readonly List<(ActionEntry Entry, Button Row, bool IsEnabled)> _rows = new();
    private bool _suppressRebuild;
    private int _selectedIndex = -1;

    public BlockActionsMenuView()
    {
        InitializeComponent();
        PART_SearchBox.PropertyChanged += OnSearchBoxPropertyChanged;
    }

    public EditorViewModel? Editor
    {
        get => GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    public BlockViewModel? TargetBlock
    {
        get => GetValue(TargetBlockProperty);
        set => SetValue(TargetBlockProperty, value);
    }

    /// <summary>The floating panel surface hosting the search field, rows and footer.</summary>
    public Border MenuSurface => PART_ActionMenuSurface;

    /// <summary>The live filter TextBox at the top of the panel.</summary>
    public TextBox SearchBox => PART_SearchBox;

    /// <summary>The scrollable row container below the search field.</summary>
    public StackPanel RowsPanel => PART_Rows;

    public ScrollViewer RowsScrollViewer => PART_ScrollViewer;

    public Border Footer => PART_Footer;

    public TextBlock CountText => PART_CountText;

    /// <summary>The footer word/character summary for the target block.</summary>
    public string FooterText => PART_CountText.Text ?? string.Empty;

    /// <summary>Raised after an enabled mutating action has been attempted.</summary>
    public event EventHandler? ActionApplied;

    /// <summary>Raised when Escape or another dismiss affordance requests closing.</summary>
    public event EventHandler? DismissRequested;

    /// <summary>
    /// Opens the menu for <paramref name="block"/> with a clean search query and rebuilds all
    /// rows, enabled states and the footer count against <paramref name="editor"/>.
    /// </summary>
    public void Open(EditorViewModel editor, BlockViewModel block)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(block);
        _suppressRebuild = true;
        try
        {
            Editor = editor;
            TargetBlock = block;
            PART_SearchBox.Text = string.Empty;
        }
        finally
        {
            _suppressRebuild = false;
        }

        _selectedIndex = -1;
        RebuildRows();
    }

    /// <summary>Clears the target and rows while keeping the panel instance reusable.</summary>
    public void Close()
    {
        _suppressRebuild = true;
        try
        {
            PART_SearchBox.Text = string.Empty;
            TargetBlock = null;
            Editor = null;
        }
        finally
        {
            _suppressRebuild = false;
        }

        _selectedIndex = -1;
        RebuildRows();
    }

    /// <summary>
    /// Rebuilds rows and the footer from current editor state while preserving the search
    /// query. Useful when an external document change keeps the target block alive.
    /// </summary>
    public void Refresh()
    {
        RebuildRows(resetSelection: false);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == EditorProperty || change.Property == TargetBlockProperty)
        {
            if (!_suppressRebuild)
            {
                RebuildRows();
            }
        }
    }

    private EditorViewModel? EffectiveEditor => Editor ?? TargetBlock?.Editor;

    private void OnSearchBoxPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TextBox.TextProperty && !_suppressRebuild)
        {
            RebuildRows(resetSelection: true);
        }
    }

    private void OnSearchBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DismissRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (e.Key is Key.Down or Key.Up)
        {
            MoveSelection(e.Key == Key.Down ? 1 : -1);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            if (SelectedRow() is { } selected)
            {
                ActivateEntry(selected.Row, selected.Entry);
            }

            e.Handled = true;
        }
    }

    private (ActionEntry Entry, Button Row, bool IsEnabled)? SelectedRow()
    {
        if (_selectedIndex >= 0 && _selectedIndex < _rows.Count && _rows[_selectedIndex].IsEnabled)
        {
            return _rows[_selectedIndex];
        }

        return null;
    }

    private void MoveSelection(int delta)
    {
        var enabledIndices = new List<int>();
        for (var i = 0; i < _rows.Count; i++)
        {
            if (_rows[i].IsEnabled)
            {
                enabledIndices.Add(i);
            }
        }

        if (enabledIndices.Count == 0)
        {
            _selectedIndex = -1;
            UpdateSelectionClasses();
            return;
        }

        var currentPosition = enabledIndices.IndexOf(_selectedIndex);
        int nextPosition;
        if (currentPosition < 0)
        {
            nextPosition = delta > 0 ? 0 : enabledIndices.Count - 1;
        }
        else
        {
            nextPosition = (currentPosition + delta + enabledIndices.Count) % enabledIndices.Count;
        }

        _selectedIndex = enabledIndices[nextPosition];
        UpdateSelectionClasses();
        if (_rows[_selectedIndex].Row.IsAttachedToVisualTree())
        {
            _rows[_selectedIndex].Row.BringIntoView();
        }
    }

    private void UpdateSelectionClasses()
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i].Row;
            if (i == _selectedIndex)
            {
                if (!row.Classes.Contains("selected"))
                {
                    row.Classes.Add("selected");
                }
            }
            else if (row.Classes.Contains("selected"))
            {
                row.Classes.Remove("selected");
            }
        }
    }

    private void RebuildRows(bool resetSelection = true)
    {
        _rows.Clear();
        PART_Rows.Children.Clear();
        if (resetSelection)
        {
            _selectedIndex = -1;
        }

        var editor = EffectiveEditor;
        var block = TargetBlock;
        UpdateFooter(block);
        if (editor is null || block is null)
        {
            return;
        }

        var query = PART_SearchBox.Text ?? string.Empty;
        var filtered = !string.IsNullOrWhiteSpace(query);
        var entries = GetMatchingEntries(query, CreateActionEntries(block));
        PART_Rows.Children.Add(CreateSectionHeader(filtered ? "Filtered results" : "Text"));
        if (entries.Count == 0)
        {
            PART_Rows.Children.Add(CreateNoResultsRow());
            return;
        }

        foreach (var entry in entries)
        {
            var row = CreateRow(entry, editor, block, out var isEnabled);
            PART_Rows.Children.Add(row);
            _rows.Add((entry, row, isEnabled));
        }

        UpdateSelectionClasses();
    }

    private List<ActionEntry> GetMatchingEntries(
        string query,
        IReadOnlyList<ActionEntry> entries)
    {
        var trimmed = query.Trim();
        if (trimmed.Length == 0)
        {
            return entries.ToList();
        }

        var tokens = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var matches = new List<ActionEntry>();
        foreach (var entry in entries)
        {
            if (MatchesAllTokens(entry, tokens))
            {
                matches.Add(entry);
            }
        }

        return matches;
    }

    private static bool MatchesAllTokens(ActionEntry entry, string[] tokens)
    {
        foreach (var token in tokens)
        {
            if (!MatchesToken(entry, token))
            {
                return false;
            }
        }

        return true;
    }

    private static bool MatchesToken(ActionEntry entry, string token)
    {
        if (Contains(entry.Label, token) || Contains(entry.Description, token) || Contains(entry.Key, token))
        {
            return true;
        }

        foreach (var keyword in entry.Keywords)
        {
            if (Contains(keyword, token))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Contains(string value, string token)
    {
        return value.Contains(token, StringComparison.OrdinalIgnoreCase);
    }

    private TextBlock CreateSectionHeader(string text)
    {
        return new TextBlock
        {
            Classes = { "menu-section-header", "action-menu-section-header" },
            Text = text,
        };
    }

    private Button CreateNoResultsRow()
    {
        var row = new Button
        {
            Classes = { "menu-row", "action-menu-row", "no-results" },
            Content = new TextBlock
            {
                Classes = { "menu-no-results-label" },
                Text = "No results",
            },
            IsEnabled = false,
            Focusable = false,
        };
        AutomationProperties.SetName(row, "No results");
        return row;
    }

    private Button CreateRow(
        ActionEntry entry,
        EditorViewModel editor,
        BlockViewModel block,
        out bool isEnabled)
    {
        isEnabled = IsEntryAvailable(entry, editor, block);

        var grid = new Grid
        {
            Classes = { "menu-row-grid" },
        };
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

        var iconTile = new Border
        {
            Classes = { "menu-icon-tile" },
            Child = new Icon
            {
                Classes = { "menu-icon" },
                IconKey = entry.IconKey,
            },
        };
        Grid.SetColumn(iconTile, 0);
        grid.Children.Add(iconTile);

        var label = new TextBlock
        {
            Classes = { "menu-label" },
            Text = entry.Label,
        };
        Grid.SetColumn(label, 1);
        grid.Children.Add(label);

        if (!string.IsNullOrEmpty(entry.Shortcut))
        {
            var shortcut = new TextBlock
            {
                Classes = { "menu-shortcut" },
                Text = entry.Shortcut,
            };
            Grid.SetColumn(shortcut, 2);
            grid.Children.Add(shortcut);
        }
        else if (entry.IsChecked)
        {
            var check = new Icon
            {
                Classes = { "menu-check" },
                IconKey = "check",
            };
            Grid.SetColumn(check, 2);
            grid.Children.Add(check);
        }

        var row = new Button
        {
            Classes = { "menu-row", "action-menu-row" },
            Content = grid,
            Tag = entry,
            Focusable = false,
            IsEnabled = isEnabled,
        };
        if (entry.Kind == ActionKind.Conversion)
        {
            row.Classes.Add("conversion-row");
        }
        else if (entry.Kind != ActionKind.TurnInto)
        {
            row.Classes.Add("action-row");
        }

        if (entry.IsDestructive)
        {
            row.Classes.Add("destructive");
        }

        AutomationProperties.SetName(row, entry.Label);
        AutomationProperties.SetHelpText(row, entry.Description);
        AutomationProperties.SetAutomationId(row, "block-action-" + entry.Key);
        row.Click += OnRowClick;
        return row;
    }

    private void OnRowClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not Button { Tag: ActionEntry entry } row)
        {
            return;
        }

        ActivateEntry(row, entry);
    }

    private void ActivateEntry(Button row, ActionEntry entry)
    {
        if (!row.IsEnabled)
        {
            return;
        }

        var editor = EffectiveEditor;
        var block = TargetBlock;
        if (editor is null || block is null)
        {
            return;
        }

        if (entry.Kind == ActionKind.TurnInto)
        {
            // Conversion choices are already projected inline below this row; reaffirm the
            // expanded state so a click never collapses them away.
            if (_selectedIndex < 0)
            {
                for (var i = 0; i < _rows.Count; i++)
                {
                    if (ReferenceEquals(_rows[i].Row, row))
                    {
                        _selectedIndex = i;
                        break;
                    }
                }

                UpdateSelectionClasses();
            }

            return;
        }

        switch (entry.Kind)
        {
            case ActionKind.Conversion:
                if (entry.Conversion is not null &&
                    BlockMenuRules.TryMapConversion(entry.Conversion.Kind, out var type, out var headingLevel))
                {
                    editor.ConvertBlock(block.Path, type, headingLevel);
                }

                break;
            case ActionKind.Duplicate:
                editor.DuplicateBlock(block.Path);
                break;
            case ActionKind.MoveUp:
                editor.MoveBlockUp(block.Path);
                break;
            case ActionKind.MoveDown:
                editor.MoveBlockDown(block.Path);
                break;
            case ActionKind.ToggleContentEditable:
                editor.ToggleBlockContentEditable(block.Path);
                break;
            case ActionKind.Delete:
                editor.DeleteBlock(block.Path);
                break;
        }

        ActionApplied?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateFooter(BlockViewModel? block)
    {
        PART_CountText.Text = BlockTextStatistics.Format(block);
    }

    private static bool IsEntryAvailable(
        ActionEntry entry,
        EditorViewModel editor,
        BlockViewModel block)
    {
        if (block.Path.IsRoot)
        {
            return false;
        }

        if (!editor.State.Document.TryGetNode(block.Path, out var node) || node is null)
        {
            return false;
        }

        if (entry.Kind == ActionKind.ToggleContentEditable)
        {
            return BlockMenuRules.CanToggleContentEditable(editor, block);
        }

        if (!editor.IsEditable || !block.IsContentEditable)
        {
            return false;
        }

        return entry.Kind switch
        {
            ActionKind.TurnInto => BlockMenuCatalog.CreateTurnInto()
                .Any(item => BlockMenuRules.IsConversionAvailable(editor, block, item)),
            ActionKind.Conversion => entry.Conversion is not null &&
                BlockMenuRules.IsConversionAvailable(editor, block, entry.Conversion),
            ActionKind.Duplicate => editor.IsParentContentEditable(block.Path),
            ActionKind.MoveUp => BlockMenuRules.CanMove(editor, block.Path, -1),
            ActionKind.MoveDown => BlockMenuRules.CanMove(editor, block.Path, 1),
            ActionKind.Delete => editor.IsSubtreeContentEditable(block.Path) &&
                editor.IsParentContentEditable(block.Path),
            _ => false,
        };
    }

    private static IReadOnlyList<ActionEntry> CreateActionEntries(BlockViewModel block)
    {
        var editable = block.IsContentEditable;
        var entries = new List<ActionEntry>
        {
            new()
            {
                Kind = ActionKind.TurnInto,
                Key = "turn-into",
                Label = "Turn into",
                Description = "Turn this block into another type.",
                IconKey = "turn-into",
                Keywords = ["turn", "into", "convert", "convert-to", "change", "type"],
            },
        };

        foreach (var item in BlockMenuCatalog.CreateTurnInto())
        {
            entries.Add(new ActionEntry
            {
                Kind = ActionKind.Conversion,
                Key = item.Key,
                Label = item.Title,
                Description = item.Description,
                IconKey = item.IconKey,
                Keywords = item.Keywords,
                Conversion = item,
            });
        }

        entries.Add(new ActionEntry
        {
            Kind = ActionKind.Duplicate,
            Key = "duplicate",
            Label = "Duplicate",
            Description = "Create a copy of this block.",
            IconKey = "duplicate",
            Keywords = ["duplicate", "copy", "clone", "ctrl+d"],
            Shortcut = "Ctrl+D",
        });
        entries.Add(new ActionEntry
        {
            Kind = ActionKind.MoveUp,
            Key = "move-up",
            Label = "Move up",
            Description = "Move this block up.",
            IconKey = "move-up",
            Keywords = ["move", "up", "earlier", "previous"],
        });
        entries.Add(new ActionEntry
        {
            Kind = ActionKind.MoveDown,
            Key = "move-down",
            Label = "Move down",
            Description = "Move this block down.",
            IconKey = "move-down",
            Keywords = ["move", "down", "later", "next"],
        });
        entries.Add(new ActionEntry
        {
            Kind = ActionKind.ToggleContentEditable,
            Key = "contenteditable",
            Label = "Contenteditable",
            Description = editable
                ? "Currently editable. Click to make this block non-editable."
                : "Currently non-editable. Click to make this block editable.",
            IconKey = editable ? "pencil" : "pencil-off",
            Keywords = ["contenteditable", "content editable", "editable", "edit", "non-editable"],
            IsChecked = editable,
        });
        entries.Add(new ActionEntry
        {
            Kind = ActionKind.Delete,
            Key = "delete",
            Label = "Delete",
            Description = "Delete this block.",
            IconKey = "trash",
            Keywords = ["delete", "remove", "trash", "del"],
            Shortcut = "Del",
            IsDestructive = true,
        });
        return entries;
    }
}
