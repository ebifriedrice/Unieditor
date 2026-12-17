using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Notion-style floating table action menu for the desktop/touch popover. Hosts a search field
/// that filters the target row or column actions (header toggle, insert above/below or
/// left/right, duplicate, clear contents, delete), renders each action as an icon and label
/// row with a real toggle switch for the header flag, shortcut hints and a context footer with
/// cell/word counts. Keyboard Down/Up move the highlighted row, Enter runs it, Escape dismisses
/// without mutation, and mutating actions execute through the guarded editor commands so each
/// is one undo step. The host popup closes on <see cref="ActionApplied"/> or
/// <see cref="DismissRequested"/> and restores editor focus.
/// </summary>
public partial class TableActionMenuView : UserControl
{
    private sealed class RowRecord
    {
        public required TableActionEntry Entry { get; init; }

        public required Control Control { get; init; }

        public required bool IsEnabled { get; init; }

        public ToggleButton? Toggle { get; init; }
    }

    private readonly List<RowRecord> _rows = new();
    private bool _suppressRebuild;
    private bool _suppressToggle;
    private int _selectedIndex = -1;

    public TableActionMenuView()
    {
        InitializeComponent();
        PART_SearchBox.PropertyChanged += OnSearchBoxPropertyChanged;
    }

    public EditorViewModel? Editor { get; private set; }

    public TableBlockViewModel? Table { get; private set; }

    public TableActionTarget Target { get; private set; } = TableActionTarget.Row;

    public int TargetIndex { get; private set; }

    /// <summary>Resolved cell when <see cref="Target"/> is <see cref="TableActionTarget.Cell"/>.</summary>
    public TableCellBlockViewModel? TargetCell =>
        TableActionCatalog.GetCellTarget(Table, Target, TargetIndex);

    /// <summary>The rounded menu surface carrying search, rows and footer.</summary>
    public Border MenuSurface => PART_MenuSurface;

    /// <summary>The live filter TextBox at the top of the menu.</summary>
    public TextBox SearchBox => PART_SearchBox;

    /// <summary>The scrollable container hosting action rows.</summary>
    public ScrollViewer RowsScrollViewer => PART_Scroll;

    /// <summary>The action row container.</summary>
    public StackPanel RowsPanel => PART_Rows;

    public Border Footer => PART_Footer;

    public TextBlock CountText => PART_CountText;

    public string FooterText => PART_CountText.Text ?? string.Empty;

    /// <summary>Raised after an enabled action mutated the table successfully.</summary>
    public event EventHandler? ActionApplied;

    /// <summary>Raised when Escape or another dismiss affordance requests closing.</summary>
    public event EventHandler? DismissRequested;

    /// <summary>True when <see cref="Open"/> has bound a table target.</summary>
    public bool IsBound => Editor is not null && Table is not null;

    /// <summary>
    /// Binds the menu to a row, column or table action target with an empty search query and
    /// rebuilds every row, enabled state and footer against the current editor state.
    /// </summary>
    public void Open(
        EditorViewModel editor,
        TableBlockViewModel table,
        TableActionTarget target,
        int index)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(table);
        Editor = editor;
        Table = table;
        Target = target;
        TargetIndex = index;
        _suppressRebuild = true;
        try
        {
            PART_SearchBox.Text = string.Empty;
        }
        finally
        {
            _suppressRebuild = false;
        }

