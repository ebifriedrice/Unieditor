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
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class BlockActionsMenuTests
{
    private static readonly string[] DefaultLines = ["hello brave new world", "second block"];

    private static Color BrushColor(IBrush? brush)
    {
        return Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
    }

    [AvaloniaFact]
    public void DragHandleClickOpensMenuWithActionsConversionsSearchAndFooter()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(DefaultLines, height: 800);
        try
        {
            editor.SetCaret(new DocumentPosition(new NodePath(0), 3));
            var selectionBefore = editor.Selection;
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            BlockOverlayTestSupport.HoverBlock(window, view, block);
            var plusBefore = BlockOverlayTestSupport.ControlRectInView(view, view.GutterPlusButton);

            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterDragHandle);

            Assert.True(view.IsBlockActionsMenuOpen);
            Assert.True(view.ActionsMenuOverlay.IsVisible);
            Assert.True(view.ActionsMenuView.IsVisible);
            Assert.Same(block, view.ActionsMenuView.TargetBlock);
            Assert.Same(editor, view.ActionsMenuView.Editor);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);
            Assert.True(view.ActionsMenuView.SearchBox.IsFocused);
            Assert.False(view.IsBlockInsertMenuOpen);

            var menuView = view.ActionsMenuView;
            Assert.Same(menuView, view.ActionsMenuView);
            Assert.Equal("Search actions…", menuView.SearchBox.PlaceholderText);
            Assert.Equal("Search actions", AutomationProperties.GetName(menuView.SearchBox));
            Assert.Equal(string.Empty, menuView.SearchBox.Text);
            var searchBorder = Assert.Single(
                menuView.SearchBox.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_BorderElement");
            Assert.Equal(new Thickness(1), searchBorder.BorderThickness);
            Assert.Equal(Color.Parse("#FFF0EFED"), BrushColor(searchBorder.Background));
            Assert.Equal(Color.Parse("#FF2383E2"), BrushColor(searchBorder.BorderBrush));
            Assert.Contains("menu-surface", menuView.MenuSurface.Classes);
            Assert.Contains("action-menu", menuView.MenuSurface.Classes);
            Assert.Equal(new CornerRadius(10), menuView.MenuSurface.CornerRadius);
            Assert.NotNull(menuView.MenuSurface.Background);
            Assert.NotEqual(default, menuView.MenuSurface.BoxShadow);

            var menuRect = BlockOverlayTestSupport.ControlRectInView(view, menuView);
            Assert.Equal(265d, menuRect.Width, precision: 1);
            Assert.True(menuRect.Left >= 8d - 0.5d);
            Assert.True(menuRect.Top >= 8d - 0.5d);
            Assert.True(menuRect.Right <= view.Bounds.Width - 8d + 0.5d);
            Assert.True(menuRect.Bottom <= view.Bounds.Height - 8d + 0.5d);

            Assert.Equal(["Text"], BlockOverlayTestSupport.SectionHeaders(view));
            Assert.Equal(1d, menuView.RowsPanel.RowSpacing);
            var rows = BlockOverlayTestSupport.MenuRows(view);
            Assert.Equal(
                [
                    "Turn into",
                    "Text",
                    "Heading 1",
                    "Heading 2",
                    "Heading 3",
                    "Bulleted list",
                    "Numbered list",
                    "To-do list",
                    "Quote",
                    "Callout",
                    "Code block",
                    "Duplicate",
                    "Move up",
                    "Move down",
                    "Editable",
                    "Delete",
                ],
                rows.Select(row => AutomationProperties.GetName(row)));
            Assert.All(rows, row =>
            {
                Assert.InRange(row.Bounds.Height, 28d, 32.5d);
                var tile = Assert.Single(
                    row.GetVisualDescendants().OfType<Border>(),
                    candidate => candidate.Classes.Contains("menu-icon-tile"));
                var icon = Assert.IsType<Icon>(Assert.Single(tile.GetVisualChildren()));
                Assert.NotNull(icon.ResolvedGeometry);
                var label = Assert.Single(
                    row.GetVisualDescendants().OfType<TextBlock>(),
                    label => label.Classes.Contains("menu-label"));
                Assert.Equal(16.8d, label.LineHeight, precision: 1);
            });

            var duplicate = BlockOverlayTestSupport.ActionRowNamed(view, "Duplicate");
            Assert.Contains("action-row", duplicate.Classes);
            Assert.Equal("Ctrl+D", Assert.Single(
                duplicate.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("menu-shortcut")).Text);

            var delete = BlockOverlayTestSupport.ActionRowNamed(view, "Delete");
            Assert.Contains("destructive", delete.Classes);
            Assert.True(delete.IsEnabled);
            Assert.Equal("Del", Assert.Single(
                delete.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("menu-shortcut")).Text);
            Assert.Equal(
                Color.Parse("#FFD44C47"),
                BrushColor(delete.Foreground));

            Assert.False(BlockOverlayTestSupport.ActionRowNamed(view, "Text").IsEnabled);
            Assert.True(BlockOverlayTestSupport.ActionRowNamed(view, "Heading 1").IsEnabled);
            Assert.False(BlockOverlayTestSupport.ActionRowNamed(view, "Move up").IsEnabled);
            Assert.True(BlockOverlayTestSupport.ActionRowNamed(view, "Move down").IsEnabled);
            var heading1Row = BlockOverlayTestSupport.ActionRowNamed(view, "Heading 1");
            Assert.Contains("menu-row", heading1Row.Classes);
            Assert.Contains("action-menu-row", heading1Row.Classes);
            Assert.Contains("conversion-row", heading1Row.Classes);
            Assert.Contains("menu-row", duplicate.Classes);
            Assert.Contains("action-menu-row", duplicate.Classes);
            Assert.Contains("action-row", duplicate.Classes);

            Assert.Equal("4 words, 21 characters", menuView.FooterText);
            Assert.Equal("4 words, 21 characters", menuView.CountText.Text);
            Assert.Equal("4 words, 21 characters", menuView.CountText.Text);
            Assert.Contains("overlay-footer", menuView.Footer.Classes);
            Assert.Equal(12d, menuView.CountText.FontSize);
            Assert.Equal(menuRect.Width, BlockOverlayTestSupport.ControlRectInView(view, menuView).Width, precision: 1);

            menuView.SearchBox.Focus();
            Assert.True(menuView.SearchBox.IsFocused);
            InputTestSupport.TypeText(window, "head");
            window.UpdateLayout();

            Assert.Equal("head", menuView.SearchBox.Text);
            Assert.Equal(["Filtered results"], BlockOverlayTestSupport.SectionHeaders(view));
            Assert.Equal(
                ["Heading 1", "Heading 2", "Heading 3"],
                BlockOverlayTestSupport.MenuRows(view).Select(row => AutomationProperties.GetName(row)));
            Assert.Equal("4 words, 21 characters", menuView.FooterText);
            Assert.True(view.IsBlockActionsMenuOpen);
            Assert.True(view.IsGutterVisible);
            Assert.False(view.IsBlockInsertMenuOpen);

            menuView.SearchBox.Text = "zzzz";
            window.UpdateLayout();
            Assert.Empty(BlockOverlayTestSupport.MenuRows(view));
            var noResults = Assert.Single(
                menuView.GetVisualDescendants().OfType<Button>(),
                button => button.Classes.Contains("no-results"));
            Assert.False(noResults.IsEnabled);
            Assert.Equal("No results", AutomationProperties.GetName(noResults));

            menuView.SearchBox.Text = string.Empty;
            window.UpdateLayout();
            Assert.Equal(rows.Count, BlockOverlayTestSupport.MenuRows(view).Count);
            Assert.Equal(menuRect.Width, BlockOverlayTestSupport.ControlRectInView(view, menuView).Width, precision: 1);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void UnfilteredMenuRowsFitInsidePanelAndCalloutClickConverts()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(DefaultLines, height: 800);
        try
        {
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            BlockOverlayTestSupport.OpenActionsByHandle(window, view, block);
            var menuRect = BlockOverlayTestSupport.ControlRectInView(view, view.ActionsMenuView);
            var rows = BlockOverlayTestSupport.MenuRows(view);
            Assert.Equal(16, rows.Count);
            Assert.All(rows, row =>
            {
                var rowRect = BlockOverlayTestSupport.ControlRectInView(view, row);
                Assert.True(
                    menuRect.Contains(rowRect.Center),
                    $"row {AutomationProperties.GetName(row)} rect {rowRect} outside menu {menuRect}");
            });

            var callout = BlockOverlayTestSupport.ActionRowNamed(view, "Callout");
            BlockOverlayTestSupport.ClickControlInView(window, view, callout);

            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(BlockTypes.Callout, editor.State.Document.Root.Children[0].Type);
            Assert.Equal(
                "hello brave new world",
                editor.State.Document.Root.Children[0].Delta!.PlainText);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SearchFiltersThenKeyboardSelectConvertsAndRefocusesEditor()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(DefaultLines, height: 800);
        try
        {
            editor.SetCaret(new DocumentPosition(new NodePath(0), 4));
            var selectionBefore = editor.Selection;
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            BlockOverlayTestSupport.OpenActionsByHandle(window, view, block);
            var menuView = view.ActionsMenuView;
            menuView.SearchBox.Focus();
            InputTestSupport.TypeText(window, "head");
            window.UpdateLayout();
            Assert.Equal(
                ["Heading 1", "Heading 2", "Heading 3"],
                BlockOverlayTestSupport.MenuRows(view).Select(row => AutomationProperties.GetName(row)));
            Assert.DoesNotContain(
                BlockOverlayTestSupport.MenuRows(view),
                row => row.Classes.Contains("selected"));

            InputTestSupport.PressKey(window, Key.Down);
            window.UpdateLayout();
            Assert.Contains(
                "selected",
                BlockOverlayTestSupport.ActionRowNamed(view, "Heading 1").Classes);
            Assert.True(view.IsBlockActionsMenuOpen);

            InputTestSupport.PressKey(window, Key.Enter);
            window.UpdateLayout();

            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.False(view.ActionsMenuOverlay.IsVisible);
            Assert.Null(view.ActionsMenuView.TargetBlock);
            Assert.True(view.Surface.IsFocused);
            var node = editor.State.Document.Root.Children[0];
            Assert.Equal(BlockTypes.Heading, node.Type);
            Assert.Equal(1, node.Attributes.GetInt(AttributeKeys.Level));
            Assert.Equal("hello brave new world", node.Delta!.PlainText);
            Assert.Equal(selectionBefore, editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaTheory]
    [InlineData("Heading 2", "Heading 2", BlockTypes.Heading, 2)]
    [InlineData("callout", "Callout", BlockTypes.Callout, null)]
    [InlineData("code", "Code block", BlockTypes.Code, null)]
    public void TurnIntoActionsConvertPreserveContentAndUndo(
        string query,
        string rowName,
        string expectedType,
        int? expectedLevel)
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(DefaultLines, height: 800);
        try
        {
            editor.SetCaret(new DocumentPosition(new NodePath(0), 5));
            var selectionBefore = editor.Selection;
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            BlockOverlayTestSupport.OpenActionsByHandle(window, view, block);
            var menuView = view.ActionsMenuView;
            menuView.SearchBox.Text = query;
            window.UpdateLayout();

            var row = BlockOverlayTestSupport.ActionRowNamed(view, rowName);
            Assert.True(row.IsEnabled);
            var rowRect = BlockOverlayTestSupport.ControlRectInView(view, row);
            var menuRect = BlockOverlayTestSupport.ControlRectInView(view, view.ActionsMenuView);
            Assert.True(
                menuRect.Contains(rowRect.Center),
                $"row {rowName} rect {rowRect} outside menu {menuRect} view {view.Bounds}");
            BlockOverlayTestSupport.ClickControlInView(window, view, row);

            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.False(view.ActionsMenuOverlay.IsVisible);
            Assert.True(view.Surface.IsFocused);
            var node = editor.State.Document.Root.Children[0];
            Assert.Equal(expectedType, node.Type);
            if (expectedLevel.HasValue)
            {
                Assert.Equal(expectedLevel.Value, node.Attributes.GetInt(AttributeKeys.Level));
            }

            Assert.Equal("hello brave new world", node.Delta!.PlainText);
            Assert.Equal(selectionBefore, editor.Selection);

            editor.UndoCommand.Execute(null);
            window.UpdateLayout();
            Assert.Equal(BlockTypes.Paragraph, editor.State.Document.Root.Children[0].Type);
            Assert.Equal("hello brave new world", editor.State.Document.Root.Children[0].Delta!.PlainText);
            Assert.Equal(BlockTypes.Paragraph, editor.Blocks[0].Type);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DuplicateDeleteAndMoveActionsUseViewModelCommandsWithSingleUndo()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            BlockOverlayTestSupport.OpenActionsByHandle(window, view, first);
            Assert.True(BlockOverlayTestSupport.ActionRowNamed(view, "Duplicate").IsEnabled);
            BlockOverlayTestSupport.ClickControlInView(
                window,
                view,
                BlockOverlayTestSupport.ActionRowNamed(view, "Duplicate"));

            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(4, editor.State.Document.Root.Children.Count);
            Assert.Equal("alpha", editor.State.Document.Root.Children[0].Delta!.PlainText);
            Assert.Equal("alpha", editor.State.Document.Root.Children[1].Delta!.PlainText);
            Assert.Equal("bravo", editor.State.Document.Root.Children[2].Delta!.PlainText);
            Assert.Equal(new NodePath(1), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);

            editor.UndoCommand.Execute(null);
            window.UpdateLayout();
            Assert.Equal(3, editor.State.Document.Root.Children.Count);

            var middle = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            BlockOverlayTestSupport.OpenActionsByHandle(window, view, middle);
            Assert.True(BlockOverlayTestSupport.ActionRowNamed(view, "Move up").IsEnabled);
            Assert.True(BlockOverlayTestSupport.ActionRowNamed(view, "Move down").IsEnabled);
            BlockOverlayTestSupport.ClickControlInView(
                window,
                view,
                BlockOverlayTestSupport.ActionRowNamed(view, "Move down"));
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(["alpha", "charlie", "bravo"], editor.State.Document.Root.Children
                .Select(node => node.Delta!.PlainText));
            Assert.Equal(new NodePath(2), editor.Selection!.Start.Path);
            editor.UndoCommand.Execute(null);
            window.UpdateLayout();
            Assert.Equal(["alpha", "bravo", "charlie"], editor.State.Document.Root.Children
                .Select(node => node.Delta!.PlainText));

            var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            BlockOverlayTestSupport.OpenActionsByHandle(window, view, second);
            BlockOverlayTestSupport.ClickControlInView(
                window,
                view,
                BlockOverlayTestSupport.ActionRowNamed(view, "Move up"));
            Assert.Equal(["bravo", "alpha", "charlie"], editor.State.Document.Root.Children
                .Select(node => node.Delta!.PlainText));
            Assert.Equal(new NodePath(0), editor.Selection!.Start.Path);
            editor.UndoCommand.Execute(null);
            window.UpdateLayout();

            var beforeDelete = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            BlockOverlayTestSupport.OpenActionsByHandle(window, view, beforeDelete);
            BlockOverlayTestSupport.ClickControlInView(
                window,
                view,
                BlockOverlayTestSupport.ActionRowNamed(view, "Delete"));
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.False(view.ActionsMenuOverlay.IsVisible);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(["alpha", "charlie"], editor.State.Document.Root.Children
                .Select(node => node.Delta!.PlainText));

            editor.UndoCommand.Execute(null);
            window.UpdateLayout();
            Assert.Equal(["alpha", "bravo", "charlie"], editor.State.Document.Root.Children
                .Select(node => node.Delta!.PlainText));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MoveActionsDisableAtEdgesAndFooterCountsSingleWord()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "beta"]);
        try
        {
            var first = editor.Blocks[0];
            BlockOverlayTestSupport.OpenActionsByHandle(window, view, first);
            Assert.False(BlockOverlayTestSupport.ActionRowNamed(view, "Move up").IsEnabled);
            Assert.True(BlockOverlayTestSupport.ActionRowNamed(view, "Move down").IsEnabled);
            Assert.Equal("1 word, 5 characters", view.ActionsMenuView.FooterText);
            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.True(view.Surface.IsFocused);

            var last = editor.Blocks[1];
            BlockOverlayTestSupport.OpenActionsByHandle(window, view, last);
            Assert.True(BlockOverlayTestSupport.ActionRowNamed(view, "Move up").IsEnabled);
            Assert.False(BlockOverlayTestSupport.ActionRowNamed(view, "Move down").IsEnabled);
            Assert.Equal("1 word, 4 characters", view.ActionsMenuView.FooterText);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EscapeOutsideClickAndRightClickBehaveAndKeepSelection()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(DefaultLines, height: 800);
        try
        {
            editor.SetCaret(new DocumentPosition(new NodePath(0), 2));
            var selection = editor.Selection;
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);

            BlockOverlayTestSupport.OpenActionsByHandle(window, view, block);
            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.False(view.ActionsMenuOverlay.IsVisible);
            Assert.Null(view.ActionsMenuView.TargetBlock);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(selection, editor.Selection);

            BlockOverlayTestSupport.OpenActionsByHandle(window, view, block);
            var menuRect = BlockOverlayTestSupport.ControlRectInView(view, view.ActionsMenuView);
            var outside = new Point(view.Bounds.Width - 4d, view.Bounds.Height - 4d);
            Assert.False(menuRect.Contains(outside));
            BlockOverlayTestSupport.ClickAt(window, view, outside);
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.False(view.ActionsMenuOverlay.IsVisible);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(selection, editor.Selection);
            Assert.Equal(2, editor.State.Document.Root.Children.Count);

            var pointInView = new Point(
                BlockOverlayTestSupport.BlockRectInView(view, block).Left + 80d,
                BlockOverlayTestSupport.BlockRectInView(view, block).Top + 20d);
            var windowPoint = BlockOverlayTestSupport.WindowPoint(view, window, pointInView);
            window.MouseDown(windowPoint, MouseButton.Right, RawInputModifiers.None);
            window.MouseUp(windowPoint, MouseButton.Right, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.True(view.IsBlockActionsMenuOpen);
            Assert.True(view.ActionsMenuOverlay.IsVisible);
            Assert.Same(block, view.ActionsMenuView.TargetBlock);
            Assert.True(view.ActionsMenuView.SearchBox.IsFocused);
            Assert.Equal(selection, editor.Selection);
            var rightClickMenuRect = BlockOverlayTestSupport.ControlRectInView(view, view.ActionsMenuView);
            Assert.True(rightClickMenuRect.Left >= 8d - 0.5d);
            Assert.True(rightClickMenuRect.Top >= pointInView.Y - 1d);
            Assert.True(rightClickMenuRect.Right <= view.Bounds.Width - 8d + 0.5d);
            Assert.True(rightClickMenuRect.Bottom <= view.Bounds.Height - 8d + 0.5d);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void GutterActionsAndDropOverlaysRenderFrame()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            BlockOverlayTestSupport.HoverBlock(window, view, source);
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

            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterDragHandle);
            Assert.True(view.IsBlockActionsMenuOpen);
            window.UpdateLayout();
            var menuFrame = window.CaptureRenderedFrame();
            Assert.NotNull(menuFrame);
            try
            {
                Assert.True(menuFrame.PixelSize.Width > 0);
                Assert.True(menuFrame.PixelSize.Height > 0);
            }
            finally
            {
                menuFrame.Dispose();
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ActionMenuStylesAndTokensFollowThemeOverrides()
    {
        var surfaceColor = Color.Parse("#FF102030");
        var borderColor = Color.Parse("#FF445566");
        var destructiveColor = Color.Parse("#FFCC1122");
        var overrides = new ResourceDictionary
        {
            ["UnieditorOverlaySurfaceBrush"] = new SolidColorBrush(surfaceColor),
            ["UnieditorOverlayBorderBrush"] = new SolidColorBrush(borderColor),
            ["UnieditorOverlayDestructiveBrush"] = new SolidColorBrush(destructiveColor),
            ["UnieditorOverlayActionMenuWidth"] = 300d,
            ["UnieditorOverlayActionRowHeight"] = 30d,
        };
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(DefaultLines, overrides: overrides);
        try
        {
            var block = editor.Blocks[0];
            BlockOverlayTestSupport.OpenActionsByHandle(window, view, block);
            var surface = view.ActionsMenuView.MenuSurface;
            Assert.Equal(surfaceColor, BrushColor(surface.Background));
            Assert.Equal(borderColor, BrushColor(surface.BorderBrush));
            Assert.Equal(300d, surface.Bounds.Width, precision: 1);
            Assert.Equal(
                30d,
                BlockOverlayTestSupport.ActionRowNamed(view, "Duplicate").Bounds.Height,
                precision: 1);
            var delete = BlockOverlayTestSupport.ActionRowNamed(view, "Delete");
            Assert.Equal(destructiveColor, BrushColor(delete.Foreground));
            Assert.True(BlockOverlayTestSupport.ControlRectInView(view, view.ActionsMenuView).Width <= view.Bounds.Width - 15d);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DragHandleAfterTravelThroughGutterGapOpensActionsMenuForSameBlock()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(DefaultLines, height: 800);
        try
        {
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            BlockOverlayTestSupport.HoverBlock(window, view, block);

            BlockOverlayTestSupport.MoveThroughGutterGap(window, view, block, view.GutterDragHandle);
            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterDragHandle);

            Assert.True(view.IsBlockActionsMenuOpen);
            Assert.True(view.ActionsMenuOverlay.IsVisible);
            Assert.True(view.ActionsMenuView.IsVisible);
            Assert.Same(block, view.ActionsMenuView.TargetBlock);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);
            Assert.False(view.IsBlockInsertMenuOpen);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ActionsMenuAnchorsToRowDragHandleAndContentEditableButton()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(DefaultLines, height: 800);
        try
        {
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            BlockOverlayTestSupport.HoverBlock(window, view, block);
            var dragRect = BlockOverlayTestSupport.ControlRectInView(view, view.GutterDragHandle);
            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterDragHandle);
            Assert.True(view.IsBlockActionsMenuOpen);
            var menuRect = BlockOverlayTestSupport.ControlRectInView(view, view.ActionsMenuView);
            Assert.Equal(dragRect.Left, menuRect.Left, precision: 1);
            Assert.InRange(menuRect.Top, dragRect.Bottom + 3.5d, dragRect.Bottom + 4.5d);
            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();

            Assert.True(editor.SetBlockContentEditable(new NodePath(0), false));
            BlockOverlayTestSupport.HoverBlock(window, view, block);
            var editableRect = BlockOverlayTestSupport.ControlRectInView(
                view,
                view.GutterContentEditableButton);
            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterContentEditableButton);
            Assert.True(view.IsBlockActionsMenuOpen);
            menuRect = BlockOverlayTestSupport.ControlRectInView(view, view.ActionsMenuView);
            Assert.Equal(editableRect.Left, menuRect.Left, precision: 1);
            Assert.InRange(menuRect.Top, editableRect.Bottom + 3.5d, editableRect.Bottom + 4.5d);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DragHandleClickSelectsRowHighlightOverContentAndChildrenAndClearsOnDismiss()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.BulletedList,
                "parent",
                children: [BlockTestSupport.TextBlock(BlockTypes.BulletedList, "child")]),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "second"));
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(
            document,
            new NodePath(0),
            0,
            height: 800);
        try
        {
            var parent = Assert.IsType<BulletedListBlockViewModel>(editor.Blocks[0]);
            var child = Assert.IsType<BulletedListBlockViewModel>(Assert.Single(parent.Children));
            var parentRect = BlockOverlayTestSupport.BlockRectInView(view, parent);
            var childRect = BlockOverlayTestSupport.BlockRectInView(view, child);
            var parentRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(parent));
            var childRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(child));
            var rowRect = BlockOverlayTestSupport.ControlRectInView(view, parentRow);
            var laneRect = BlockOverlayTestSupport.ControlRectInView(view, parentRow.Lane);
            Assert.True(parentRect.Bottom >= childRect.Bottom);
            BlockOverlayTestSupport.MoveMouse(
                window,
                view,
                new Point(parentRect.Left + 80d, parentRect.Top + 12d));
            Assert.True(view.IsGutterVisible);
            Assert.Same(parent, view.GutterBlock);

            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterDragHandle);
            window.UpdateLayout();

            Assert.True(view.IsBlockActionsMenuOpen);
            Assert.Same(parentRow, view.ActiveRow);
            Assert.Same(parentRow, view.SelectedRow);
            Assert.True(view.IsRowSelectionHighlightVisible);
            Assert.True(parentRow.IsRowSelected);
            Assert.True(parentRow.IsRowSelectionHighlightVisible);
            Assert.Contains("row-selected", parentRow.Classes);
            Assert.False(childRow.IsRowSelected);
            Assert.DoesNotContain("row-selected", childRow.Classes);
            var highlightRect = BlockOverlayTestSupport.ControlRectInView(
                view,
                parentRow.RowSelectionHighlight);
            Assert.Equal(parentRect.Left, highlightRect.Left, precision: 1);
            Assert.Equal(parentRect.Top, highlightRect.Top, precision: 1);
            Assert.Equal(parentRect.Width, highlightRect.Width, precision: 1);
            Assert.Equal(parentRect.Height, highlightRect.Height, precision: 1);
            Assert.True(highlightRect.Bottom >= childRect.Bottom - 0.5d);
            Assert.Equal(laneRect.Right, highlightRect.Left, precision: 1);
            Assert.True(highlightRect.Left > rowRect.Left + 10d);
            Assert.False(parentRow.RowSelectionHighlight.IsHitTestVisible);
            Assert.Equal(
                Color.Parse("#1F2383E2"),
                Assert.IsAssignableFrom<ISolidColorBrush>(
                    parentRow.RowSelectionHighlight.Background).Color);
            Assert.True(view.ActionsMenuOverlay.IsVisible);
            Assert.False(view.IsDropIndicatorVisible);

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();

            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.False(parentRow.IsRowSelected);
            Assert.False(parentRow.IsRowSelectionHighlightVisible);
            Assert.False(view.IsRowSelectionHighlightVisible);
            Assert.Null(view.SelectedRow);
            Assert.DoesNotContain("row-selected", parentRow.Classes);
            Assert.True(view.Surface.IsFocused);

            BlockOverlayTestSupport.MoveMouse(
                window,
                view,
                new Point(parentRect.Left + 80d, parentRect.Top + 12d));
            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterDragHandle);
            Assert.True(view.IsBlockActionsMenuOpen);
            Assert.True(parentRow.IsRowSelected);
            BlockOverlayTestSupport.ClickControlInView(
                window,
                view,
                BlockOverlayTestSupport.ActionRowNamed(view, "Duplicate"));
            window.UpdateLayout();
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.DoesNotContain(view.Surface.EnumerateBlockRows(), row => row.IsRowSelected);
            Assert.False(view.IsRowSelectionHighlightVisible);
            Assert.Equal(3, editor.Blocks.Count);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void KeyboardActionsMenuAlsoSelectsActiveRowAndOutsideClickClearsIt()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(DefaultLines, height: 800);
        try
        {
            InputTestSupport.FocusSurface(view.Surface);
            editor.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)));
            window.UpdateLayout();
            Assert.False(view.IsGutterVisible);

            InputTestSupport.PressKey(window, Key.Oem2, RawInputModifiers.Control);
            window.UpdateLayout();

            Assert.True(view.IsBlockActionsMenuOpen);
            var row = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(editor.Blocks[0]));
            Assert.Same(row, view.ActiveRow);
            Assert.Same(row, view.SelectedRow);
            Assert.True(row.IsRowSelected);
            Assert.True(row.IsRowSelectionHighlightVisible);
            Assert.Contains("row-selected", row.Classes);

            var outside = new Point(view.Bounds.Width - 4d, view.Bounds.Height - 4d);
            BlockOverlayTestSupport.ClickAt(window, view, outside);
            window.UpdateLayout();
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.False(row.IsRowSelected);
            Assert.DoesNotContain("row-selected", row.Classes);
            Assert.False(view.IsRowSelectionHighlightVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}

