using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Menus;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Reusable projection of a <see cref="BlockInsertMenuViewModel"/>. Rows are built in code
/// from the catalog metadata so the same view can serve the slash menu, the plus gutter menu
/// and turn-into pickers: unfiltered menus group items under semantic headers, filtered menus
/// collapse to a single "Filtered results" header, and empty results keep the surface and
/// footer visible with a muted disabled row. The view never mutates the editor and contains no
/// focusable controls, so it can open above the editor without stealing keyboard focus; clicks
/// surface through <see cref="ItemChosen"/> and <see cref="DismissRequested"/>.
/// </summary>
public partial class BlockInsertMenuView : UserControl
{
    private readonly List<(BlockMenuItem Item, Button Row)> _itemRows = new();
    private BlockInsertMenuViewModel? _subscribedMenu;

    public static readonly StyledProperty<BlockInsertMenuViewModel?> MenuProperty =
        AvaloniaProperty.Register<BlockInsertMenuView, BlockInsertMenuViewModel?>(nameof(Menu));

    public BlockInsertMenuView()
    {
        InitializeComponent();
    }

    public BlockInsertMenuViewModel? Menu
    {
        get => GetValue(MenuProperty);
        set => SetValue(MenuProperty, value);
    }

    /// <summary>Raised when an enabled item row is invoked by the user.</summary>
    public event EventHandler<BlockMenuItem>? ItemChosen;

    /// <summary>
    /// Alias of <see cref="ItemChosen"/> using the event name reserved by the menu host API.
    /// Both events fire for the same click.
    /// </summary>
    public event EventHandler<BlockMenuItem>? ItemInvoked;

    /// <summary>Raised when the footer Close menu affordance is clicked.</summary>
    public event EventHandler? DismissRequested;

    /// <summary>The panel surface hosting rows and footer.</summary>
    public Border MenuSurface => PART_MenuSurface;

    /// <summary>The container holding all projected headers, item rows and the empty state.</summary>
    public FlexPanel RowsPanel => PART_Rows;

    public bool HasItems => EffectiveMenu?.HasItems ?? false;

    private BlockInsertMenuViewModel? EffectiveMenu => Menu ?? DataContext as BlockInsertMenuViewModel;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == MenuProperty)
        {
            var menu = change.GetNewValue<BlockInsertMenuViewModel?>();
            if (menu is not null)
            {
                if (!ReferenceEquals(DataContext, menu))
                {
                    DataContext = menu;
                }
            }
            else if (DataContext is BlockInsertMenuViewModel)
            {
                DataContext = null;
            }

            UpdateMenuBinding();
        }
        else if (change.Property == DataContextProperty)
        {
            UpdateMenuBinding();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateMenuBinding();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_subscribedMenu is not null)
        {
            _subscribedMenu.PropertyChanged -= OnMenuPropertyChanged;
            _subscribedMenu = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void UpdateMenuBinding()
    {
        var desired = EffectiveMenu;
        if (ReferenceEquals(_subscribedMenu, desired))
        {
            return;
        }

        if (_subscribedMenu is not null)
        {
            _subscribedMenu.PropertyChanged -= OnMenuPropertyChanged;
        }

        _subscribedMenu = desired;
        if (_subscribedMenu is not null)
        {
            _subscribedMenu.PropertyChanged += OnMenuPropertyChanged;
        }

        RebuildRows();
    }

    private void OnMenuPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BlockInsertMenuViewModel.Query) or nameof(BlockInsertMenuViewModel.Items))
        {
            RebuildRows();
        }
        else if (e.PropertyName is nameof(BlockInsertMenuViewModel.SelectedIndex) or nameof(BlockInsertMenuViewModel.SelectedItem))
        {
            UpdateSelectionVisuals(bringSelectedIntoView: true);
        }
    }

    private void RebuildRows()
    {
        _itemRows.Clear();
        PART_Rows.Children.Clear();

        var menu = EffectiveMenu;
        if (menu is null)
        {
            return;
        }

        var filtered = !string.IsNullOrWhiteSpace(menu.Query);
        if (filtered)
        {
            PART_Rows.Children.Add(CreateSectionHeader("Filtered results"));
        }

        if (!menu.HasItems)
        {
            PART_Rows.Children.Add(CreateNoResultsRow());
            return;
        }

        string? currentGroup = null;
        foreach (var item in menu.Items)
        {
            if (!filtered && !string.Equals(item.Group, currentGroup, StringComparison.Ordinal))
            {
                PART_Rows.Children.Add(CreateSectionHeader(item.Group));
                currentGroup = item.Group;
            }

            PART_Rows.Children.Add(CreateItemRow(item));
        }

        UpdateSelectionVisuals(bringSelectedIntoView: false);
    }

    private TextBlock CreateSectionHeader(string text)
    {
        return new TextBlock
        {
            Classes = { "menu-section-header" },
            Text = text,
        };
    }

    private Button CreateNoResultsRow()
    {
        var row = new Button
        {
            Classes = { "menu-row", "no-results" },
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

    private Button CreateItemRow(BlockMenuItem item)
    {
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
                IconKey = item.IconKey,
            },
        };
        Grid.SetColumn(iconTile, 0);
        grid.Children.Add(iconTile);

        var textStack = new FlexPanel
        {
            Classes = { "menu-row-text" },
            Direction = FlexDirection.Column,
            Wrap = FlexWrap.NoWrap,
            AlignItems = FlexAlignItems.Stretch,
            Children =
            {
                new TextBlock
                {
                    Classes = { "menu-label" },
                    Text = item.Title,
                },
                new TextBlock
                {
                    Classes = { "menu-description" },
                    Text = item.Description,
                },
            },
        };
        Grid.SetColumn(textStack, 1);
        grid.Children.Add(textStack);

        if (!string.IsNullOrEmpty(item.ShortcutHint))
        {
            var shortcut = new TextBlock
            {
                Classes = { "menu-shortcut" },
                Text = item.ShortcutHint,
            };
            Grid.SetColumn(shortcut, 2);
            grid.Children.Add(shortcut);
        }

        var row = new Button
        {
            Classes = { "menu-row" },
            Content = grid,
            Tag = item,
            Focusable = false,
            IsEnabled = item.IsAvailable,
        };
        AutomationProperties.SetName(row, item.Title);
        AutomationProperties.SetHelpText(row, item.Description);
        row.Click += OnRowClick;

        _itemRows.Add((item, row));
        return row;
    }

    private void UpdateSelectionVisuals(bool bringSelectedIntoView)
    {
        var selectedIndex = EffectiveMenu?.SelectedIndex ?? -1;
        for (var i = 0; i < _itemRows.Count; i++)
        {
            var row = _itemRows[i].Row;
            var isSelected = i == selectedIndex;
            if (isSelected)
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

        if (bringSelectedIntoView &&
            selectedIndex >= 0 &&
            selectedIndex < _itemRows.Count &&
            _itemRows[selectedIndex].Row.IsAttachedToVisualTree())
        {
            _itemRows[selectedIndex].Row.BringIntoView();
        }
    }

    private void OnRowClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not Button { Tag: BlockMenuItem item } || !item.IsAvailable)
        {
            return;
        }

        ItemChosen?.Invoke(this, item);
        ItemInvoked?.Invoke(this, item);
    }

    private void OnCloseButtonClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        DismissRequested?.Invoke(this, EventArgs.Empty);
    }
}