        _selectedIndex = -1;
        RebuildRows(resetSelection: true);
    }

    /// <summary>Binds the menu to a single table cell target with an empty search query.</summary>
    public void Open(
        EditorViewModel editor,
        TableBlockViewModel table,
        TableCellBlockViewModel cell)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(cell);
        Open(editor, table, TableActionTarget.Cell, TableActionCatalog.CellIndex(table, cell));
    }

    /// <summary>Rebuilds rows and footer for the current table state, keeping the query.</summary>
    public void Refresh()
    {
        RebuildRows(resetSelection: false);
    }

    /// <summary>Unbinds the target and clears rows, search text and footer.</summary>
    public void Close()
    {
        Editor = null;
        Table = null;
        TargetIndex = 0;
        _suppressRebuild = true;
        try
        {
            PART_SearchBox.Text = string.Empty;
        }
        finally
        {
            _suppressRebuild = false;
        }

        _selectedIndex = -1;
        RebuildRows(resetSelection: true);
    }

    /// <summary>Moves focus into the search field so typing immediately filters rows.</summary>
    public bool FocusSearch()
    {
        var focused = PART_SearchBox.Focus();
        Dispatcher.UIThread.Post(
            () =>
            {
                if (this.IsAttachedToVisualTree() && IsBound && !PART_SearchBox.IsFocused)
                {
                    PART_SearchBox.Focus();
                }
            },
            DispatcherPriority.Input);
        return focused;
    }

    /// <summary>
    /// Returns the currently visible row controls in display order (including a disabled
    /// "No results" row when a search matches nothing), matching UI automation names.
    /// </summary>
    public IReadOnlyList<Control> VisibleRowControls()
    {
        var controls = new List<Control>(_rows.Count);
        foreach (var row in _rows)
        {
            controls.Add(row.Control);
        }

        return controls;
    }

    private void OnSearchBoxPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TextBox.TextProperty && !_suppressRebuild)
        {
            RebuildRows(resetSelection: true);
        }
    }

    private void RebuildRows(bool resetSelection)
    {
        _rows.Clear();
        PART_Rows.Children.Clear();
        if (resetSelection)
        {
            _selectedIndex = -1;
        }

        var editor = Editor;
        var table = Table;
        PART_CountText.Text = TableActionCatalog.FormatFooter(table, Target, TargetIndex);
        if (editor is null || table is null)
        {
            return;
        }

        var query = PART_SearchBox.Text;
        var actions = TableActionCatalog.CreateActions(Target)
            .Where(entry => TableActionCatalog.Matches(entry, query))
            .ToList();
        if (actions.Count == 0)
        {
            PART_Rows.Children.Add(CreateNoResultsRow());
            return;
        }

        foreach (var entry in actions)
        {
            var enabled = TableActionCatalog.CanExecute(editor, table, Target, TargetIndex, entry);
            var control = entry.IsToggle
                ? CreateToggleRow(entry, editor, table, enabled)
                : CreateActionRow(entry, enabled);
            PART_Rows.Children.Add(control);
            _rows.Add(new RowRecord
            {
                Entry = entry,
                Control = control,
                IsEnabled = enabled,
                Toggle = control as ToggleButton,
            });
        }

        if (_selectedIndex >= _rows.Count)
        {
            _selectedIndex = -1;
        }

        UpdateSelectionClasses();
    }

    private Control CreateActionRow(TableActionEntry entry, bool enabled)
    {
        var button = new Button
        {
            Classes = { "table-action-row" },
            Content = CreateRowContent(entry, isToggle: false),
            Focusable = false,
            IsEnabled = enabled,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Tag = entry,
        };
        if (entry.IsDestructive)
        {
            button.Classes.Add("destructive");
        }

        AutomationProperties.SetName(button, entry.Label);
        button.Click += OnActionRowClick;
        return button;
    }

    private Control CreateToggleRow(
        TableActionEntry entry,
        EditorViewModel editor,
        TableBlockViewModel table,
        bool enabled)
    {
        var isChecked = TableActionCatalog.GetToggleChecked(editor, table, Target, TargetIndex, entry);
        var iconKey = TableActionCatalog.GetToggleIconKey(entry, isChecked);
        var helpText = TableActionCatalog.GetToggleHelpText(Target, entry, isChecked);
        var toggle = new ToggleButton
        {
            Classes = { "table-action-row", "table-action-toggle-row" },
            Content = CreateRowContent(entry, isToggle: true, iconKey: iconKey),
            Focusable = false,
            IsEnabled = enabled,
            IsChecked = isChecked,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Tag = entry,
        };
        AutomationProperties.SetName(toggle, entry.Label);
        AutomationProperties.SetHelpText(toggle, helpText);
        ToolTip.SetTip(toggle, helpText);
        toggle.IsCheckedChanged += OnHeaderToggleChanged;
        return toggle;
    }

    private Control CreateRowContent(TableActionEntry entry, bool isToggle, string? iconKey = null)
    {
        var grid = new Grid
        {
            Classes = { "table-action-row-grid" },
        };
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

        var icon = new Icon
        {
            Classes = { "table-action-row-icon" },
            IconKey = iconKey ?? entry.IconKey,
        };
        Grid.SetColumn(icon, 0);
        grid.Children.Add(icon);

        var label = new TextBlock
        {
            Classes = { "table-action-row-label" },
            Text = entry.Label,
        };
        Grid.SetColumn(label, 1);
        grid.Children.Add(label);

        if (isToggle)
        {
            var track = new Border
            {
                Classes = { "table-switch-track" },
                Child = new Border
                {
                    Classes = { "table-switch-thumb" },
                },
            };
            Grid.SetColumn(track, 2);
            grid.Children.Add(track);
        }
        else if (!string.IsNullOrEmpty(entry.Shortcut))
        {
            var shortcut = new TextBlock
            {
                Classes = { "table-action-row-shortcut" },
                Text = entry.Shortcut,
            };
            Grid.SetColumn(shortcut, 2);
            grid.Children.Add(shortcut);
        }

        return grid;
    }

    private Control CreateNoResultsRow()
    {
        var button = new Button
        {
            Classes = { "table-action-row", "no-results" },
            Content = new TextBlock
            {
                Classes = { "table-action-no-results-label" },
                Text = "No results",
            },
            IsEnabled = false,
            Focusable = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
        };
        AutomationProperties.SetName(button, "No results");
        return button;
    }

    private void OnActionRowClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not Button { Tag: TableActionEntry entry } button || !button.IsEnabled)
        {
            return;
        }

        ExecuteEntry(entry, button, isToggle: false);
    }

    private void OnHeaderToggleChanged(object? sender, RoutedEventArgs e)
    {
        if (_suppressToggle || sender is not ToggleButton toggle || toggle.Tag is not TableActionEntry entry)
        {
            return;
        }

        _suppressToggle = true;
        try
        {
            var executed = ExecuteEntry(entry, toggle, isToggle: true);
            if (!executed)
            {
                toggle.IsChecked = TableActionCatalog.GetToggleChecked(
                    Editor,
                    Table,
                    Target,
                    TargetIndex,
                    entry);
            }
        }
        finally
        {
            _suppressToggle = false;
        }
    }

    private bool ExecuteEntry(TableActionEntry entry, Control control, bool isToggle)
    {
        var editor = Editor;
        var table = Table;
        if (editor is null || table is null)
        {
            return false;
        }

        var executed = TableActionCatalog.Execute(editor, table, Target, TargetIndex, entry);
        if (!executed)
        {
            return false;
        }

        if (entry.IsToggle)
        {
            var selectedEntry = entry;
            Refresh();
            SelectEntry(selectedEntry);
            if (this.IsAttachedToVisualTree())
            {
                Dispatcher.UIThread.Post(
                    () =>
                    {
                        if (this.IsAttachedToVisualTree() && IsBound && !PART_SearchBox.IsFocused)
                        {
                            PART_SearchBox.Focus();
                        }
                    },
                    DispatcherPriority.Input);
            }

            return true;
        }

        ActionApplied?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DismissRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (e.Key == Key.Down)
        {
            MoveSelection(1);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Up)
        {
            MoveSelection(-1);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            if (SelectedRow() is { } selected)
            {
                ExecuteEntry(selected.Entry, selected.Control, selected.Entry.IsToggle);
            }

            e.Handled = true;
            return;
        }

        if (e.Key == Key.D &&
            (e.KeyModifiers & KeyModifiers.Control) != 0 &&
            Target is TableActionTarget.Row or TableActionTarget.Column)
        {
            var duplicate = _rows.FirstOrDefault(row =>
                row.Entry.Kind == TableActionKind.Duplicate && row.IsEnabled);
            if (duplicate is not null)
            {
                e.Handled = true;
                ExecuteEntry(duplicate.Entry, duplicate.Control, isToggle: false);
            }
        }
    }

    private RowRecord? SelectedRow()
    {
        if (_selectedIndex >= 0 && _selectedIndex < _rows.Count && _rows[_selectedIndex].IsEnabled)
        {
            return _rows[_selectedIndex];
        }

        return null;
    }

    private void SelectEntry(TableActionEntry entry)
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            if (ReferenceEquals(_rows[i].Entry, entry) ||
                string.Equals(_rows[i].Entry.Key, entry.Key, StringComparison.Ordinal))
            {
                _selectedIndex = i;
                break;
            }
        }

        UpdateSelectionClasses();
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
        var control = _rows[_selectedIndex].Control;
        if (control.IsAttachedToVisualTree())
        {
            control.BringIntoView();
        }
    }

    private void UpdateSelectionClasses()
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            var control = _rows[i].Control;
            var selected = i == _selectedIndex;
            control.Classes.Set("selected", selected);
        }
    }
}
