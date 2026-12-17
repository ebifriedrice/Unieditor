using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class TwelveColumnGridTests
{
    private static void Pump(Window window)
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static (Window Window, TwelveColumnGrid Grid) ShowGrid(
        double width = 1200,
        double height = 400,
        ResourceDictionary? overrides = null)
    {
        var grid = new TwelveColumnGrid
        {
            RowDefinitions = new RowDefinitions("Auto"),
        };
        var window = new Window
        {
            Width = width,
            Height = height,
            Content = grid,
        };
        TestThemeSupport.ApplyTheme(window, overrides);
        window.Show();
        Pump(window);
        return (window, grid);
    }

    private static double ColumnWidth(TwelveColumnGrid grid, double gap)
    {
        return (grid.Bounds.Width - (TwelveColumnGrid.ColumnCount - 1) * gap) / TwelveColumnGrid.ColumnCount;
    }

    private static void AssertClose(double expected, double actual)
    {
        Assert.InRange(Math.Abs(expected - actual), 0d, 2d);
    }

    [AvaloniaFact]
    public void ConstructorCreatesTwelveEqualStarColumnsAndThemeGap()
    {
        var (window, grid) = ShowGrid();
        try
        {
            Assert.Equal(TwelveColumnGrid.ColumnCount, grid.ColumnDefinitions.Count);
            Assert.All(
                grid.ColumnDefinitions,
                definition =>
                {
                    Assert.Equal(GridUnitType.Star, definition.Width.GridUnitType);
                    Assert.Equal(1d, definition.Width.Value);
                });
            Assert.Equal(16d, grid.ColumnSpacing);
            Assert.Equal(16d, grid.RowSpacing);
            Assert.Contains("layout-wide", grid.Classes);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ResponsiveSpansAndOffsetsFollowBreakpointClassesAndWidths()
    {
        var (window, grid) = ShowGrid(width: 1200);
        try
        {
            var primary = new Border { Height = 20 };
            TwelveColumnGrid.SetSpan(primary, 6);
            TwelveColumnGrid.SetOffset(primary, 0);
            TwelveColumnGrid.SetSpanCompact(primary, 4);
            TwelveColumnGrid.SetOffsetCompact(primary, 2);
            TwelveColumnGrid.SetSpanNarrow(primary, 12);
            TwelveColumnGrid.SetOffsetNarrow(primary, 0);

            var secondary = new Border { Height = 20 };
            TwelveColumnGrid.SetSpan(secondary, 4);
            TwelveColumnGrid.SetOffset(secondary, 8);
            TwelveColumnGrid.SetSpanCompact(secondary, 4);
            TwelveColumnGrid.SetOffsetCompact(secondary, 6);
            TwelveColumnGrid.SetSpanNarrow(secondary, 5);
            TwelveColumnGrid.SetOffsetNarrow(secondary, 4);

            var fallback = new Border { Height = 20 };
            TwelveColumnGrid.SetSpan(fallback, 2);
            TwelveColumnGrid.SetOffset(fallback, 1);
            TwelveColumnGrid.SetSpanCompact(fallback, 5);
            TwelveColumnGrid.SetOffsetCompact(fallback, 3);

            grid.Children.Add(primary);
            grid.Children.Add(secondary);
            grid.Children.Add(fallback);
            Pump(window);

            Assert.Equal(TwelveColumnBreakpoint.Wide, grid.Breakpoint);
            Assert.Contains("layout-wide", grid.Classes);
            Assert.DoesNotContain("layout-compact", grid.Classes);
            Assert.Equal(6, Grid.GetColumnSpan(primary));
            Assert.Equal(0, Grid.GetColumn(primary));
            Assert.Equal(4, Grid.GetColumnSpan(secondary));
            Assert.Equal(8, Grid.GetColumn(secondary));
            Assert.Equal(2, Grid.GetColumnSpan(fallback));
            Assert.Equal(1, Grid.GetColumn(fallback));

            var gap = grid.ColumnSpacing;
            var column = ColumnWidth(grid, gap);
            AssertClose(column * 6 + gap * 5, primary.Bounds.Width);
            AssertClose(0d, primary.Bounds.X);
            AssertClose((column + gap) * 8, secondary.Bounds.X);
            AssertClose(column * 4 + gap * 3, secondary.Bounds.Width);

            window.Width = 800;
            Pump(window);

            Assert.Equal(TwelveColumnBreakpoint.Compact, grid.Breakpoint);
            Assert.Contains("layout-compact", grid.Classes);
            Assert.DoesNotContain("layout-wide", grid.Classes);
            Assert.Equal(4, Grid.GetColumnSpan(primary));
            Assert.Equal(2, Grid.GetColumn(primary));
            Assert.Equal(4, Grid.GetColumnSpan(secondary));
            Assert.Equal(6, Grid.GetColumn(secondary));
            Assert.Equal(5, Grid.GetColumnSpan(fallback));
            Assert.Equal(3, Grid.GetColumn(fallback));

            gap = grid.ColumnSpacing;
            column = ColumnWidth(grid, gap);
            AssertClose((column + gap) * 2, primary.Bounds.X);
            AssertClose(column * 4 + gap * 3, primary.Bounds.Width);
            AssertClose((column + gap) * 6, secondary.Bounds.X);

            window.Width = 480;
            Pump(window);

            Assert.Equal(TwelveColumnBreakpoint.Narrow, grid.Breakpoint);
            Assert.Contains("layout-narrow", grid.Classes);
            Assert.DoesNotContain("layout-compact", grid.Classes);
            Assert.Equal(12, Grid.GetColumnSpan(primary));
            Assert.Equal(0, Grid.GetColumn(primary));
            Assert.Equal(5, Grid.GetColumnSpan(secondary));
            Assert.Equal(4, Grid.GetColumn(secondary));
            Assert.Equal(5, Grid.GetColumnSpan(fallback));
            Assert.Equal(3, Grid.GetColumn(fallback));

            gap = grid.ColumnSpacing;
            column = ColumnWidth(grid, gap);
            AssertClose(grid.Bounds.Width, primary.Bounds.Width);
            AssertClose((column + gap) * 4, secondary.Bounds.X);
            AssertClose(column * 5 + gap * 4, secondary.Bounds.Width);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SpansAndOffsetsClampInsideTwelveColumns()
    {
        var (window, grid) = ShowGrid(width: 900);
        try
        {
            var overflowing = new Border { Height = 20 };
            TwelveColumnGrid.SetSpan(overflowing, 8);
            TwelveColumnGrid.SetOffset(overflowing, 8);
            var zero = new Border { Height = 20 };
            TwelveColumnGrid.SetSpan(zero, 0);
            var far = new Border { Height = 20 };
            TwelveColumnGrid.SetSpan(far, 3);
            TwelveColumnGrid.SetOffset(far, 40);

            grid.Children.Add(overflowing);
            grid.Children.Add(zero);
            grid.Children.Add(far);
            Pump(window);

            Assert.Equal(8, Grid.GetColumn(overflowing));
            Assert.Equal(4, Grid.GetColumnSpan(overflowing));
            Assert.Equal(1, Grid.GetColumnSpan(zero));
            Assert.Equal(11, Grid.GetColumn(far));
            Assert.Equal(1, Grid.GetColumnSpan(far));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TokenOverridesUpdateGapsBreakpointsAndAttachedSpansAtRuntime()
    {
        var initialOverrides = new ResourceDictionary
        {
            ["UnieditorGridGap"] = 24d,
            ["UnieditorGridWideBreakpoint"] = 1000d,
            ["UnieditorGridCompactBreakpoint"] = 700d,
        };
        var (window, grid) = ShowGrid(width: 900, overrides: initialOverrides);
        try
        {
            var child = new Border { Height = 20 };
            TwelveColumnGrid.SetSpan(child, 6);
            TwelveColumnGrid.SetSpanCompact(child, 4);
            TwelveColumnGrid.SetSpanNarrow(child, 12);
            grid.Children.Add(child);
            Pump(window);

            Assert.Equal(24d, grid.ColumnSpacing);
            Assert.Equal(24d, grid.RowSpacing);
            Assert.Equal(TwelveColumnBreakpoint.Compact, grid.Breakpoint);
            Assert.Contains("layout-compact", grid.Classes);
            Assert.Equal(4, Grid.GetColumnSpan(child));

            var column = ColumnWidth(grid, 24d);
            AssertClose(column * 4 + 24d * 3, child.Bounds.Width);

            window.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                ["UnieditorGridGap"] = 12d,
                ["UnieditorGridWideBreakpoint"] = 800d,
                ["UnieditorGridCompactBreakpoint"] = 500d,
            });
            Pump(window);

            Assert.Equal(12d, grid.ColumnSpacing);
            Assert.Equal(12d, grid.RowSpacing);
            Assert.Equal(TwelveColumnBreakpoint.Wide, grid.Breakpoint);
            Assert.Contains("layout-wide", grid.Classes);
            Assert.Equal(6, Grid.GetColumnSpan(child));
            column = ColumnWidth(grid, 12d);
            AssertClose(column * 6 + 12d * 5, child.Bounds.Width);

            TwelveColumnGrid.SetSpanCompact(child, 5);
            Pump(window);
            window.Width = 600;
            Pump(window);
            Assert.Contains("layout-compact", grid.Classes);
            Assert.Equal(5, Grid.GetColumnSpan(child));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void BuiltInFlexPanelLaysOutLeadingLaneItems()
    {
        var flex = new FlexPanel
        {
            Direction = FlexDirection.Row,
            AlignItems = FlexAlignItems.FlexStart,
            Wrap = FlexWrap.NoWrap,
            ColumnSpacing = 4d,
            Width = 100d,
            Height = 24d,
        };
        var first = new Border { Width = 24d, Height = 24d, Background = Brushes.Red };
        var second = new Border { Width = 24d, Height = 24d, Background = Brushes.Blue };
        var stretch = new Border { Height = 24d, Background = Brushes.Green };
        Flex.SetGrow(stretch, 1d);
        flex.Children.Add(first);
        flex.Children.Add(second);
        flex.Children.Add(stretch);

        var window = new Window
        {
            Width = 200,
            Height = 100,
            Content = new Border { Child = flex, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top },
        };
        TestThemeSupport.ApplyTheme(window);
        window.Show();
        try
        {
            Pump(window);
            Assert.Equal(24d, first.Bounds.Width, precision: 1);
            Assert.Equal(24d, second.Bounds.Width, precision: 1);
            Assert.Equal(0d, first.Bounds.X, precision: 1);
            Assert.Equal(28d, second.Bounds.X, precision: 1);
            Assert.Equal(56d, stretch.Bounds.X, precision: 1);
            Assert.Equal(44d, stretch.Bounds.Width, precision: 1);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void EditorSurfacePageShellUsesTwelveColumnGridWithFullSpanCells()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body"));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var window = TestThemeSupport.ShowEditor(editor, width: 1440, height: 700);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var grid = Assert.Single(
                surface.GetVisualDescendants().OfType<TwelveColumnGrid>(),
                candidate => candidate.Classes.Contains("page-layout"));
            Assert.Equal(12, grid.ColumnDefinitions.Count);
            var header = Assert.IsType<Unieditor.Avalonia.Views.PageHeaderView>(surface.PageHeader);
            var blocks = Assert.Single(
                surface.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_PageBlocks");
            Assert.Equal(12, Grid.GetColumnSpan(header));
            Assert.Equal(12, Grid.GetColumnSpan(blocks));
            Assert.Equal(720d, blocks.Bounds.Width, precision: 1);
            Assert.Equal(720d, surface.RootBlockList!.Bounds.Width, precision: 1);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
