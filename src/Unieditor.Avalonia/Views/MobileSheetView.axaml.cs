using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Toolbar;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Reusable full-screen mobile sheet: a centered title header with a right-aligned Cancel
/// text button (or Close icon for action sheets), a scrollable list of grouped rows built from
/// <see cref="MobileSheetItem"/> projections and an optional muted footer. Rows are ordinary
/// non-focusable buttons so opening and using a sheet never steals focus or the soft keyboard
/// from the editor surface behind it.
/// </summary>
public partial class MobileSheetView : UserControl
{
    private const double TrailingGap = 8d;

    public MobileSheetView()
    {
        InitializeComponent();
    }

    public string Title
    {
        get => PART_Title.Text ?? string.Empty;
        private set => PART_Title.Text = value;
    }

    public TextBlock TitleBlock => PART_Title;

    public Button CancelButton => PART_CancelButton;

    public Button CloseButton => PART_CloseButton;

    public Border Surface => PART_Surface;

    public FlexPanel RowsPanel => PART_Rows;

    public ScrollViewer RowsScrollViewer => PART_ScrollViewer;

    public Border Footer => PART_Footer;

    public TextBlock FooterTextBlock => PART_FooterText;

    public string FooterText => PART_FooterText.Text ?? string.Empty;

    /// <summary>Raised when an enabled row is chosen by touch or pointer.</summary>
    public event EventHandler<MobileSheetItem>? ItemChosen;

    /// <summary>Raised when Cancel or Close requests dismissing the sheet.</summary>
    public event EventHandler? DismissRequested;

    /// <summary>
    /// Opens the sheet with <paramref name="title"/>, projects <paramref name="items"/> into
    /// grouped rows and updates the header affordance and optional footer.
    /// </summary>
    public void Open(
        string title,
        IReadOnlyList<MobileSheetItem> items,
        bool showCancelButton,
        string? footerText = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(items);
        Title = title;
        PART_CancelButton.IsVisible = showCancelButton;
        PART_CloseButton.IsVisible = !showCancelButton;
        var hasFooter = !string.IsNullOrEmpty(footerText);
        PART_Footer.IsVisible = hasFooter;
        PART_FooterText.Text = hasFooter ? footerText : string.Empty;
        RebuildRows(items);
    }

    private void RebuildRows(IReadOnlyList<MobileSheetItem> items)
    {
        PART_Rows.Children.Clear();
        string? currentGroup = null;
        var sawGroup = false;
        var addedGroupGap = false;
        foreach (var item in items)
        {
            var group = item.Group ?? string.Empty;
            if (group.Length > 0)
            {
                if (!string.Equals(currentGroup, group, StringComparison.Ordinal))
                {
                    PART_Rows.Children.Add(CreateSectionHeader(group));
                    currentGroup = group;
                    sawGroup = true;
                    addedGroupGap = false;
                }
            }
            else if (sawGroup && !addedGroupGap)
            {
                PART_Rows.Children.Add(new Border { Classes = { "mobile-sheet-group-gap" } });
                addedGroupGap = true;
                currentGroup = string.Empty;
            }

            PART_Rows.Children.Add(CreateRow(item));
        }
    }

    private static TextBlock CreateSectionHeader(string text)
    {
        return new TextBlock
        {
            Classes = { "mobile-sheet-section-header" },
            Text = text,
        };
    }

    private Button CreateRow(MobileSheetItem item)
    {
        var grid = new Grid
        {
            Classes = { "mobile-sheet-row-grid" },
        };
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

        var icon = new Icon
        {
            Classes = { "mobile-sheet-row-icon" },
            IconKey = item.IconKey,
        };
        Grid.SetColumn(icon, 0);
        grid.Children.Add(icon);

        var label = new TextBlock
        {
            Classes = { "mobile-sheet-label" },
            Text = item.Title,
        };
        Grid.SetColumn(label, 1);
        grid.Children.Add(label);

        var trailing = CreateTrailing(item);
        if (trailing.Children.Count > 0)
        {
            Grid.SetColumn(trailing, 2);
            grid.Children.Add(trailing);
        }

        var row = new Button
        {
            Classes = { "mobile-sheet-row" },
            Content = grid,
            Tag = item,
            Focusable = false,
            IsEnabled = item.IsEnabled,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        if (item.IsDestructive)
        {
            row.Classes.Add("destructive");
        }

        if (item.IsActive)
        {
            row.Classes.Add("active");
        }

        AutomationProperties.SetName(row, item.Title);
        AutomationProperties.SetAutomationId(row, "mobile-sheet-" + item.Key);
        row.Click += OnRowClick;
        return row;
    }

    private static FlexPanel CreateTrailing(MobileSheetItem item)
    {
        var trailing = new FlexPanel
        {
            Direction = FlexDirection.Row,
            Wrap = FlexWrap.NoWrap,
            AlignItems = FlexAlignItems.Center,
            ColumnSpacing = TrailingGap,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        if (!string.IsNullOrEmpty(item.ShortcutHint))
        {
            trailing.Children.Add(new TextBlock
            {
                Classes = { "mobile-sheet-shortcut" },
                Text = item.ShortcutHint,
            });
        }

        if (item.IsActive)
        {
            trailing.Children.Add(new Icon
            {
                Classes = { "mobile-sheet-check" },
                IconKey = "check",
            });
        }
        else if (item.ShowChevron)
        {
            trailing.Children.Add(new Icon
            {
                Classes = { "mobile-sheet-chevron" },
                IconKey = "chevron-right",
            });
        }

        return trailing;
    }

    private void OnRowClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not Button { Tag: MobileSheetItem item } row || !row.IsEnabled)
        {
            return;
        }

        ItemChosen?.Invoke(this, item);
    }

    private void OnDismissClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        DismissRequested?.Invoke(this, EventArgs.Empty);
    }
}
