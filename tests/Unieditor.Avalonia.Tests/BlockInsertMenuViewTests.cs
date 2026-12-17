using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class BlockInsertMenuViewTests
{
    private static Window ShowMenu(BlockInsertMenuView view, ResourceDictionary? overrides = null)
    {
        var window = new Window
        {
            Width = 480,
            Height = 700,
            RequestedThemeVariant = ThemeVariant.Light,
        };
        TestThemeSupport.ApplyTheme(window, overrides);
        window.Content = new Border
        {
            Padding = new Thickness(12),
            Child = view,
        };
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private static Border FindInsertSurface(BlockInsertMenuView view)
    {
        return view.GetVisualDescendants()
            .OfType<Border>()
            .Single(border => border.Classes.Contains("insert-menu"));
    }

    private static Border FindFooter(BlockInsertMenuView view)
    {
        return view.GetVisualDescendants()
            .OfType<Border>()
            .Single(border => border.Classes.Contains("overlay-footer"));
    }

    private static List<Button> ItemRows(BlockInsertMenuView view)
    {
        return view.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => button.Classes.Contains("menu-row") && !button.Classes.Contains("no-results"))
            .ToList();
    }

    private static List<Button> AllMenuRows(BlockInsertMenuView view)
    {
        return view.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => button.Classes.Contains("menu-row"))
            .ToList();
    }

    private static List<string> SectionHeaders(BlockInsertMenuView view)
    {
        return view.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(block => block.Classes.Contains("menu-section-header"))
            .Select(block => block.Text ?? string.Empty)
            .ToList();
    }

    private static Button RowNamed(BlockInsertMenuView view, string title)
    {
        return ItemRows(view).Single(row => AutomationProperties.GetName(row) == title);
    }

    private static Button FooterCloseButton(BlockInsertMenuView view)
    {
        return view.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => button.Classes.Contains("menu-footer-button"));
    }

    private static Color BrushColor(IBrush? brush)
    {
        return Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
    }

    [AvaloniaFact]
    public void UnfilteredMenuRendersGroupedItemsWithIconsTitlesDescriptionsAndFooter()
    {
        var menu = new BlockInsertMenuViewModel();
        var view = new BlockInsertMenuView { Menu = menu };
        var window = ShowMenu(view);
        try
        {
            Assert.Same(menu, view.DataContext);
            Assert.True(view.HasItems);
            var surface = FindInsertSurface(view);
            var footer = FindFooter(view);
            Assert.Equal(324d, surface.Bounds.Width, precision: 1);
            Assert.InRange(surface.Bounds.Height, 200d, 400.5d);
            Assert.Equal(new CornerRadius(10), surface.CornerRadius);
            Assert.NotNull(surface.Background);
            Assert.True(footer.Bounds.Height >= 42d);
            Assert.Equal(42d, footer.MinHeight);

            Assert.Equal(["Basic blocks", "Media & layout"], SectionHeaders(view));
            Assert.Equal(1d, view.RowsPanel.RowSpacing);
            var rows = ItemRows(view);
            Assert.Equal(menu.AllItems.Count, rows.Count);
            Assert.Equal(
                menu.AllItems.Select(item => item.Title),
                rows.Select(row => AutomationProperties.GetName(row)));
            Assert.Equal(
                menu.AllItems.Select(item => item.Title),
                rows.Select(row => row.Tag is BlockMenuItem item ? item.Title : null));
            Assert.All(rows, row =>
            {
                Assert.InRange(row.Bounds.Height, 32d, 44d);
                var iconTile = Assert.Single(
                    row.GetVisualDescendants().OfType<Border>(),
                    tile => tile.Classes.Contains("menu-icon-tile"));
                Assert.Equal(20d, iconTile.Width);
                Assert.Equal(20d, iconTile.Height);
                var icon = Assert.IsType<Icon>(Assert.Single(iconTile.GetVisualChildren()));
                var item = Assert.IsType<BlockMenuItem>(row.Tag);
                Assert.Equal(item.IconKey, icon.IconKey);
                Assert.Equal(20d, icon.Size);
                Assert.NotNull(icon.ResolvedGeometry);
                var label = Assert.Single(
                    row.GetVisualDescendants().OfType<TextBlock>(),
                    text => text.Classes.Contains("menu-label") && text.Text == item.Title);
                Assert.Equal(16.8d, label.LineHeight, precision: 1);
                var description = Assert.Single(
                    row.GetVisualDescendants().OfType<TextBlock>(),
                    text => text.Classes.Contains("menu-description") && text.Text == item.Description);
                Assert.Equal(14.4d, description.LineHeight, precision: 1);
                Assert.Equal(TextWrapping.NoWrap, description.TextWrapping);
            });

            var heading2 = RowNamed(view, "Heading 2");
            Assert.Equal("##", Assert.Single(
                heading2.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("menu-shortcut")).Text);
            Assert.Contains("selected", RowNamed(view, "Text").Classes);
            Assert.DoesNotContain("selected", heading2.Classes);

            var close = FooterCloseButton(view);
            Assert.Equal("Close menu", close.Content);
            Assert.Equal("Close menu", AutomationProperties.GetName(close));
            Assert.Contains(
                footer.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Text == "esc");

            var scrollViewer = Assert.Single(
                view.GetVisualDescendants().OfType<ScrollViewer>(),
                scroll => scroll.Classes.Contains("insert-menu-scroll"));
            Assert.True(scrollViewer.Extent.Height > scrollViewer.Viewport.Height);
            var footerTopBeforeScroll = footer.TranslatePoint(default, view)!.Value.Y;
            scrollViewer.Offset = new Vector(0, 80);
            window.UpdateLayout();
            var footerTopAfterScroll = footer.TranslatePoint(default, view)!.Value.Y;
            Assert.Equal(footerTopBeforeScroll, footerTopAfterScroll, precision: 1);
            Assert.True(footer.Bounds.Bottom <= surface.Bounds.Bottom + 0.5d);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void FilteringSwitchesToFilteredResultsAndUpdatesSelectedRow()
    {
        var menu = new BlockInsertMenuViewModel();
        var view = new BlockInsertMenuView { Menu = menu };
        var window = ShowMenu(view);
        try
        {
            var surface = FindInsertSurface(view);
            var unfilteredHeight = surface.Bounds.Height;

            menu.SetQuery("head");
            window.UpdateLayout();

            Assert.Equal(["Filtered results"], SectionHeaders(view));
            Assert.Equal(
                ["Heading 1", "Heading 2", "Heading 3"],
                ItemRows(view).Select(row => AutomationProperties.GetName(row)));
            Assert.Contains("selected", RowNamed(view, "Heading 1").Classes);
            Assert.DoesNotContain("selected", RowNamed(view, "Heading 2").Classes);
            Assert.True(surface.Bounds.Height < unfilteredHeight);

            var heading3Row = RowNamed(view, "Heading 3");
            var heading3Center = heading3Row.TranslatePoint(
                new Point(heading3Row.Bounds.Width / 2d, heading3Row.Bounds.Height / 2d),
                window);
            Assert.NotNull(heading3Center);
            window.MouseMove(heading3Center.Value, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.Equal(0, menu.SelectedIndex);
            Assert.Contains("selected", RowNamed(view, "Heading 1").Classes);
            Assert.DoesNotContain("selected", heading3Row.Classes);

            menu.MoveSelection(1);
            window.UpdateLayout();

            Assert.DoesNotContain("selected", RowNamed(view, "Heading 1").Classes);
            Assert.Contains("selected", RowNamed(view, "Heading 2").Classes);
            Assert.Equal(1, ItemRows(view).Count(row => row.Classes.Contains("selected")));

            menu.MoveSelection(1);
            window.UpdateLayout();
            Assert.Contains("selected", RowNamed(view, "Heading 3").Classes);

            menu.MoveSelection(1);
            window.UpdateLayout();
            Assert.Contains("selected", RowNamed(view, "Heading 1").Classes);

            menu.SetQuery("zzzz");
            window.UpdateLayout();

            Assert.False(menu.HasItems);
            Assert.False(view.HasItems);
            Assert.Equal(["Filtered results"], SectionHeaders(view));
            Assert.Empty(ItemRows(view));
            var noResults = Assert.Single(AllMenuRows(view));
            Assert.False(noResults.IsEnabled);
            Assert.Contains("no-results", noResults.Classes);
            Assert.Equal("No results", AutomationProperties.GetName(noResults));
            var noResultsText = Assert.Single(
                noResults.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Text == "No results");
            Assert.NotNull(noResultsText.Foreground);
            var footer = FindFooter(view);
            Assert.True(footer.IsVisible);
            Assert.True(footer.Bounds.Height >= 42d);

            menu.SetQuery(string.Empty);
            window.UpdateLayout();
            Assert.Equal(["Basic blocks", "Media & layout"], SectionHeaders(view));
            Assert.Equal(menu.AllItems.Count, ItemRows(view).Count);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ClickingRowsRaisesItemEventsAndFooterRaisesDismissRequested()
    {
        var menu = new BlockInsertMenuViewModel();
        var view = new BlockInsertMenuView { Menu = menu };
        var window = ShowMenu(view);
        try
        {
            BlockMenuItem? chosen = null;
            BlockMenuItem? invoked = null;
            var dismissCount = 0;
            view.ItemChosen += (_, item) => chosen = item;
            view.ItemInvoked += (_, item) => invoked = item;
            view.DismissRequested += (_, _) => dismissCount++;

            var row = RowNamed(view, "Heading 2");
            var center = row.TranslatePoint(
                new Point(row.Bounds.Width / 2d, row.Bounds.Height / 2d),
                window);
            Assert.NotNull(center);
            InputTestSupport.Click(window, center.Value);
            window.UpdateLayout();

            Assert.NotNull(chosen);
            Assert.Equal(menu.AllItems.Single(item => item.Title == "Heading 2"), chosen);
            Assert.Same(chosen, invoked);
            Assert.False(menu.Items.Count == 0);

            var close = FooterCloseButton(view);
            var closeCenter = close.TranslatePoint(
                new Point(close.Bounds.Width / 2d, close.Bounds.Height / 2d),
                window);
            Assert.NotNull(closeCenter);
            InputTestSupport.Click(window, closeCenter.Value);
            window.UpdateLayout();

            Assert.Equal(1, dismissCount);
            Assert.Same(chosen, invoked);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ViewWorksWithPlainDataContextAndClearsRowsWithoutMenu()
    {
        var menu = new BlockInsertMenuViewModel();
        var view = new BlockInsertMenuView { DataContext = menu };
        var window = ShowMenu(view);
        try
        {
            Assert.Null(view.Menu);
            Assert.Same(menu, view.DataContext);
            Assert.Equal(menu.AllItems.Count, ItemRows(view).Count);

            menu.SetQuery("todo");
            window.UpdateLayout();
            Assert.Equal(["To-do list"], ItemRows(view).Select(row => AutomationProperties.GetName(row)));

            view.DataContext = null;
            window.UpdateLayout();
            Assert.Empty(ItemRows(view));
            Assert.Empty(SectionHeaders(view));
            Assert.Empty(AllMenuRows(view));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ThemeAndMetricOverridesRestyleSurfaceRowsAndSelection()
    {
        var surfaceColor = Color.Parse("#FF102030");
        var selectedColor = Color.Parse("#FFEEAA00");
        var textColor = Color.Parse("#FF112233");
        var overrides = new ResourceDictionary
        {
            ["UnieditorOverlaySurfaceBrush"] = new SolidColorBrush(surfaceColor),
            ["UnieditorOverlaySelectedBrush"] = new SolidColorBrush(selectedColor),
            ["UnieditorOverlayTextBrush"] = new SolidColorBrush(textColor),
            ["UnieditorOverlayRowHeight"] = 40d,
            ["UnieditorOverlayMenuWidth"] = 300d,
            ["UnieditorOverlayMenuMaxHeight"] = 240d,
        };
        var menu = new BlockInsertMenuViewModel();
        var view = new BlockInsertMenuView { Menu = menu };
        var window = ShowMenu(view, overrides);
        try
        {
            var surface = FindInsertSurface(view);
            Assert.Equal(surfaceColor, BrushColor(surface.Background));
            Assert.Equal(300d, surface.Bounds.Width, precision: 1);
            Assert.True(surface.Bounds.Height <= 240.5d);
            var rows = ItemRows(view);
            Assert.Equal(40d, rows[0].Height);
            Assert.Equal(40d, rows[0].Bounds.Height, precision: 1);
            Assert.Equal(selectedColor, BrushColor(rows[0].Background));
            Assert.Equal(textColor, BrushColor(Assert.Single(
                rows[0].GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("menu-label")).Foreground));

            var footer = FindFooter(view);
            Assert.True(footer.Bounds.Bottom <= surface.Bounds.Bottom + 0.5d);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MenuViewRendersFrame()
    {
        var menu = new BlockInsertMenuViewModel();
        var view = new BlockInsertMenuView { Menu = menu };
        var window = ShowMenu(view);
        try
        {
            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            try
            {
                Assert.True(frame.PixelSize.Width > 0);
                Assert.True(frame.PixelSize.Height > 0);
            }
            finally
            {
                frame.Dispose();
            }
        }
        finally
        {
            window.Close();
        }
    }
}
