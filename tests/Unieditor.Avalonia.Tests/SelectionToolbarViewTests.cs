using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Toolbar;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class SelectionToolbarViewTests
{
    private static EditorViewModel CreateSelectedEditor(
        string text = "hello world",
        int start = 0,
        int end = 5)
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, text));
        var state = new EditorState(
            document,
            DocumentSelection.Create(new NodePath(0), start, end));
        return new EditorViewModel(state);
    }

    private static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    private static void ClickControl(Window window, Control control)
    {
        Assert.True(control.IsEffectivelyVisible);
        var center = control.TranslatePoint(
            new Point(control.Bounds.Width / 2d, control.Bounds.Height / 2d),
            window);
        Assert.NotNull(center);
        InputTestSupport.Click(window, center.Value);
        Pump(window);
    }

    private static IEnumerable<T> Descendants<T>(Control root)
        where T : Control
    {
        var seen = new HashSet<T>();
        foreach (var item in root.GetLogicalDescendants().OfType<T>())
        {
            if (seen.Add(item))
            {
                yield return item;
            }
        }

        foreach (var item in root.GetVisualDescendants().OfType<T>())
        {
            if (seen.Add(item))
            {
                yield return item;
            }
        }
    }

    private static Popup PopupNamed(Window window, string name)
    {
        return Descendants<Popup>(window).Single(popup => popup.Name == name);
    }

    private static Button ButtonWithClass(Control root, string className)
    {
        return Descendants<Button>(root).Single(button => button.Classes.Contains(className));
    }

    private static ToolbarButton ToolbarButtonWithClass(Control root, string className)
    {
        return Descendants<ToolbarButton>(root).Single(button => button.Classes.Contains(className));
    }

    private static Button PopupButton(Control popupContent, string className)
    {
        return ButtonWithClass(popupContent, className);
    }

    private static ToolbarButton FormatButton(UnieditorView view, string key)
    {
        return view.GetVisualDescendants()
            .OfType<ToolbarButton>()
            .Single(button => button.DataContext is ToolbarItemViewModel item && item.Key == key);
    }

    private static Icon IconOf(Control control)
    {
        return control.GetVisualDescendants().OfType<Icon>().First();
    }

    private static Color BrushColor(IBrush? brush)
    {
        return Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
    }

    private static Color ResourceColor(Window window, string key)
    {
        Assert.True(window.TryFindResource(key, window.ActualThemeVariant, out var value));
        return BrushColor(Assert.IsAssignableFrom<IBrush>(value));
    }

    [AvaloniaFact]
    public void ToolbarComposesCompactDarkIconPillAndTogglesMarks()
    {
        var editor = CreateSelectedEditor();
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            Pump(window);
            var toolbar = view.ToolbarView;
            Assert.True(toolbar.IsVisible);
            Assert.Same(editor.Toolbar, toolbar.Toolbar);
            Assert.Same(editor.Toolbar, toolbar.DataContext);

            var surface = toolbar.GetVisualDescendants()
                .OfType<Border>()
                .Single(border => border.Classes.Contains("toolbar-surface"));
            Assert.Equal(Color.Parse("#FF2C2C2B"), BrushColor(surface.Background));
            Assert.InRange(surface.Bounds.Height, 34d, 37d);
            Assert.Equal(3, toolbar.GetVisualDescendants()
                .OfType<Border>()
                .Count(border => border.Classes.Contains("toolbar-divider")));

            var blockTypeButton = ButtonWithClass(toolbar, "block-type-button");
            var linkButton = ButtonWithClass(toolbar, "link-button");
            var colorButton = ButtonWithClass(toolbar, "color-button");
            Assert.Equal("Turn into", AutomationProperties.GetName(blockTypeButton));
            Assert.Equal("Turn into", ToolTip.GetTip(blockTypeButton));
            Assert.Equal("Link", AutomationProperties.GetName(linkButton));
            Assert.Contains("Ctrl+K", ToolTip.GetTip(linkButton) as string);
            Assert.Equal("Text color", AutomationProperties.GetName(colorButton));
            Assert.Equal("Text color", ToolTip.GetTip(colorButton));
            Assert.Equal("turn-into", IconOf(blockTypeButton).IconKey);
            Assert.Equal("link", IconOf(linkButton).IconKey);
            Assert.Equal("color", IconOf(colorButton).IconKey);

            var expectedFormatKeys = new Dictionary<string, (string Label, string IconKey, string Shortcut)>
            {
                ["bold"] = ("Bold", "bold", "Ctrl+B"),
                ["italic"] = ("Italic", "italic", "Ctrl+I"),
                ["underline"] = ("Underline", "underline", "Ctrl+U"),
                ["strikethrough"] = ("Strikethrough", "strikethrough", "Ctrl+Shift+X"),
                ["code"] = ("Inline code", "code-inline", "Ctrl+E"),
            };
            foreach (var (key, expected) in expectedFormatKeys)
            {
                var button = FormatButton(view, key);
                Assert.Equal(expected.Label, AutomationProperties.GetName(button));
                Assert.Contains(expected.Shortcut, ToolTip.GetTip(button) as string);
                var icon = IconOf(button);
                Assert.Equal(expected.IconKey, icon.IconKey);
                Assert.NotNull(icon.ResolvedGeometry);
                Assert.True(icon.Bounds.Width > 0d && icon.Bounds.Height > 0d);
                Assert.Equal(30d, button.Bounds.Width, 1);
                Assert.Equal(30d, button.Bounds.Height, 1);
                Assert.DoesNotContain("active", button.Classes);
            }

            foreach (var icon in new[]
                     {
                         IconOf(blockTypeButton),
                         IconOf(linkButton),
                         IconOf(colorButton),
                     })
            {
                Assert.NotNull(icon.ResolvedGeometry);
            }

            var boldButton = FormatButton(view, "bold");
            clickAndAssertBold(window, editor, view, boldButton, expectedActive: true);
            Assert.Equal(
                Color.Parse("#FF8AB4F8"),
                BrushColor(boldButton.Foreground));

            clickAndAssertBold(window, editor, view, boldButton, expectedActive: false);
            Assert.Equal(
                Color.Parse("#FFF0EFED"),
                BrushColor(boldButton.Foreground));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    private static void clickAndAssertBold(
        Window window,
        EditorViewModel editor,
        UnieditorView view,
        ToolbarButton boldButton,
        bool expectedActive)
    {
        ClickControl(window, boldButton);
        var boldItem = editor.Toolbar.FormatItems.Single(item => item.Key == "bold");
        Assert.Equal(expectedActive, boldItem.IsActive);
        Assert.Equal(expectedActive, boldButton.IsActive);
        Assert.Equal(expectedActive, FormattingCommands.IsBoldActive(editor.State));
        if (expectedActive)
        {
            Assert.Contains("active", boldButton.Classes);
        }
        else
        {
            Assert.DoesNotContain("active", boldButton.Classes);
        }

        Assert.True(editor.Toolbar.IsVisible);
    }

    [AvaloniaFact]
    public void HoverStylesUseToolbarHoverToken()
    {
        var editor = CreateSelectedEditor();
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            Pump(window);
            var boldButton = FormatButton(view, "bold");
            var center = boldButton.TranslatePoint(
                new Point(boldButton.Bounds.Width / 2d, boldButton.Bounds.Height / 2d),
                window);
            Assert.NotNull(center);

            window.MouseMove(center.Value, RawInputModifiers.None);
            Pump(window);
            Assert.Equal(Color.Parse("#14FFFFFF"), BrushColor(boldButton.Background));

            var outside = new Point(5, 5);
            window.MouseMove(outside, RawInputModifiers.None);
            Pump(window);
            Assert.Equal(Color.Parse("#00000000"), BrushColor(boldButton.Background));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void BlockTypePopoverOpensWithAllConvertibleBlocksAndConverts()
    {
        var editor = CreateSelectedEditor();
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            Pump(window);
            var blockTypeButton = ToolbarButtonWithClass(view.ToolbarView, "block-type-button");
            var popup = PopupNamed(window, "BlockTypePopover");
            Assert.False(popup.IsOpen);
            Assert.Same(blockTypeButton, popup.PlacementTarget);
            Assert.Equal(PlacementMode.BottomEdgeAlignedLeft, popup.Placement);

            ClickControl(window, blockTypeButton);

            Assert.True(editor.Toolbar.IsBlockTypePickerOpen);
            Assert.True(popup.IsOpen);
            Assert.True(view.Surface.IsFocused);
            Assert.True(editor.Toolbar.IsVisible);
            Assert.NotNull(popup.Child);
            var rows = Descendants<Button>(popup.Child)
                .Where(button => button.DataContext is BlockTypeItemViewModel)
                .ToList();
            Assert.Equal(10, rows.Count);
            Assert.Equal(
                [
                    "paragraph",
                    "heading1",
                    "heading2",
                    "heading3",
                    "bulleted",
                    "numbered",
                    "todo",
                    "quote",
                    "callout",
                    "code",
                ],
                rows.Select(button => ((BlockTypeItemViewModel)button.DataContext!).Key));
            Assert.Equal(
                ["text", "heading1", "heading2", "heading3", "bulleted", "numbered", "todo", "quote", "callout", "code"],
                rows.Select(button => ((BlockTypeItemViewModel)button.DataContext!).IconKey));
            Assert.All(rows, button =>
            {
                var item = (BlockTypeItemViewModel)button.DataContext!;
                Assert.Equal(item.Label, AutomationProperties.GetName(button));
                Assert.Equal(item.Label, ToolTip.GetTip(button));
                var icon = IconOf(button);
                Assert.Equal(item.IconKey, icon.IconKey);
                Assert.NotNull(icon.ResolvedGeometry);
                var check = button.GetVisualDescendants()
                    .OfType<Icon>()
                    .Single(candidate => candidate.Classes.Contains("menu-check"));
                Assert.Equal(item.IsActive, check.IsVisible);
            });
            Assert.Contains("active", rows.Single(button =>
                ((BlockTypeItemViewModel)button.DataContext!).Key == "paragraph").Classes);
            Assert.Contains("Callout", rows.Select(button => ((BlockTypeItemViewModel)button.DataContext!).Label));
            Assert.Contains("Code block", rows.Select(button => ((BlockTypeItemViewModel)button.DataContext!).Label));

            var heading2Button = rows.Single(button =>
                ((BlockTypeItemViewModel)button.DataContext!).Key == "heading2");
            ClickControl(window, heading2Button);

            var node = editor.State.Document.Root.Children[0];
            Assert.Equal(BlockTypes.Heading, node.Type);
            Assert.Equal(2, node.Attributes.GetInt(AttributeKeys.Level));
            Assert.False(editor.Toolbar.IsBlockTypePickerOpen);
            Assert.False(popup.IsOpen);
            Assert.True(view.Surface.IsFocused);
            Assert.True(editor.Toolbar.IsVisible);
            Assert.True(editor.Toolbar.BlockTypes.Single(item => item.Key == "heading2").IsActive);

            ClickControl(window, blockTypeButton);
            Assert.True(editor.Toolbar.IsBlockTypePickerOpen);
            ClickControl(window, PopupRow(popup, "callout"));
            Assert.Equal(BlockTypes.Callout, editor.State.Document.Root.Children[0].Type);
            Assert.False(popup.IsOpen);

            var selectionBefore = editor.State.Selection;
            ClickControl(window, blockTypeButton);
            Assert.True(popup.IsOpen);
            editor.SetSelection(DocumentSelection.Create(new NodePath(0), 1, 4));
            Pump(window);
            Assert.False(editor.Toolbar.IsBlockTypePickerOpen);
            Assert.False(popup.IsOpen);
            Assert.NotEqual(selectionBefore, editor.State.Selection);

            ClickControl(window, blockTypeButton);
            Assert.True(popup.IsOpen);
            ClickControl(window, PopupRow(popup, "code"));
            Assert.Equal(BlockTypes.Code, editor.State.Document.Root.Children[0].Type);
            Assert.False(popup.IsOpen);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    private static Button PopupRow(Popup popup, string key)
    {
        Assert.NotNull(popup.Child);
        return Descendants<Button>(popup.Child)
            .Single(button =>
                button.DataContext is BlockTypeItemViewModel item &&
                item.Key == key);
    }

    [AvaloniaFact]
    public void LinkPopoverAppliesRemovesCancelsAndReportsErrors()
    {
        var editor = CreateSelectedEditor();
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            Pump(window);
            var linkButton = ToolbarButtonWithClass(view.ToolbarView, "link-button");
            var popup = PopupNamed(window, "LinkPopover");
            Assert.False(popup.IsOpen);
            Assert.Same(linkButton, popup.PlacementTarget);
            Assert.Equal(PlacementMode.BottomEdgeAlignedLeft, popup.Placement);

            ClickControl(window, linkButton);

            Assert.True(editor.Toolbar.IsLinkEditorOpen);
            Assert.True(popup.IsOpen);
            Assert.NotNull(popup.Child);
            Assert.Contains("link-popover", popup.Child.Classes);
            var toolbarSurface = view.ToolbarView.GetVisualDescendants()
                .OfType<Border>()
                .Single(border => border.Classes.Contains("toolbar-surface"));
            Assert.Empty(toolbarSurface.GetVisualDescendants().OfType<TextBox>());
            Assert.DoesNotContain(
                view.ToolbarView.GetVisualDescendants().OfType<Border>(),
                border => border.Classes.Contains("toolbar-link-editor"));

            var textBox = Assert.Single(Descendants<TextBox>(popup.Child));
            var applyButton = PopupButton(popup.Child, "apply-link-button");
            var removeButton = PopupButton(popup.Child, "remove-link-button");
            var cancelButton = PopupButton(popup.Child, "cancel-link-button");
            var errorText = Assert.Single(
                Descendants<TextBlock>(popup.Child),
                text => text.Classes.Contains("toolbar-link-error"));
            Assert.True(textBox.IsFocused);
            Assert.Equal("Link URL", AutomationProperties.GetName(textBox));
            Assert.Equal("Apply link", AutomationProperties.GetName(applyButton));
            Assert.Equal("Remove link", AutomationProperties.GetName(removeButton));
            Assert.Equal("Cancel link editing", AutomationProperties.GetName(cancelButton));
            Assert.False(removeButton.IsVisible);
            Assert.False(errorText.IsVisible);

            var selectionBefore = editor.State.Selection;
            textBox.Text = "example.com";
            Assert.Equal("example.com", editor.Toolbar.LinkUrl);
            ClickControl(window, applyButton);

            Assert.False(editor.Toolbar.IsLinkEditorOpen);
            Assert.False(popup.IsOpen);
            Assert.Equal("https://example.com", editor.Toolbar.LinkUrl);
            Assert.Equal("https://example.com", FormattingCommands.GetLinkAtSelection(editor.State));
            Assert.Equal(selectionBefore, editor.State.Selection);
            Assert.True(editor.Toolbar.IsVisible);
            Assert.True(view.Surface.IsFocused);

            ClickControl(window, linkButton);
            Assert.True(popup.IsOpen);
            Assert.True(textBox.IsFocused);
            Assert.True(removeButton.IsVisible);
            Assert.True(removeButton.IsEnabled);
            Assert.True(editor.Toolbar.CanRemoveLink);

            ClickControl(window, removeButton);

            Assert.False(popup.IsOpen);
            Assert.Null(FormattingCommands.GetLinkAtSelection(editor.State));
            Assert.True(view.Surface.IsFocused);

            ClickControl(window, linkButton);
            textBox.Text = "not a url";
            ClickControl(window, applyButton);

            Assert.True(editor.Toolbar.IsLinkEditorOpen);
            Assert.True(popup.IsOpen);
            Assert.NotNull(editor.Toolbar.LinkError);
            Assert.True(errorText.IsVisible);
            Assert.Equal(editor.Toolbar.LinkError, errorText.Text);
            Assert.Null(FormattingCommands.GetLinkAtSelection(editor.State));

            ClickControl(window, cancelButton);

            Assert.False(editor.Toolbar.IsLinkEditorOpen);
            Assert.False(popup.IsOpen);
            Assert.Null(editor.Toolbar.LinkError);
            Assert.False(errorText.IsVisible);
            Assert.True(view.Surface.IsFocused);

            ClickControl(window, linkButton);
            editor.SetSelection(DocumentSelection.Create(new NodePath(0), 1, 4));
            Pump(window);
            Assert.False(editor.Toolbar.IsLinkEditorOpen);
            Assert.False(popup.IsOpen);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LinkPopoverKeyboardShortcutsApplyAndCancel()
    {
        var editor = CreateSelectedEditor();
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            Pump(window);
            var linkButton = ToolbarButtonWithClass(view.ToolbarView, "link-button");
            var popup = PopupNamed(window, "LinkPopover");
            ClickControl(window, linkButton);
            Assert.NotNull(popup.Child);
            var textBox = Assert.Single(Descendants<TextBox>(popup.Child));
            Assert.True(textBox.Focus());
            textBox.Text = "example.com";

            InputTestSupport.PressKey(window, Key.Enter);
            Pump(window);

            Assert.False(editor.Toolbar.IsLinkEditorOpen);
            Assert.False(popup.IsOpen);
            Assert.Equal("https://example.com", FormattingCommands.GetLinkAtSelection(editor.State));
            Assert.True(view.Surface.IsFocused);

            ClickControl(window, linkButton);
            Assert.True(textBox.Focus());
            textBox.Text = "not a url";
            InputTestSupport.PressKey(window, Key.Enter);
            Pump(window);
            Assert.True(editor.Toolbar.IsLinkEditorOpen);
            Assert.True(popup.IsOpen);
            Assert.NotNull(editor.Toolbar.LinkError);

            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);
            Assert.False(editor.Toolbar.IsLinkEditorOpen);
            Assert.False(popup.IsOpen);
            Assert.Null(editor.Toolbar.LinkError);
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CtrlAndMetaKOpenLinkPopover()
    {
        var editor = CreateSelectedEditor();
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            Pump(window);
            InputTestSupport.FocusSurface(view.Surface);
            var selection = editor.Selection;
            Assert.NotNull(selection);

            foreach (var modifiers in new[] { RawInputModifiers.Control, RawInputModifiers.Meta })
            {
                InputTestSupport.PressKey(window, Key.K, modifiers);
                Pump(window);
                Assert.True(editor.Toolbar.IsLinkEditorOpen);
                var linkPopup = PopupNamed(window, "LinkPopover");
                Assert.True(linkPopup.IsOpen);
                Assert.NotNull(linkPopup.Child);
                var linkInput = Assert.Single(Descendants<TextBox>(linkPopup.Child));
                Assert.True(linkInput.IsFocused);

                InputTestSupport.PressKey(window, Key.Escape);
                Pump(window);
                Assert.False(editor.Toolbar.IsLinkEditorOpen);
                Assert.False(linkPopup.IsOpen);
                Assert.Equal(selection, editor.Selection);
                Assert.True(view.Surface.IsFocused);
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LinkPopoverInputUsesOverlaySurfaceTokens()
    {
        var editor = CreateSelectedEditor();
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            Pump(window);
            editor.Toolbar.OpenLinkEditorCommand.Execute(null);
            Pump(window);
            var linkPopup = PopupNamed(window, "LinkPopover");
            Assert.True(linkPopup.IsOpen);
            Assert.NotNull(linkPopup.Child);
            var linkInput = Assert.Single(Descendants<TextBox>(linkPopup.Child));
            Assert.True(linkInput.Focus());
            Pump(window);
            var inputBorder = Assert.Single(
                linkInput.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_BorderElement");
            Assert.Equal(Color.Parse("#FFF9F8F7"), BrushColor(inputBorder.Background));
            Assert.Equal(Color.Parse("#FFE6E5E3"), BrushColor(inputBorder.BorderBrush));
            Assert.Equal(1d, inputBorder.BorderThickness.Top, precision: 1);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EscapeClosesToolbarPopoversWithoutClearingSelection()
    {
        var editor = CreateSelectedEditor();
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            Pump(window);
            InputTestSupport.FocusSurface(view.Surface);
            var selection = editor.Selection;
            Assert.NotNull(selection);

            editor.Toolbar.OpenColorMenuCommand.Execute(null);
            Pump(window);
            var colorPopup = PopupNamed(window, "ColorPopover");
            Assert.True(colorPopup.IsOpen);
            Assert.True(view.Surface.IsFocused);
            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);
            Assert.False(colorPopup.IsOpen);
            Assert.False(editor.Toolbar.IsColorMenuOpen);
            Assert.Equal(selection, editor.Selection);
            Assert.True(view.Surface.IsFocused);

            editor.Toolbar.OpenBlockTypePickerCommand.Execute(null);
            Pump(window);
            var blockPopup = PopupNamed(window, "BlockTypePopover");
            Assert.True(blockPopup.IsOpen);
            Assert.True(view.Surface.IsFocused);
            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);
            Assert.False(blockPopup.IsOpen);
            Assert.False(editor.Toolbar.IsBlockTypePickerOpen);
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
    public void ColorPopoverSwitchesTargetsAppliesResetsAndCloses()
    {
        var editor = CreateSelectedEditor();
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            Pump(window);
            var colorButton = ToolbarButtonWithClass(view.ToolbarView, "color-button");
            var popup = PopupNamed(window, "ColorPopover");
            Assert.False(popup.IsOpen);
            Assert.Same(colorButton, popup.PlacementTarget);
            Assert.Equal(PlacementMode.BottomEdgeAlignedLeft, popup.Placement);

            ClickControl(window, colorButton);

            Assert.True(editor.Toolbar.IsColorMenuOpen);
            Assert.True(popup.IsOpen);
            Assert.True(view.Surface.IsFocused);
            Assert.True(editor.Toolbar.IsVisible);
            Assert.NotNull(popup.Child);
            Assert.Contains("color-popover", popup.Child.Classes);
            var textTab = Descendants<Button>(popup.Child)
                .Single(button => button.Classes.Contains("color-tab") &&
                    Assert.IsType<string>(button.Content) == "Text color");
            var tabs = Descendants<Button>(popup.Child)
                .Where(button => button.Classes.Contains("color-tab"))
                .ToList();
            Assert.Equal(2, tabs.Count);
            var backgroundTab = tabs.Single(button =>
                Assert.IsType<string>(button.Content) == "Background");
            Assert.Contains("active", textTab.Classes);
            Assert.DoesNotContain("active", backgroundTab.Classes);

            var swatches = Descendants<Button>(popup.Child)
                .Where(button => button.DataContext is ColorSwatchViewModel)
                .ToList();
            Assert.Equal(8, swatches.Count);
            Assert.All(swatches, button =>
            {
                var swatch = (ColorSwatchViewModel)button.DataContext!;
                Assert.Equal(swatch.AccessibleName, AutomationProperties.GetName(button));
                Assert.Equal(swatch.Label, ToolTip.GetTip(button));
                var chip = button.GetVisualDescendants()
                    .OfType<Border>()
                    .Single(border => border.Classes.Contains("color-swatch-chip"));
                var chipColor = BrushColor(chip.Background);
                Assert.Equal(Color.Parse(swatch.TextColor), chipColor);
                var check = button.GetVisualDescendants()
                    .OfType<Border>()
                    .Single(border => border.Classes.Contains("color-swatch-check"));
                Assert.False(check.IsVisible);
            });
            var resetButton = PopupButton(popup.Child, "color-reset-button");
            Assert.Equal("Default color", AutomationProperties.GetName(resetButton));
            Assert.Contains("active", resetButton.Classes);
            Assert.True(resetButton.GetVisualDescendants()
                .OfType<Icon>()
                .Single(icon => icon.Classes.Contains("menu-check"))
                .IsVisible);

            var selectionBefore = editor.State.Selection;
            var blueButton = swatches.Single(button =>
                ((ColorSwatchViewModel)button.DataContext!).Key == "blue");
            var blue = (ColorSwatchViewModel)blueButton.DataContext!;
            ClickControl(window, blueButton);

            Assert.False(editor.Toolbar.IsColorMenuOpen);
            Assert.False(popup.IsOpen);
            Assert.Equal(blue.TextColor, editor.GetTextColorAtSelection());
            Assert.Equal(selectionBefore, editor.State.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.True(editor.Toolbar.IsVisible);
            Assert.True(view.Surface.IsFocused);
            Assert.True(colorButton.IsActive);
            Assert.Contains("active", colorButton.Classes);

            ClickControl(window, colorButton);

            Assert.True(popup.IsOpen);
            Assert.True(editor.Toolbar.IsTextColorTarget);
            Assert.Contains("active", blueButton.Classes);
            Assert.True(blueButton.GetVisualDescendants()
                .OfType<Border>()
                .Single(border => border.Classes.Contains("color-swatch-check"))
                .IsVisible);
            Assert.DoesNotContain("active", resetButton.Classes);

            var backgroundTextTab = Descendants<Button>(popup.Child)
                .Single(button => button.Classes.Contains("color-tab") &&
                    Assert.IsType<string>(button.Content) == "Background");
            ClickControl(window, backgroundTextTab);

            Assert.True(editor.Toolbar.IsBackgroundColorTarget);
            Assert.Contains("active", backgroundTextTab.Classes);
            Assert.DoesNotContain("active", tabs.Single(button =>
                Assert.IsType<string>(button.Content) == "Text color").Classes);
            Assert.All(swatches, button =>
            {
                var swatch = (ColorSwatchViewModel)button.DataContext!;
                var chip = button.GetVisualDescendants()
                    .OfType<Border>()
                    .Single(border => border.Classes.Contains("color-swatch-chip"));
                Assert.Equal(Color.Parse(swatch.BackgroundColor), BrushColor(chip.Background));
            });
            Assert.Contains("active", resetButton.Classes);

            var yellowButton = swatches.Single(button =>
                ((ColorSwatchViewModel)button.DataContext!).Key == "yellow");
            var yellow = (ColorSwatchViewModel)yellowButton.DataContext!;
            ClickControl(window, yellowButton);

            Assert.False(popup.IsOpen);
            Assert.Equal(yellow.BackgroundColor, editor.GetBackgroundColorAtSelection());
            Assert.Equal(blue.TextColor, editor.GetTextColorAtSelection());
            Assert.Equal(selectionBefore, editor.State.Selection);
            Assert.Equal(2, editor.State.History.UndoCount);
            Assert.True(colorButton.IsActive);
            Assert.True(editor.Toolbar.IsVisible);

            ClickControl(window, colorButton);

            Assert.True(popup.IsOpen);
            Assert.True(editor.Toolbar.IsBackgroundColorTarget);
            Assert.Contains("active", yellowButton.Classes);
            Assert.DoesNotContain("active", resetButton.Classes);

            ClickControl(window, resetButton);

            Assert.False(popup.IsOpen);
            Assert.Null(editor.GetBackgroundColorAtSelection());
            Assert.Equal(blue.TextColor, editor.GetTextColorAtSelection());
            Assert.Equal(3, editor.State.History.UndoCount);
            Assert.True(editor.Toolbar.IsVisible);

            ClickControl(window, colorButton);
            Assert.True(popup.IsOpen);
            Assert.Contains("active", resetButton.Classes);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ColorPopoverReflectsMixedAndCurrentSelectionState()
    {
        var editor = CreateMixedColorEditor();
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            Pump(window);
            var colorButton = ToolbarButtonWithClass(view.ToolbarView, "color-button");
            var popup = PopupNamed(window, "ColorPopover");
            ClickControl(window, colorButton);
            Assert.NotNull(popup.Child);
            var swatches = Descendants<Button>(popup.Child)
                .Where(button => button.DataContext is ColorSwatchViewModel)
                .ToList();
            var resetButton = PopupButton(popup.Child, "color-reset-button");

            Assert.True(editor.Toolbar.IsColorActive);
            Assert.All(swatches, button => Assert.DoesNotContain("active", button.Classes));
            Assert.DoesNotContain("active", resetButton.Classes);

            editor.SetSelection(DocumentSelection.Create(new NodePath(0), 0, 2));
            Pump(window);
            Assert.False(popup.IsOpen);
            ClickControl(window, colorButton);
            Assert.True(popup.IsOpen);

            var redButton = swatches.Single(button =>
                ((ColorSwatchViewModel)button.DataContext!).Key == "red");
            Assert.Contains("active", redButton.Classes);
            Assert.True(redButton.GetVisualDescendants()
                .OfType<Border>()
                .Single(border => border.Classes.Contains("color-swatch-check"))
                .IsVisible);
            Assert.DoesNotContain("active", resetButton.Classes);

            editor.SetSelection(DocumentSelection.Create(new NodePath(0), 2, 4));
            Pump(window);
            Assert.False(popup.IsOpen);
            ClickControl(window, colorButton);
            Assert.True(popup.IsOpen);

            Assert.All(swatches, button => Assert.DoesNotContain("active", button.Classes));
            Assert.Contains("active", resetButton.Classes);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    private static EditorViewModel CreateMixedColorEditor()
    {
        var node = BlockTestSupport.RichTextBlock(
            BlockTypes.Paragraph,
            new TextDelta(
                new TextInsert("ab", BlockTestSupport.Attrs((InlineKeys.FontColor, "#D44C47"))),
                new TextInsert("cd"),
                new TextInsert("ef", BlockTestSupport.Attrs((InlineKeys.FontColor, "#337EA9")))));
        var document = BlockTestSupport.Page(node);
        var state = new EditorState(
            document,
            DocumentSelection.Create(new NodePath(0), 0, 6));
        return new EditorViewModel(state);
    }

    [AvaloniaFact]
    public void PopoverSurfaceAndToolbarTokensCanBeOverriddenAtRuntime()
    {
        var editor = CreateSelectedEditor();
        var overrides = new ResourceDictionary
        {
            ["UnieditorToolbarSurfaceBrush"] = new SolidColorBrush(Color.Parse("#FF00AA00")),
            ["UnieditorToolbarForegroundBrush"] = new SolidColorBrush(Color.Parse("#FFAA5500")),
            ["UnieditorToolbarActiveForegroundBrush"] = new SolidColorBrush(Color.Parse("#FF0000FF")),
            ["UnieditorToolbarHoverBrush"] = new SolidColorBrush(Color.Parse("#FFFFFF00")),
            ["UnieditorToolbarSeparatorBrush"] = new SolidColorBrush(Color.Parse("#FF123456")),
            ["UnieditorOverlaySurfaceBrush"] = new SolidColorBrush(Color.Parse("#FFFF00FF")),
            ["UnieditorOverlayTextBrush"] = new SolidColorBrush(Color.Parse("#FF00FFFF")),
            ["UnieditorColorPopoverWidth"] = 240d,
        };
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, overrides: overrides);
        try
        {
            Pump(window);
            var surface = view.ToolbarView.GetVisualDescendants()
                .OfType<Border>()
                .Single(border => border.Classes.Contains("toolbar-surface"));
            Assert.Equal(Color.Parse("#FF00AA00"), BrushColor(surface.Background));
            var divider = view.ToolbarView.GetVisualDescendants()
                .OfType<Border>()
                .First(border => border.Classes.Contains("toolbar-divider"));
            Assert.Equal(Color.Parse("#FF123456"), BrushColor(divider.Background));
            Assert.Equal(1d, divider.Width, 1);

            var boldButton = FormatButton(view, "bold");
            Assert.Equal(Color.Parse("#FFAA5500"), BrushColor(boldButton.Foreground));
            ClickControl(window, boldButton);
            Assert.Equal(Color.Parse("#FF0000FF"), BrushColor(boldButton.Foreground));

            var center = boldButton.TranslatePoint(
                new Point(boldButton.Bounds.Width / 2d, boldButton.Bounds.Height / 2d),
                window);
            Assert.NotNull(center);
            window.MouseMove(center.Value, RawInputModifiers.None);
            Pump(window);
            Assert.Equal(Color.Parse("#FFFFFF00"), BrushColor(boldButton.Background));

            var colorButton = ToolbarButtonWithClass(view.ToolbarView, "color-button");
            ClickControl(window, colorButton);
            var popup = PopupNamed(window, "ColorPopover");
            Assert.NotNull(popup.Child);
            var popoverBorder = Assert.IsAssignableFrom<Border>(popup.Child);
            Assert.Equal(Color.Parse("#FFFF00FF"), BrushColor(popoverBorder.Background));
            Assert.Equal(240d, popoverBorder.Width, 1);
            var resetLabel = Descendants<TextBlock>(popup.Child)
                .Single(text => text.Classes.Contains("menu-label"));
            Assert.Equal(Color.Parse("#FF00FFFF"), BrushColor(resetLabel.Foreground));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void FrameCaptureSmokeWithPopoverOpen()
    {
        var editor = CreateSelectedEditor();
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            Pump(window);
            ClickControl(window, ToolbarButtonWithClass(view.ToolbarView, "block-type-button"));
            Assert.True(editor.Toolbar.IsBlockTypePickerOpen);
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
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ViewWorksWithPlainDataContextInsteadOfToolbarProperty()
    {
        var editor = CreateSelectedEditor();
        var view = new SelectionToolbarView { DataContext = editor.Toolbar };
        var window = new Window
        {
            Width = 800,
            Height = 600,
            RequestedThemeVariant = ThemeVariant.Light,
        };
        TestThemeSupport.ApplyTheme(window);
        window.Content = view;
        window.Show();
        view.UpdateLayout();
        try
        {
            Assert.Null(view.Toolbar);
            Assert.Same(editor.Toolbar, view.DataContext);
            Assert.True(view.IsVisible);
            Assert.Equal(
                5,
                view.GetVisualDescendants()
                    .OfType<ToolbarButton>()
                    .Count(button => button.DataContext is ToolbarItemViewModel));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
