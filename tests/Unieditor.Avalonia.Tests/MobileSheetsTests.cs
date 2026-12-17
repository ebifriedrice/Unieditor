using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Menus;
using Unieditor.ViewModels.Toolbar;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class MobileSheetsTests
{
    private static Color BrushColor(IBrush? brush)
    {
        return Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
    }

    private static List<string> RowNames(UnieditorView view)
    {
        return MobileTestSupport.SheetRows(view)
            .Select(row => AutomationProperties.GetName(row) ?? string.Empty)
            .ToList();
    }

    private static Border SheetCard(UnieditorView view)
    {
        return view.MobileSheetView.Surface;
    }

    [AvaloniaFact]
    public void InsertBlockSheetShowsCatalogGroupsRowsAndCancelNoOps()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(["alpha"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.3);
            var selectionBefore = editor.Selection;
            MobileTestSupport.TouchTapToolbarButton(window, view, "Insert block");

            Assert.True(view.IsMobileSheetOpen);
            Assert.Equal(MobileSheetKind.InsertBlock, view.ActiveMobileSheet);
            Assert.True(view.MobileSheetOverlay.IsVisible);
            Assert.True(view.MobileSheetView.IsVisible);
            Assert.Equal("Insert block", view.MobileSheetView.TitleBlock.Text);
            Assert.True(view.MobileSheetView.CancelButton.IsVisible);
            Assert.False(view.MobileSheetView.CloseButton.IsVisible);
            Assert.Equal("Cancel", AutomationProperties.GetName(view.MobileSheetView.CancelButton));
            Assert.False(view.MobileSheetView.Footer.IsVisible);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(selectionBefore, editor.Selection);

            var sheetRect = BlockOverlayTestSupport.ControlRectInView(view, view.MobileSheetView);
            Assert.Equal(0d, sheetRect.Left, precision: 1);
            Assert.Equal(0d, sheetRect.Top, precision: 1);
            Assert.Equal(view.Bounds.Width, sheetRect.Width, precision: 1);
            Assert.Equal(view.Bounds.Height, sheetRect.Height, precision: 1);
            Assert.Equal(2, Grid.GetRowSpan(view.MobileSheetOverlay));
            Assert.Equal(2, Grid.GetRowSpan(view.BlockInsertMenuOverlay));
            Assert.Equal(2, Grid.GetRowSpan(view.ActionsMenuOverlay));

            Assert.Equal(["Basic blocks", "Media & layout"], MobileTestSupport.SheetSectionHeaders(view));
            var catalog = BlockMenuCatalog.CreateDefault();
            var rows = MobileTestSupport.SheetRows(view);
            Assert.Equal(catalog.Select(item => item.Title), RowNames(view));
            Assert.Equal(catalog.Count, rows.Count);
            Assert.All(rows, row =>
            {
                Assert.True(row.IsEnabled);
                Assert.InRange(row.Bounds.Height, 52d, 56d);
                var icon = row.GetVisualDescendants().OfType<Icon>().First();
                Assert.NotNull(icon.ResolvedGeometry);
                Assert.Equal(20d, icon.Size);
                var label = row.GetVisualDescendants()
                    .OfType<TextBlock>()
                    .Single(text => text.Classes.Contains("mobile-sheet-label"));
                Assert.Equal(16d, label.FontSize);
                Assert.Equal(AutomationProperties.GetName(row), label.Text);
            });

            var heading1Row = MobileTestSupport.SheetRow(view, "Heading 1");
            Assert.Equal(
                "#",
                heading1Row.GetVisualDescendants()
                    .OfType<TextBlock>()
                    .Single(text => text.Classes.Contains("mobile-sheet-shortcut")).Text);
            Assert.Contains("Basic blocks", view.MobileSheetView.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(text => text.Classes.Contains("mobile-sheet-section-header"))
                .Select(text => text.Text));

            MobileTestSupport.TouchTapControl(window, view, view.MobileSheetView.CancelButton);

            Assert.False(view.IsMobileSheetOpen);
            Assert.False(view.MobileSheetOverlay.IsVisible);
            Assert.False(view.MobileSheetView.IsVisible);
            Assert.Equal(MobileSheetKind.None, view.ActiveMobileSheet);
            Assert.Single(editor.Blocks);
            Assert.Equal("alpha", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.True(view.Surface.IsFocused);
            Assert.True(view.IsMobileToolbarVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void InsertBlockSheetInsertsAtCaretReplacesEmptyParagraphAndUndoes()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(["alpha"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.3);
            MobileTestSupport.TouchTapToolbarButton(window, view, "Insert block");
            MobileTestSupport.TouchTapSheetRow(window, view, "Heading 2");

            Assert.False(view.IsMobileSheetOpen);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(2, editor.Blocks.Count);
            var heading = Assert.IsType<HeadingBlockViewModel>(editor.Blocks[1]);
            Assert.Equal(2, heading.Level);
            Assert.Equal(MobileTestSupport.PlainText(editor, new NodePath(1)), heading.Content.PlainText);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
                editor.Selection);
            Assert.True(editor.CanUndo);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Undo");
            Assert.Single(editor.Blocks);
            Assert.Equal("alpha", InputTestSupport.TextOf(editor, 0));

            var (window2, view2, editor2) = MobileTestSupport.ShowPhone(["alpha", ""], caretBlock: 1);
            try
            {
                MobileTestSupport.TouchTapSurface(window2, view2, 0, 0.3);
                MobileTestSupport.SetCaret(window2, editor2, new NodePath(1), 0);
                MobileTestSupport.TouchTapToolbarButton(window2, view2, "Insert block");
                MobileTestSupport.TouchTapSheetRow(window2, view2, "Quote");

                Assert.False(view2.IsMobileSheetOpen);
                Assert.True(view2.Surface.IsFocused);
                Assert.Equal(2, editor2.Blocks.Count);
                Assert.IsType<QuoteBlockViewModel>(editor2.Blocks[1]);
                Assert.Equal(
                    DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
                    editor2.Selection);
                Assert.True(editor2.CanUndo);
                editor2.UndoCommand.Execute(null);
                Assert.IsType<ParagraphBlockViewModel>(editor2.Blocks[1]);
            }
            finally
            {
                window2.Close();
                editor2.Dispose();
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TurnIntoSheetMarksCurrentTypeConvertsPreservesTextAndCancels()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(["Title text", "second"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.4);
            var selectionBefore = editor.Selection;
            MobileTestSupport.TouchTapToolbarButton(window, view, "Turn into");

            Assert.True(view.IsMobileSheetOpen);
            Assert.Equal(MobileSheetKind.TurnInto, view.ActiveMobileSheet);
            Assert.Equal("Turn into", view.MobileSheetView.TitleBlock.Text);
            Assert.True(view.MobileSheetView.CancelButton.IsVisible);
            Assert.False(view.MobileSheetView.CloseButton.IsVisible);
            Assert.Equal(
                ["Basic blocks", "Media & layout"],
                MobileTestSupport.SheetSectionHeaders(view));
            Assert.Equal(
                BlockMenuCatalog.CreateTurnInto().Select(item => item.Title),
                RowNames(view));
            Assert.True(view.Surface.IsFocused);

            var currentRow = MobileTestSupport.SheetRow(view, "Text");
            Assert.Contains("active", currentRow.Classes);
            var check = currentRow.GetVisualDescendants()
                .OfType<Icon>()
                .Single(icon => icon.Classes.Contains("mobile-sheet-check"));
            Assert.True(check.IsVisible);
            Assert.NotNull(check.ResolvedGeometry);
            Assert.DoesNotContain(
                MobileTestSupport.SheetRow(view, "Heading 1")
                    .GetVisualDescendants()
                    .OfType<Icon>(),
                icon => icon.Classes.Contains("mobile-sheet-check") && icon.IsVisible);

            MobileTestSupport.TouchTapSheetRow(window, view, "Heading 1");

            Assert.False(view.IsMobileSheetOpen);
            Assert.True(view.Surface.IsFocused);
            var node = editor.State.Document.Root.Children[0];
            Assert.Equal(BlockTypes.Heading, node.Type);
            Assert.Equal(1, node.Attributes.GetInt(AttributeKeys.Level));
            Assert.Equal("Title text", node.Delta!.PlainText);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.True(editor.CanUndo);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Undo");
            Assert.Equal(BlockTypes.Paragraph, editor.State.Document.Root.Children[0].Type);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Turn into");
            MobileTestSupport.TouchTapControl(window, view, view.MobileSheetView.CancelButton);
            Assert.False(view.IsMobileSheetOpen);
            Assert.Equal(BlockTypes.Paragraph, editor.State.Document.Root.Children[0].Type);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.True(view.Surface.IsFocused);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Turn into");
            MobileTestSupport.TouchTapSheetRow(window, view, "Text");
            Assert.False(view.IsMobileSheetOpen);
            Assert.Equal(BlockTypes.Paragraph, editor.State.Document.Root.Children[0].Type);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ActionsSheetShowsSupportedRowsNamesFooterAndExits()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(
            ["hello brave new world", "second"],
            caretBlock: 0,
            caretOffset: 3);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.4);
            var selectionBefore = editor.Selection;
            MobileTestSupport.TouchTapToolbarButton(window, view, "More");

            Assert.True(view.IsMobileSheetOpen);
            Assert.Equal(MobileSheetKind.Actions, view.ActiveMobileSheet);
            Assert.Equal("Actions", view.MobileSheetView.TitleBlock.Text);
            Assert.False(view.MobileSheetView.CancelButton.IsVisible);
            Assert.True(view.MobileSheetView.CloseButton.IsVisible);
            Assert.Equal("Close", AutomationProperties.GetName(view.MobileSheetView.CloseButton));
            Assert.True(view.Surface.IsFocused);

            Assert.Equal(["Text", "Block"], MobileTestSupport.SheetSectionHeaders(view));
            Assert.Equal(
                [
                    "Turn into",
                    "Color",
                    "Insert below",
                    "Duplicate",
                    "Move up",
                    "Move down",
                    "Contenteditable",
                    "Delete",
                ],
                RowNames(view));
            Assert.DoesNotContain("Comment", RowNames(view));
            Assert.DoesNotContain("Ask AI", RowNames(view));
            Assert.DoesNotContain("Skills", RowNames(view));
            Assert.DoesNotContain("Copy link to block", RowNames(view));
            Assert.All(MobileTestSupport.SheetRows(view), row => Assert.InRange(row.Bounds.Height, 52d, 56d));

            var turnInto = MobileTestSupport.SheetRow(view, "Turn into");
            Assert.Contains(
                turnInto.GetVisualDescendants().OfType<Icon>(),
                icon => icon.Classes.Contains("mobile-sheet-chevron") && icon.IsVisible);
            Assert.Contains(
                MobileTestSupport.SheetRow(view, "Color").GetVisualDescendants().OfType<Icon>(),
                icon => icon.Classes.Contains("mobile-sheet-chevron") && icon.IsVisible);
            var delete = MobileTestSupport.SheetRow(view, "Delete");
            Assert.Contains("destructive", delete.Classes);
            Assert.Equal(
                Color.Parse("#FFD44C47"),
                BrushColor(delete.Foreground));

            Assert.False(MobileTestSupport.SheetRow(view, "Move up").IsEnabled);
            Assert.True(MobileTestSupport.SheetRow(view, "Move down").IsEnabled);
            Assert.True(MobileTestSupport.SheetRow(view, "Insert below").IsEnabled);
            Assert.True(MobileTestSupport.SheetRow(view, "Duplicate").IsEnabled);
            Assert.True(MobileTestSupport.SheetRow(view, "Delete").IsEnabled);
            Assert.True(view.MobileSheetView.Footer.IsVisible);
            Assert.Equal("4 words, 21 characters", view.MobileSheetView.FooterText);

            MobileTestSupport.TouchTapControl(window, view, view.MobileSheetView.CloseButton);

            Assert.False(view.IsMobileSheetOpen);
            Assert.False(view.MobileSheetOverlay.IsVisible);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.True(view.Surface.IsFocused);
            Assert.True(view.IsMobileToolbarVisible);
            Assert.Equal(2, editor.Blocks.Count);
            Assert.Equal("hello brave new world", InputTestSupport.TextOf(editor, 0));

            MobileTestSupport.TouchTapToolbarButton(window, view, "More");
            InputTestSupport.PressKey(window, Key.Escape);
            MobileTestSupport.Pump(window);

            Assert.False(view.IsMobileSheetOpen);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.True(view.Surface.IsFocused);
            Assert.True(view.IsMobileToolbarVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ActionsSheetExecutesBlockActionsAndNavigatesToOtherSheets()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(
            ["first", "second", "third"],
            caretBlock: 1,
            caretOffset: 0);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 1, 0.3);

            MobileTestSupport.TouchTapToolbarButton(window, view, "More");
            MobileTestSupport.TouchTapSheetRow(window, view, "Insert below");
            Assert.False(view.IsMobileSheetOpen);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(4, editor.Blocks.Count);
            Assert.Equal(string.Empty, InputTestSupport.TextOf(editor, 2));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
                editor.Selection);
            Assert.True(editor.CanUndo);
            MobileTestSupport.TouchTapToolbarButton(window, view, "Undo");
            Assert.Equal(3, editor.Blocks.Count);

            MobileTestSupport.SetCaret(window, editor, new NodePath(1), 0);
            MobileTestSupport.TouchTapToolbarButton(window, view, "More");
            MobileTestSupport.TouchTapSheetRow(window, view, "Duplicate");
            Assert.Equal(4, editor.Blocks.Count);
            Assert.Equal("second", InputTestSupport.TextOf(editor, 2));
            Assert.True(view.Surface.IsFocused);
            MobileTestSupport.TouchTapToolbarButton(window, view, "Undo");
            Assert.Equal(3, editor.Blocks.Count);

            MobileTestSupport.SetCaret(window, editor, new NodePath(1), 0);
            MobileTestSupport.TouchTapToolbarButton(window, view, "More");
            MobileTestSupport.TouchTapSheetRow(window, view, "Move up");
            Assert.Equal("second", InputTestSupport.TextOf(editor, 0));
            Assert.Equal("first", InputTestSupport.TextOf(editor, 1));
            Assert.True(view.Surface.IsFocused);
            MobileTestSupport.TouchTapToolbarButton(window, view, "Undo");
            Assert.Equal("first", InputTestSupport.TextOf(editor, 0));

            MobileTestSupport.SetCaret(window, editor, new NodePath(1), 0);
            MobileTestSupport.TouchTapToolbarButton(window, view, "More");
            MobileTestSupport.TouchTapSheetRow(window, view, "Move down");
            Assert.Equal("third", InputTestSupport.TextOf(editor, 1));
            Assert.Equal("second", InputTestSupport.TextOf(editor, 2));
            Assert.True(view.Surface.IsFocused);
            MobileTestSupport.TouchTapToolbarButton(window, view, "Undo");
            Assert.Equal("second", InputTestSupport.TextOf(editor, 1));

            MobileTestSupport.SetCaret(window, editor, new NodePath(1), 0);
            MobileTestSupport.TouchTapToolbarButton(window, view, "More");
            MobileTestSupport.TouchTapSheetRow(window, view, "Delete");
            Assert.Equal(2, editor.Blocks.Count);
            Assert.Equal("third", InputTestSupport.TextOf(editor, 1));
            Assert.True(view.Surface.IsFocused);
            MobileTestSupport.TouchTapToolbarButton(window, view, "Undo");
            Assert.Equal(3, editor.Blocks.Count);

            MobileTestSupport.SetCaret(window, editor, new NodePath(0), 0);
            MobileTestSupport.TouchTapToolbarButton(window, view, "More");
            MobileTestSupport.TouchTapSheetRow(window, view, "Turn into");
            Assert.True(view.IsMobileSheetOpen);
            Assert.Equal(MobileSheetKind.TurnInto, view.ActiveMobileSheet);
            Assert.Equal("Turn into", view.MobileSheetView.TitleBlock.Text);
            MobileTestSupport.TouchTapControl(window, view, view.MobileSheetView.CancelButton);
            Assert.False(view.IsMobileSheetOpen);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal("first", InputTestSupport.TextOf(editor, 0));

            MobileTestSupport.SetCaret(window, editor, new NodePath(0), 0);
            MobileTestSupport.TouchTapToolbarButton(window, view, "More");
            MobileTestSupport.TouchTapSheetRow(window, view, "Color");
            Assert.False(view.IsMobileSheetOpen);
            Assert.True(view.IsMobileColorPickerOpen);
            Assert.True(view.MobileColorSheetView.IsVisible);
            MobileTestSupport.TouchTapControl(window, view, view.MobileColorSheetView.CloseButton);
            Assert.False(view.IsMobileColorPickerOpen);
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ColorPickerUsesSharedPaletteAppliesTextBackgroundAndResets()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(["hello world"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.4);
            var selection = DocumentSelection.Create(new NodePath(0), 0, 5);
            editor.SetSelection(selection);
            MobileTestSupport.Pump(window);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Color");
            Assert.True(view.IsMobileColorPickerOpen);
            Assert.True(view.MobilePopoverOverlay.IsVisible);
            Assert.True(view.MobileColorSheetView.IsVisible);
            Assert.False(view.MobileLinkEditorView.IsVisible);
            Assert.True(view.IsMobileToolbarVisible);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(selection, editor.Selection);

            var card = MobileTestSupport.PopoverCard(view, view.MobileColorSheetView);
            var cardRect = BlockOverlayTestSupport.ControlRectInView(view, card);
            var toolbarRect = BlockOverlayTestSupport.ControlRectInView(view, view.MobileToolbarView);
            Assert.True(cardRect.Bottom <= toolbarRect.Top + 0.5d);
            Assert.True(cardRect.Left >= 0d);
            Assert.True(cardRect.Right <= view.Bounds.Width + 0.5d);

            Assert.Equal("Text color", AutomationProperties.GetName(view.MobileColorSheetView.TextColorTab));
            Assert.Equal("Background color", AutomationProperties.GetName(view.MobileColorSheetView.BackgroundColorTab));
            Assert.Contains("active", view.MobileColorSheetView.TextColorTab.Classes);
            Assert.Contains("active", view.MobileColorSheetView.DefaultButton.Classes);
            var swatches = MobileTestSupport.ColorSwatches(view);
            Assert.Equal(8, swatches.Count);
            Assert.Equal(
                ["Gray text color", "Brown text color", "Yellow text color", "Green text color",
                 "Blue text color", "Purple text color", "Pink text color", "Red text color"],
                swatches.Select(button => AutomationProperties.GetName(button)));
            Assert.All(swatches, button =>
            {
                Assert.InRange(button.Bounds.Width, 40d, 46d);
                Assert.InRange(button.Bounds.Height, 40d, 46d);
                Assert.NotNull(button.GetVisualDescendants().OfType<Border>()
                    .Single(border => border.Classes.Contains("mobile-color-swatch-chip")).Background);
            });

            MobileTestSupport.TouchTapControl(window, view, view.MobileColorSheetView.BackgroundColorTab);
            Assert.True(editor.Toolbar.IsBackgroundColorTarget);
            Assert.Contains("active", view.MobileColorSheetView.BackgroundColorTab.Classes);
            Assert.Equal(
                "Blue background color",
                AutomationProperties.GetName(MobileTestSupport.ColorSwatch(view, "Blue background color")));

            MobileTestSupport.TouchTapControl(
                window,
                view,
                MobileTestSupport.ColorSwatch(view, "Blue background color"));

            Assert.False(view.IsMobileColorPickerOpen);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(selection, editor.Selection);
            Assert.Equal("#4D337EA9", editor.GetBackgroundColorAtSelection());
            Assert.True(editor.CanUndo);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Undo");
            Assert.Null(editor.GetBackgroundColorAtSelection());

            editor.SetSelection(selection);
            MobileTestSupport.Pump(window);
            MobileTestSupport.TouchTapToolbarButton(window, view, "Color");
            MobileTestSupport.TouchTapControl(window, view, view.MobileColorSheetView.TextColorTab);
            MobileTestSupport.TouchTapControl(
                window,
                view,
                MobileTestSupport.ColorSwatch(view, "Red text color"));

            Assert.False(view.IsMobileColorPickerOpen);
            Assert.Equal(selection, editor.Selection);
            Assert.Equal("#D44C47", editor.GetTextColorAtSelection());
            Assert.True(view.Surface.IsFocused);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Color");
            MobileTestSupport.TouchTapControl(window, view, view.MobileColorSheetView.DefaultButton);
            Assert.False(view.IsMobileColorPickerOpen);
            Assert.Null(editor.GetTextColorAtSelection());
            Assert.Equal(selection, editor.Selection);
            Assert.True(view.Surface.IsFocused);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Color");
            MobileTestSupport.TouchTapControl(window, view, view.MobileColorSheetView.CloseButton);
            Assert.False(view.IsMobileColorPickerOpen);
            Assert.Equal(selection, editor.Selection);
            Assert.True(view.Surface.IsFocused);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Color");
            MobileTestSupport.TouchTapPoint(window, view, new Point(view.Bounds.Width / 2d, 12d));
            Assert.False(view.IsMobileColorPickerOpen);
            Assert.Equal(selection, editor.Selection);
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ColorPickerAppliesPendingMarkAtCollapsedCaret()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(["hello world"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.4);
            var selection = editor.Selection;
            Assert.NotNull(selection);
            Assert.True(selection!.IsCollapsed);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Color");
            MobileTestSupport.TouchTapControl(
                window,
                view,
                MobileTestSupport.ColorSwatch(view, "Yellow text color"));

            Assert.False(view.IsMobileColorPickerOpen);
            Assert.Equal(selection, editor.Selection);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal("#CB912F", editor.GetTextColorAtSelection());
            Assert.True(editor.IsTextColorActive("#CB912F"));
            Assert.False(editor.CanUndo);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LinkEditorAppliesRemovesValidatesCancelsAndKeepsDesktopPopoverClosed()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(["hello world"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.4);
            var selection = DocumentSelection.Create(new NodePath(0), 0, 5);
            editor.SetSelection(selection);
            MobileTestSupport.Pump(window);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Link");
            Assert.True(view.IsMobileLinkEditorOpen);
            Assert.True(view.MobilePopoverOverlay.IsVisible);
            Assert.True(view.MobileLinkEditorView.IsVisible);
            Assert.False(view.MobileColorSheetView.IsVisible);
            Assert.True(view.MobileLinkEditorView.UrlBox.IsFocused);
            Assert.False(editor.Toolbar.IsLinkEditorOpen);
            Assert.True(view.IsMobileToolbarVisible);
            Assert.Equal(selection, editor.Selection);

            MobileTestSupport.TouchTapControl(window, view, view.MobileLinkEditorView.CancelButton);
            Assert.False(view.IsMobileLinkEditorOpen);
            Assert.False(view.MobileLinkEditorView.IsVisible);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(selection, editor.Selection);
            Assert.Null(FormattingCommands.GetLinkAtSelection(editor.State));

            MobileTestSupport.TouchTapToolbarButton(window, view, "Link");
            view.MobileLinkEditorView.UrlBox.Text = "example.com";
            MobileTestSupport.Pump(window);
            MobileTestSupport.TouchTapControl(window, view, view.MobileLinkEditorView.ApplyButton);

            Assert.False(view.IsMobileLinkEditorOpen);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(selection, editor.Selection);
            Assert.Equal("https://example.com", FormattingCommands.GetLinkAtSelection(editor.State));
            Assert.True(editor.CanUndo);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Link");
            Assert.Equal("https://example.com", view.MobileLinkEditorView.UrlBox.Text);
            Assert.True(view.MobileLinkEditorView.RemoveButton.IsVisible);
            Assert.True(view.MobileLinkEditorView.RemoveButton.IsEnabled);
            MobileTestSupport.TouchTapControl(window, view, view.MobileLinkEditorView.RemoveButton);
            Assert.False(view.IsMobileLinkEditorOpen);
            Assert.Null(FormattingCommands.GetLinkAtSelection(editor.State));
            Assert.Equal(selection, editor.Selection);
            Assert.True(view.Surface.IsFocused);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Link");
            view.MobileLinkEditorView.UrlBox.Text = "not a url";
            MobileTestSupport.Pump(window);
            MobileTestSupport.TouchTapControl(window, view, view.MobileLinkEditorView.ApplyButton);

            Assert.True(view.IsMobileLinkEditorOpen);
            Assert.NotNull(view.MobileLinkEditorView.ErrorText.Text);
            Assert.True(view.MobileLinkEditorView.ErrorText.IsVisible);
            Assert.Equal(
                "Enter a valid http, https, or mailto link.",
                view.MobileLinkEditorView.ErrorText.Text);
            Assert.Equal(selection, editor.Selection);

            InputTestSupport.PressKey(window, Key.Escape);
            MobileTestSupport.Pump(window);
            Assert.False(view.IsMobileLinkEditorOpen);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(selection, editor.Selection);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Link");
            Assert.False(view.MobileLinkEditorView.ErrorText.IsVisible);
            MobileTestSupport.TouchTapControl(window, view, view.MobileLinkEditorView.CancelButton);
            Assert.False(view.IsMobileLinkEditorOpen);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EscapeClosesInsertAndTurnIntoSheetsPreservingFocusAndSelection()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(["alpha"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.3);
            var selection = editor.Selection;
            MobileTestSupport.TouchTapToolbarButton(window, view, "Insert block");
            Assert.True(view.IsMobileSheetOpen);
            InputTestSupport.PressKey(window, Key.Escape);
            MobileTestSupport.Pump(window);
            Assert.False(view.IsMobileSheetOpen);
            Assert.Equal(selection, editor.Selection);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal("alpha", InputTestSupport.TextOf(editor, 0));

            MobileTestSupport.TouchTapToolbarButton(window, view, "Turn into");
            Assert.True(view.IsMobileSheetOpen);
            InputTestSupport.PressKey(window, Key.Escape);
            MobileTestSupport.Pump(window);
            Assert.False(view.IsMobileSheetOpen);
            Assert.Equal(selection, editor.Selection);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal("alpha", InputTestSupport.TextOf(editor, 0));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
