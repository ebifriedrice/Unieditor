using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class BlockRowLayoutTests
{
    private static void Pump(Window window)
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static Rect ControlRectInView(UnieditorView view, Control control)
    {
        return BlockOverlayTestSupport.ControlRectInView(view, control);
    }

    private static Rect FirstLineRectInView(UnieditorView view, BlockViewModel block)
    {
        Assert.True(view.Surface.TryGetBlockFirstLineBounds(block, out var inSurface));
        var topLeft = view.Surface.TranslatePoint(inSurface.TopLeft, view);
        var bottomRight = view.Surface.TranslatePoint(inSurface.BottomRight, view);
        Assert.NotNull(topLeft);
        Assert.NotNull(bottomRight);
        return new Rect(
            Math.Min(topLeft.Value.X, bottomRight.Value.X),
            Math.Min(topLeft.Value.Y, bottomRight.Value.Y),
            Math.Abs(bottomRight.Value.X - topLeft.Value.X),
            Math.Abs(bottomRight.Value.Y - topLeft.Value.Y));
    }

    private static Node Paragraph(string text, params Node[] children)
    {
        return BlockTestSupport.TextBlock(BlockTypes.Paragraph, text, children: children);
    }

    [AvaloniaFact]
    public void BlockListViewWrapsEveryBlockInRowWithLeadingLaneBeforeContent()
    {
        var document = BlockTestSupport.Page(
            Paragraph("alpha"),
            Paragraph("bravo"),
            BlockTestSupport.TextBlock(BlockTypes.Divider, string.Empty));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, 920, 600);
        try
        {
            Pump(window);
            var surface = view.Surface;
            foreach (var block in editor.Blocks)
            {
                var row = Assert.IsType<BlockRow>(surface.FindBlockRow(block));
                var blockView = Assert.IsAssignableFrom<Control>(surface.FindBlockView(block));
                Assert.Same(blockView, row.BlockContent);
                Assert.Same(row, blockView.GetVisualParent());
                Assert.Contains("block-row", row.Classes);
                Assert.Contains("block-view", blockView.Classes);
                Assert.True(row.HasLane);
                Assert.True(row.EffectiveLaneWidth > 0d);

                var rowRect = ControlRectInView(view, row);
                var contentRect = ControlRectInView(view, blockView);
                var laneRect = ControlRectInView(view, row.Lane);
                Assert.Equal(laneRect.Left, rowRect.Left, precision: 1);
                Assert.Equal(contentRect.Left, laneRect.Right, precision: 1);
                Assert.Equal(row.EffectiveLaneWidth, laneRect.Width, precision: 1);
                Assert.Equal(row.EffectiveLaneWidth, rowRect.Width - contentRect.Width, precision: 1);
                Assert.Equal(contentRect.Left, rowRect.Left + row.EffectiveLaneWidth, precision: 1);
                Assert.Equal(720d, contentRect.Width, precision: 1);
                Assert.Same(row.Lane, surface.FindBlockRow(block)!.Lane);
            }

            var first = editor.Blocks[0];
            Assert.True(surface.TryGetBlockBounds(first, out var contentInSurface));
            Assert.True(surface.TryGetBlockLaneBounds(first, out var laneInSurface));
            var firstRow = Assert.IsType<BlockRow>(surface.FindBlockRow(first));
            Assert.Equal(firstRow.EffectiveLaneWidth, laneInSurface.Width, precision: 1);
            Assert.Equal(contentInSurface.Left, laneInSurface.Right, precision: 1);
            Assert.True(surface.TryGetBlockRowBounds(first, out var rowInSurface));
            Assert.Equal(0d, rowInSurface.Left - laneInSurface.Left, precision: 1);

            Assert.Equal(0d, Assert.IsType<BlockRow>(surface.FindBlockRow(first)!).Lane.Opacity, precision: 2);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NestedColumnsAndTableRowsOwnLanesOnlyWhenHandleEligible()
    {
        var nested = Paragraph(
            "parent",
            Paragraph("child"));
        var columnList = new Node(
            BlockTypes.ColumnList,
            children:
            [
                new Node(
                    BlockTypes.Column,
                    children: [Paragraph("left column")]),
                new Node(
                    BlockTypes.Column,
                    children: [Paragraph("right column")]),
            ]);
        var table = new Node(
            BlockTypes.Table,
            BlockTestSupport.Attrs(
                (AttributeKeys.ColsLen, 1),
                (AttributeKeys.RowsLen, 1),
                (AttributeKeys.HeaderRow, true)),
            children:
            [
                new Node(
                    BlockTypes.TableCell,
                    BlockTestSupport.Attrs(
                        (AttributeKeys.RowPosition, 0),
                        (AttributeKeys.ColPosition, 0)),
                    children: [Paragraph("cell")]),
            ]);
        var document = BlockTestSupport.Page(nested, columnList, table);
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, 1200, 900);
        try
        {
            Pump(window);
            var surface = view.Surface;
            var parent = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var child = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(parent.Children));
            var parentRow = Assert.IsType<BlockRow>(surface.FindBlockRow(parent));
            var childRow = Assert.IsType<BlockRow>(surface.FindBlockRow(child));
            var parentContent = ControlRectInView(view, Assert.IsAssignableFrom<Control>(surface.FindBlockView(parent)));
            var childContent = ControlRectInView(view, Assert.IsAssignableFrom<Control>(surface.FindBlockView(child)));
            var parentLane = ControlRectInView(view, parentRow.Lane);
            var childLane = ControlRectInView(view, childRow.Lane);
            Assert.True(childContent.Left > parentContent.Left + 10d);
            Assert.Equal(parentContent.Left, parentLane.Right, precision: 1);
            Assert.Equal(childContent.Left, childLane.Right, precision: 1);
            Assert.Equal(parentRow.EffectiveLaneWidth, parentLane.Width, precision: 1);
            Assert.Equal(childRow.EffectiveLaneWidth, childLane.Width, precision: 1);
            Assert.True(childLane.Left > parentLane.Left + 10d);

            var columnListBlock = Assert.IsType<ColumnListBlockViewModel>(editor.Blocks[1]);
            var columnListRow = Assert.IsType<BlockRow>(surface.FindBlockRow(columnListBlock));
            Assert.False(columnListRow.HasLane);
            Assert.False(columnListRow.Lane.IsVisible);
            var columnParagraphs = editor.EnumerateBlocks()
                .OfType<ParagraphBlockViewModel>()
                .Where(block => block.Content.Text is "left column" or "right column")
                .ToList();
            Assert.Equal(2, columnParagraphs.Count);
            foreach (var columnParagraph in columnParagraphs)
            {
                var row = Assert.IsType<BlockRow>(surface.FindBlockRow(columnParagraph));
                Assert.True(row.HasLane);
                var content = ControlRectInView(
                    view,
                    Assert.IsAssignableFrom<Control>(surface.FindBlockView(columnParagraph)));
                var lane = ControlRectInView(view, row.Lane);
                Assert.Equal(content.Left, lane.Right, precision: 1);
                Assert.Equal(row.EffectiveLaneWidth, lane.Width, precision: 1);
                Assert.Equal(content.Left - row.EffectiveLaneWidth, lane.Left, precision: 1);
                Assert.Equal(FirstLineRectInView(view, columnParagraph).Top, lane.Top, precision: 1);
            }

            var tableBlock = Assert.IsType<TableBlockViewModel>(editor.Blocks[2]);
            var tableRow = Assert.IsType<BlockRow>(surface.FindBlockRow(tableBlock));
            Assert.True(tableRow.HasLane);
            var tableContent = ControlRectInView(
                view,
                Assert.IsAssignableFrom<Control>(surface.FindBlockView(tableBlock)));
            Assert.Equal(tableContent.Left, ControlRectInView(view, tableRow.Lane).Right, precision: 1);
            var tableParagraphs = editor.EnumerateBlocks()
                .OfType<TextBlockViewModel>()
                .Where(block => block.Content.Text == "cell")
                .ToList();
            Assert.NotEmpty(tableParagraphs);
            foreach (var cellParagraph in tableParagraphs)
            {
                var row = Assert.IsType<BlockRow>(surface.FindBlockRow(cellParagraph));
                Assert.False(row.HasLane);
                Assert.False(row.Lane.IsVisible);
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LanesAlignToFirstLineAcrossTypesTableFullWidthScrollAndThemeOverride()
    {
        var table = new Node(
            BlockTypes.Table,
            BlockTestSupport.Attrs(
                (AttributeKeys.ColsLen, 1),
                (AttributeKeys.RowsLen, 1),
                (AttributeKeys.HeaderRow, true)),
            children:
            [
                new Node(
                    BlockTypes.TableCell,
                    BlockTestSupport.Attrs(
                        (AttributeKeys.RowPosition, 0),
                        (AttributeKeys.ColPosition, 0)),
                    children: [Paragraph("cell")]),
            ]);
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.Heading,
                "Heading two",
                BlockTestSupport.Attrs((AttributeKeys.Level, 2))),
            Paragraph("body paragraph"),
            BlockTestSupport.TextBlock(BlockTypes.BulletedList, "bullet or no bullet"),
            BlockTestSupport.TextBlock(BlockTypes.BulletedList, "bullet item"),
            BlockTestSupport.TextBlock(
                BlockTypes.TodoList,
                "todo item",
                BlockTestSupport.Attrs((AttributeKeys.Checked, false))),
            BlockTestSupport.TextBlock(BlockTypes.Quote, "quote line"),
            BlockTestSupport.TextBlock(BlockTypes.Callout, "callout line"),
            BlockTestSupport.TextBlock(
                BlockTypes.Code,
                "var answer = 42;",
                BlockTestSupport.Attrs((AttributeKeys.Language, "csharp"))),
            table,
            BlockTestSupport.NonTextBlock(BlockTypes.Divider),
            BlockTestSupport.NonTextBlock(BlockTypes.Image),
            BlockTestSupport.NonTextBlock(BlockTypes.File),
            Paragraph(string.Empty));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, 1440, 1800);
        try
        {
            Pump(window);
            var surface = view.Surface;
            foreach (var block in editor.Blocks)
            {
                var row = Assert.IsType<BlockRow>(surface.FindBlockRow(block));
                if (!row.HasLane)
                {
                    continue;
                }

                var blockRect = BlockOverlayTestSupport.BlockRectInView(view, block);
                var laneRect = ControlRectInView(view, row.Lane);
                Assert.Equal(blockRect.Left, laneRect.Right, precision: 1);
                Assert.Equal(row.EffectiveLaneWidth, laneRect.Width, precision: 1);

                var plusRect = ControlRectInView(view, row.PlusButton);
                var dragRect = ControlRectInView(view, row.DragHandle);
                double expectedTop;
                if (surface.TryGetBlockFirstLineBounds(block, out _))
                {
                    expectedTop = FirstLineRectInView(view, block).Top;
                }
                else
                {
                    expectedTop = blockRect.Top;
                }

                Assert.Equal(expectedTop, laneRect.Top, precision: 1);
                Assert.Equal(expectedTop, plusRect.Top, precision: 1);
                Assert.Equal(expectedTop, dragRect.Top, precision: 1);
                Assert.Equal(laneRect.Left, plusRect.Left, precision: 1);
                Assert.Equal(plusRect.Right, dragRect.Left, precision: 1);
                Assert.True(dragRect.Right <= laneRect.Right + 0.5d);
                Assert.Equal(24d, plusRect.Width, precision: 1);
                Assert.Equal(24d, dragRect.Width, precision: 1);
            }

            Assert.True(editor.SetFullWidth(true));
            Pump(window);
            var heading = editor.Blocks[0];
            var headingRow = Assert.IsType<BlockRow>(surface.FindBlockRow(heading));
            var headingRect = BlockOverlayTestSupport.BlockRectInView(view, heading);
            var headingLane = ControlRectInView(view, headingRow.Lane);
            Assert.Equal(96d, headingRect.Left, precision: 1);
            Assert.Equal(headingRow.EffectiveLaneWidth, headingLane.Width, precision: 1);
            Assert.Equal(headingRect.Left, headingLane.Right, precision: 1);
            Assert.True(headingLane.Left >= 0d);
            Assert.Equal(FirstLineRectInView(view, heading).Top, headingLane.Top, precision: 1);

            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            scrollViewer.Offset = new Vector(0, 160);
            Pump(window);
            var visible = editor.Blocks
                .Select(block => (Block: block, Row: surface.FindBlockRow(block)))
                .Where(pair => pair.Row is { HasLane: true } &&
                    surface.TryGetBlockBounds(pair.Block, out var bounds) &&
                    bounds.Top >= 0d)
                .Select(pair => pair)
                .First();
            Assert.NotNull(visible.Row);
            var scrolledLane = ControlRectInView(view, visible.Row!.Lane);
            Assert.Equal(FirstLineRectInView(view, visible.Block).Top, scrolledLane.Top, precision: 1);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }

        var overrideDoc = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.Heading,
                "Heading two",
                BlockTestSupport.Attrs((AttributeKeys.Level, 2))),
            Paragraph("body"));
        var overrideEditor = BlockTestSupport.EditorAt(overrideDoc, new NodePath(0), 0);
        var overrideView = new UnieditorView { Editor = overrideEditor };
        var overrides = new ResourceDictionary
        {
            ["UnieditorBlockRowControlsLaneWidth"] = 64d,
            ["UnieditorGutterButtonSize"] = 26d,
            ["UnieditorBlockRowControlsFirstLineOffset"] = 4d,
            ["UnieditorBlockRowControlsTrailingGap"] = 6d,
        };
        var overrideWindow = TestThemeSupport.ShowView(overrideView, 920, 500, overrides);
        try
        {
            Pump(overrideWindow);
            var heading = overrideEditor.Blocks[0];
            var row = Assert.IsType<BlockRow>(overrideView.Surface.FindBlockRow(heading));
            Assert.Equal(64d, row.EffectiveLaneWidth, precision: 1);
            var blockRect = BlockOverlayTestSupport.BlockRectInView(overrideView, heading);
            var laneRect = ControlRectInView(overrideView, row.Lane);
            var plusRect = ControlRectInView(overrideView, row.PlusButton);
            Assert.Equal(row.EffectiveLaneWidth, laneRect.Width, precision: 1);
            Assert.Equal(blockRect.Left, laneRect.Right, precision: 1);
            Assert.Equal(blockRect.Left - row.EffectiveLaneWidth, laneRect.Left, precision: 1);
            Assert.Equal(26d, plusRect.Width, precision: 1);
            Assert.Equal(26d, plusRect.Height, precision: 1);
            Assert.Equal(
                FirstLineRectInView(overrideView, heading).Top + 4d,
                laneRect.Top,
                precision: 1);
        }
        finally
        {
            overrideWindow.Close();
            overrideEditor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ResponsiveLaneCollapseFollowsWidthFullWidthAndRuntimeTokens()
    {
        var document = BlockTestSupport.Page(Paragraph("alpha"), Paragraph("bravo"));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, 920, 600);
        try
        {
            Pump(window);
            var page = Assert.Single(
                view.Surface.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_Page");
            var block = editor.Blocks[0];
            var row = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(block));
            var beforeContent = BlockOverlayTestSupport.BlockRectInView(view, block);
            Assert.True(row.HasLane);
            Assert.DoesNotContain("block-controls-collapsed", page.Classes);
            Assert.False(view.Surface.AreBlockControlLanesCollapsed);
            Assert.Equal(100d, beforeContent.Left, precision: 1);
            Assert.Equal(720d, beforeContent.Width, precision: 1);

            view.Width = 760d;
            Pump(window);
            Assert.Contains("block-controls-collapsed", page.Classes);
            Assert.True(view.Surface.AreBlockControlLanesCollapsed);
            Assert.True(row.IsLaneCollapsed);
            Assert.False(row.HasLane);
            Assert.False(row.Lane.IsVisible);
            var narrowContent = BlockOverlayTestSupport.BlockRectInView(view, block);
            Assert.Equal(720d, narrowContent.Width, precision: 1);
            Assert.Equal(20d, narrowContent.Left, precision: 1);

            view.Width = 920d;
            Pump(window);
            Assert.DoesNotContain("block-controls-collapsed", page.Classes);
            Assert.True(row.HasLane);

            window.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                ["UnieditorBlockRowControlsLaneWidth"] = 130d,
            });
            Pump(window);
            Assert.Contains("block-controls-collapsed", page.Classes);
            Assert.True(row.IsLaneCollapsed);
            Assert.False(row.HasLane);

            window.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                ["UnieditorBlockRowControlsLaneWidth"] = 52d,
            });
            Pump(window);
            Assert.DoesNotContain("block-controls-collapsed", page.Classes);
            Assert.False(row.IsLaneCollapsed);
            Assert.True(row.HasLane);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }

        var phoneEditor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(Paragraph("phone")),
            new NodePath(0),
            0);
        var phoneView = new UnieditorView { Editor = phoneEditor };
        var phoneWindow = TestThemeSupport.ShowView(phoneView, 420, 600);
        try
        {
            Pump(phoneWindow);
            var phonePage = Assert.Single(
                phoneView.Surface.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_Page");
            var phoneRow = Assert.IsType<BlockRow>(phoneView.Surface.FindBlockRow(phoneEditor.Blocks[0]));
            Assert.Contains("compact", phonePage.Classes);
            Assert.Contains("block-controls-collapsed", phonePage.Classes);
            Assert.True(phoneRow.IsLaneCollapsed);
            Assert.False(phoneRow.HasLane);
            var phoneContent = BlockOverlayTestSupport.BlockRectInView(phoneView, phoneEditor.Blocks[0]);
            Assert.Equal(384d, phoneContent.Width, precision: 1);
            Assert.Equal(18d, phoneContent.Left, precision: 1);
        }
        finally
        {
            phoneWindow.Close();
            phoneEditor.Dispose();
        }

        var fullEditor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(Paragraph("wide")),
            new NodePath(0),
            0);
        Assert.True(fullEditor.SetFullWidth(true));
        var fullView = new UnieditorView { Editor = fullEditor };
        var fullWindow = TestThemeSupport.ShowView(fullView, 1440, 600);
        try
        {
            Pump(fullWindow);
            var fullRow = Assert.IsType<BlockRow>(fullView.Surface.FindBlockRow(fullEditor.Blocks[0]));
            Assert.True(fullRow.HasLane);
            Assert.False(fullView.Surface.AreBlockControlLanesCollapsed);
            var content = BlockOverlayTestSupport.BlockRectInView(fullView, fullEditor.Blocks[0]);
            Assert.Equal(96d, content.Left, precision: 1);
            Assert.Equal(96d + 1248d, content.Right, precision: 1);
        }
        finally
        {
            fullWindow.Close();
            fullEditor.Dispose();
        }

        var compactFullEditor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(Paragraph("wide compact")),
            new NodePath(0),
            0);
        Assert.True(compactFullEditor.SetFullWidth(true));
        var compactFullView = new UnieditorView { Editor = compactFullEditor };
        var compactFullWindow = TestThemeSupport.ShowView(compactFullView, 900, 600);
        try
        {
            Pump(compactFullWindow);
            var compactFullPage = Assert.Single(
                compactFullView.Surface.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_Page");
            var compactFullRow = Assert.IsType<BlockRow>(
                compactFullView.Surface.FindBlockRow(compactFullEditor.Blocks[0]));
            Assert.Contains("full-width-compact", compactFullPage.Classes);
            Assert.Contains("block-controls-collapsed", compactFullPage.Classes);
            Assert.True(compactFullRow.IsLaneCollapsed);
            Assert.False(compactFullRow.HasLane);
            var compactContent = BlockOverlayTestSupport.BlockRectInView(
                compactFullView,
                compactFullEditor.Blocks[0]);
            Assert.Equal(24d, compactContent.Left, precision: 1);
            Assert.Equal(900d - 48d, compactContent.Width, precision: 1);
        }
        finally
        {
            compactFullWindow.Close();
            compactFullEditor.Dispose();
        }
    }
}
