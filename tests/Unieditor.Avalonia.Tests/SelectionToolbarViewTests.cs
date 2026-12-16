using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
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

    private static void ClickControl(Window window, Control control)
    {
        Assert.True(control.IsEffectivelyVisible);
        var center = control.TranslatePoint(
            new Point(control.Bounds.Width / 2d, control.Bounds.Height / 2d),
            window);
        Assert.NotNull(center);
        InputTestSupport.Click(window, center.Value);
        window.UpdateLayout();
    }

    private static ToolbarButton FormatButton(UnieditorView view, string key)
    {
        return view.GetVisualDescendants()
            .OfType<ToolbarButton>()
            .Single(button => button.DataContext is ToolbarItemViewModel item && item.Key == key);
    }

    private static ToolbarButton BlockTypeItemButton(UnieditorView view, string key)
    {
        return view.GetVisualDescendants()
            .OfType<ToolbarButton>()
            .Single(button => button.DataContext is BlockTypeItemViewModel item && item.Key == key);
    }

    private static ToolbarButton ButtonWithClass(UnieditorView view, string className)
    {
        return view.GetVisualDescendants()
            .OfType<ToolbarButton>()
            .Single(button => button.Classes.Contains(className));
    }

    [AvaloniaFact]
    public void ToolbarComposesSemanticFormatButtonsAndTogglesDocumentState()
    {
        var editor = CreateSelectedEditor();
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            var toolbar = view.ToolbarView;
            Assert.True(toolbar.IsVisible);
            Assert.Same(editor.Toolbar, toolbar.Toolbar);
            Assert.Same(editor.Toolbar, toolbar.DataContext);

            var boldButton = FormatButton(view, "bold");
            var italicButton = FormatButton(view, "italic");
            var underlineButton = FormatButton(view, "underline");
            var strikethroughButton = FormatButton(view, "strikethrough");
            var codeButton = FormatButton(view, "code");

            Assert.Equal("B", boldButton.Content);
            Assert.Equal("I", italicButton.Content);
            Assert.Equal("U", underlineButton.Content);
            Assert.Equal("S", strikethroughButton.Content);
            Assert.Equal("</>", codeButton.Content);

            var formatButtons = new[]
            {
                (boldButton, "Bold"),
                (italicButton, "Italic"),
                (underlineButton, "Underline"),
                (strikethroughButton, "Strikethrough"),
                (codeButton, "Inline code"),
            };
            foreach (var (button, label) in formatButtons)
            {
                Assert.Equal(label, AutomationProperties.GetName(button));
                Assert.False(string.IsNullOrWhiteSpace(ToolTip.GetTip(button) as string));
                Assert.DoesNotContain("active", button.Classes);
            }

            ClickControl(window, boldButton);

            var boldItem = editor.Toolbar.FormatItems.Single(item => item.Key == "bold");
            Assert.True(boldItem.IsActive);
            Assert.True(boldButton.IsActive);
            Assert.Contains("active", boldButton.Classes);
            Assert.True(FormattingCommands.IsBoldActive(editor.State));

            ClickControl(window, boldButton);

            Assert.False(boldItem.IsActive);
            Assert.False(boldButton.IsActive);
            Assert.DoesNotContain("active", boldButton.Classes);
            Assert.False(FormattingCommands.IsBoldActive(editor.State));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void BlockTypePickerOpensInvokesItemCommandAndCloses()
    {
        var editor = CreateSelectedEditor();
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            var pickerButton = ButtonWithClass(view, "block-type-button");
            var picker = view.GetVisualDescendants()
                .OfType<Border>()
                .Single(border => border.Classes.Contains("toolbar-block-picker"));
            Assert.False(picker.IsVisible);

            ClickControl(window, pickerButton);

            Assert.True(view.ToolbarView.IsBlockTypePickerOpen);
            Assert.True(picker.IsVisible);

            var heading2Button = BlockTypeItemButton(view, "heading2");
            ClickControl(window, heading2Button);

            var node = editor.State.Document.Root.Children[0];
            Assert.Equal(BlockTypes.Heading, node.Type);
            Assert.Equal(2, node.Attributes.GetInt(AttributeKeys.Level));
            Assert.False(view.ToolbarView.IsBlockTypePickerOpen);
            Assert.False(picker.IsVisible);

            var heading2Item = editor.Toolbar.BlockTypes.Single(item => item.Key == "heading2");
            Assert.True(heading2Item.IsActive);
            Assert.True(heading2Button.IsActive);
            Assert.Contains("active", heading2Button.Classes);
            Assert.False(picker.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LinkEditorAppliesRemovesAndCancelsThroughCompiledBindings()
    {
        var editor = CreateSelectedEditor();
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            var linkButton = ButtonWithClass(view, "link-button");
            ClickControl(window, linkButton);

            Assert.True(editor.Toolbar.IsLinkEditorOpen);
            var editorPanel = view.GetVisualDescendants()
                .OfType<Border>()
                .Single(border => border.Classes.Contains("toolbar-link-editor"));
            Assert.True(editorPanel.IsVisible);

            var textBox = view.GetVisualDescendants()
                .OfType<TextBox>()
                .Single(box => box.Classes.Contains("toolbar-link-input"));
            var applyButton = ButtonWithClass(view, "apply-link-button");
            var removeButton = ButtonWithClass(view, "remove-link-button");
            var cancelButton = ButtonWithClass(view, "cancel-link-button");
            var errorText = view.GetVisualDescendants()
                .OfType<TextBlock>()
                .Single(text => text.Classes.Contains("toolbar-link-error"));

            Assert.False(removeButton.IsVisible);
            Assert.False(errorText.IsVisible);

            textBox.Text = "example.com";
            Assert.Equal("example.com", editor.Toolbar.LinkUrl);
            ClickControl(window, applyButton);

            Assert.False(editor.Toolbar.IsLinkEditorOpen);
            Assert.False(editorPanel.IsVisible);
            Assert.Equal("https://example.com", editor.Toolbar.LinkUrl);
            Assert.Equal("https://example.com", FormattingCommands.GetLinkAtSelection(editor.State));

            ClickControl(window, linkButton);
            Assert.True(editor.Toolbar.IsLinkEditorOpen);
            Assert.True(removeButton.IsVisible);
            Assert.True(removeButton.IsEnabled);
            Assert.True(editor.Toolbar.CanRemoveLink);

            ClickControl(window, removeButton);

            Assert.False(editor.Toolbar.IsLinkEditorOpen);
            Assert.Null(FormattingCommands.GetLinkAtSelection(editor.State));

            ClickControl(window, linkButton);
            textBox.Text = "not a url";
            ClickControl(window, applyButton);

            Assert.True(editor.Toolbar.IsLinkEditorOpen);
            Assert.True(editorPanel.IsVisible);
            Assert.NotNull(editor.Toolbar.LinkError);
            Assert.True(errorText.IsVisible);
            Assert.Equal(editor.Toolbar.LinkError, errorText.Text);
            Assert.Null(FormattingCommands.GetLinkAtSelection(editor.State));

            ClickControl(window, cancelButton);

            Assert.False(editor.Toolbar.IsLinkEditorOpen);
            Assert.False(editorPanel.IsVisible);
            Assert.Null(editor.Toolbar.LinkError);
            Assert.False(errorText.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LinkEditorKeyboardShortcutsApplyAndCancel()
    {
        var editor = CreateSelectedEditor();
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            ClickControl(window, ButtonWithClass(view, "link-button"));
            var textBox = view.GetVisualDescendants()
                .OfType<TextBox>()
                .Single(box => box.Classes.Contains("toolbar-link-input"));
            Assert.True(textBox.Focus());
            textBox.Text = "example.com";

            InputTestSupport.PressKey(window, Key.Enter);
            window.UpdateLayout();

            Assert.False(editor.Toolbar.IsLinkEditorOpen);
            Assert.Equal("https://example.com", FormattingCommands.GetLinkAtSelection(editor.State));

            ClickControl(window, ButtonWithClass(view, "link-button"));
            Assert.True(textBox.Focus());
            textBox.Text = "not a url";
            InputTestSupport.PressKey(window, Key.Enter);
            Assert.True(editor.Toolbar.IsLinkEditorOpen);
            Assert.NotNull(editor.Toolbar.LinkError);

            InputTestSupport.PressKey(window, Key.Escape);
            Assert.False(editor.Toolbar.IsLinkEditorOpen);
            Assert.Null(editor.Toolbar.LinkError);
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
