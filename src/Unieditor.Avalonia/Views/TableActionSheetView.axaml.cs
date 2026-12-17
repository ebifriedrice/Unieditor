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
/// Touch bottom sheet for table actions: a dimmed backdrop over the window and a rounded dark
/// theme-aware card anchored to the bottom with a grabber, centered "Actions" title and
/// grouped full-width touch rows with Lucide icons. Tapping a row executes the guarded table
/// command (insert, duplicate, clear contents, delete, header switches) and stays one undo
/// step; mutating row actions raise <see cref="ActionApplied"/> so the host closes the sheet
/// and restores editor focus, while header switches refresh in place with accessible toggle
/// semantics. Backdrop taps and Escape raise <see cref="DismissRequested"/>.
/// </summary>
public partial class TableActionSheetView : UserControl
{
    private sealed class RowRecord
    {
        public required TableActionEntry Entry { get; init; }

        public required Control Control { get; init; }

        public required bool IsEnabled { get; init; }
    }

    private readonly List<RowRecord> _rows = new();
    private bool _suppressToggle;

    public TableActionSheetView()
    {
        InitializeComponent();
    }

    public EditorViewModel? Editor { get; private set; }

    public TableBlockViewModel? Table { get; private set; }

    public TableActionTarget Target { get; private set; } = TableActionTarget.Row;

    public int TargetIndex { get; private set; }

    /// <summary>Resolved cell when <see cref="Target"/> is <see cref="TableActionTarget.Cell"/>.</summary>
    public TableCellBlockViewModel? TargetCell =>
        TableActionCatalog.GetCellTarget(Table, Target, TargetIndex);

    /// <summary>Full-window dimmed backdrop behind the sheet.</summary>
    public Border Backdrop => PART_Backdrop;

    /// <summary>The rounded bottom sheet card.</summary>
    public Border Sheet => PART_Sheet;

    public TextBlock TitleBlock => PART_Title;

    public string Title => PART_Title.Text ?? string.Empty;

    public ScrollViewer RowsScrollViewer => PART_Scroll;

    public StackPanel RowsPanel => PART_Rows;

    public Border Footer => PART_Footer;

    public string FooterText => PART_FooterText.Text ?? string.Empty;

    public IReadOnlyList<Control> RowControls => _rows.Select(row => row.Control).ToList();

    /// <summary>Raised after an enabled mutating action changed the table.</summary>
    public event EventHandler? ActionApplied;

    /// <summary>Raised when the backdrop or a dismiss request closes the sheet.</summary>
    public event EventHandler? DismissRequested;

    public bool IsBound => Editor is not null && Table is not null;

    /// <summary>Binds the sheet to a row, column or table action target and rebuilds rows.</summary>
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
        PART_Title.Text = target == TableActionTarget.Table ? "Table actions" : "Actions";
        RebuildRows();
    }

    /// <summary>Binds the sheet to a single table cell target and rebuilds rows.</summary>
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

    /// <summary>Rebuilds rows for the current table state while keeping the sheet open.</summary>
    public void Refresh()
    {
        RebuildRows();
    }

    /// <summary>Unbinds the target and clears built rows.</summary>
    public void Close()
    {
        Editor = null;
        Table = null;
        TargetIndex = 0;
        PART_Rows.Children.Clear();
        _rows.Clear();
    }

    private void RebuildRows()
    {
        PART_Rows.Children.Clear();
        _rows.Clear();
        var editor = Editor;
        var table = Table;
        if (editor is null || table is null)
        {
            return;
        }

        var actions = TableActionCatalog.CreateActions(Target);
        for (var i = 0; i < actions.Count; i++)
        {
            var entry = actions[i];
            if (i > 0 && ShouldSeparate(actions[i - 1], entry))
            {
                PART_Rows.Children.Add(new Border
                {
                    Classes = { "table-sheet-divider" },
                });
            }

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
            });

        }
    }

    private static bool ShouldSeparate(TableActionEntry previous, TableActionEntry next)
    {
        return previous.IsToggle != next.IsToggle || next.IsDestructive;
    }

    private Control CreateActionRow(TableActionEntry entry, bool enabled)
    {
        var button = new Button
        {
            Classes = { "table-sheet-row" },
            Content = CreateRowContent(entry, isToggle: false, isChecked: false),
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
            Classes = { "table-sheet-row", "table-toggle-row" },
            Content = CreateRowContent(entry, isToggle: true, isChecked: isChecked, iconKey: iconKey),
            Focusable = false,
            IsEnabled = enabled,
            IsChecked = isChecked,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Tag = entry,
        };
        if (isChecked)
        {
            toggle.Classes.Add("on");
        }

        AutomationProperties.SetName(toggle, entry.Label);
        AutomationProperties.SetHelpText(toggle, helpText);
        ToolTip.SetTip(toggle, helpText);
        toggle.IsCheckedChanged += OnHeaderToggleChanged;
        return toggle;
    }

    private Control CreateRowContent(
        TableActionEntry entry,
        bool isToggle,
        bool isChecked,
        string? iconKey = null)
    {
        var grid = new Grid
        {
            Classes = { "table-sheet-row-grid" },
        };
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

        var icon = new Icon
        {
            Classes = { "table-sheet-row-icon" },
            IconKey = iconKey ?? entry.IconKey,
        };
        Grid.SetColumn(icon, 0);
        grid.Children.Add(icon);

        var label = new TextBlock
        {
            Classes = { "table-sheet-row-label" },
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
            if (isChecked)
            {
                track.Classes.Add("on");
            }

            Grid.SetColumn(track, 2);
            grid.Children.Add(track);
        }

        return grid;
    }

    private void OnActionRowClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not Button { Tag: TableActionEntry entry } button || !button.IsEnabled)
        {
            return;
        }

        var editor = Editor;
        var table = Table;
        if (editor is null || table is null)
        {
            return;
        }

        if (TableActionCatalog.Execute(editor, table, Target, TargetIndex, entry))
        {
            ActionApplied?.Invoke(this, EventArgs.Empty);
        }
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
            var editor = Editor;
            var table = Table;
            if (editor is null || table is null)
            {
                return;
            }

            var executed = TableActionCatalog.Execute(editor, table, Target, TargetIndex, entry);
            if (executed)
            {
                Dispatcher.UIThread.Post(
                    () =>
                    {
                        if (this.IsAttachedToVisualTree() && IsBound)
                        {
                            Refresh();
                        }
                    },
                    DispatcherPriority.Input);
            }
            else
            {
                toggle.IsChecked = TableActionCatalog.GetToggleChecked(
                    editor,
                    table,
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

    private void OnBackdropPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        DismissRequested?.Invoke(this, EventArgs.Empty);
    }
}
