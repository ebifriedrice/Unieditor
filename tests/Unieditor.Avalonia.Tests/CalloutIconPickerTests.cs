using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class CalloutIconPickerTests
{
    private static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static Button FindIconButton(CalloutBlockView view)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<Button>(),
            button => button.Classes.Contains("callout-icon-button"));
    }

    private static TextBlock FindIconText(CalloutBlockView view)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<TextBlock>(),
            text => text.Classes.Contains("callout-icon"));
    }

    private static void ClickButtonEvent(Window window, Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump(window);
    }

    private static void ClickControl(Window window, Control control)
    {
        window.UpdateLayout();
        Assert.True(control.Bounds.Width > 0d, $"{control} has zero width");
        Assert.True(control.Bounds.Height > 0d, $"{control} has zero height");
        var center = control.TranslatePoint(
            new Point(control.Bounds.Width / 2d, control.Bounds.Height / 2d),
            window);
        Assert.NotNull(center);
        InputTestSupport.Click(window, center.Value);
        Pump(window);
    }

    private static int CountColoredPixels(WriteableBitmap frame, Rect area)
    {
        using var buffer = frame.Lock();
        var left = Math.Clamp((int)Math.Floor(area.X), 0, buffer.Size.Width);
        var top = Math.Clamp((int)Math.Floor(area.Y), 0, buffer.Size.Height);
        var right = Math.Clamp((int)Math.Ceiling(area.Right), left, buffer.Size.Width);
        var bottom = Math.Clamp((int)Math.Ceiling(area.Bottom), top, buffer.Size.Height);
        var row = new byte[buffer.RowBytes];
        var colored = 0;
        for (var y = top; y < bottom; y++)
        {
            Marshal.Copy(buffer.Address + y * buffer.RowBytes, row, 0, row.Length);
            for (var x = left; x < right; x++)
            {
                var offset = x * 4;
                byte b = row[offset];
                byte g = row[offset + 1];
                byte r = row[offset + 2];
                byte a = row[offset + 3];
                if (a > 0 &&
                    (Math.Abs(r - g) > 25 || Math.Abs(g - b) > 25 || Math.Abs(r - b) > 25))
                {
                    colored++;
                }
            }
        }

        return colored;
    }

    [AvaloniaFact]
    public void CalloutIconButtonOpensPickerAndChangesIconWithoutMovingSelection()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "intro"),
            BlockTestSupport.TextBlock(BlockTypes.Callout, "Remember this"));
        var editor = new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 3))));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            var callout = Assert.IsType<CalloutBlockViewModel>(editor.Blocks[1]);
            var view = Assert.IsType<CalloutBlockView>(surface.FindBlockView(callout));
            var button = FindIconButton(view);
            var iconText = FindIconText(view);
            Assert.Equal("Change callout icon", AutomationProperties.GetName(button));
            Assert.Equal("Change callout icon", ToolTip.GetTip(button));
            Assert.Equal("💡", iconText.Text);
            Assert.Contains("Noto Color Emoji", iconText.FontFamily.Name);
            Assert.Equal(16d, iconText.FontSize);
            Assert.Same(callout, iconText.DataContext);

            var flyout = Assert.IsType<Flyout>(button.Flyout);
            var picker = Assert.IsType<EmojiPickerView>(flyout.Content);
            Assert.Equal(EmojiPickerView.AllOptions.Count, picker.FilteredOptions.Count);
            var expectedSelection = editor.Selection;
            Assert.NotNull(expectedSelection);
            InputTestSupport.FocusSurface(surface);

            ClickControl(window, button);

            Assert.True(flyout.IsOpen);
            Assert.Equal(expectedSelection, editor.Selection);
            Assert.True(callout.HasCaret);
            Assert.Equal(3, callout.CaretOffset);
            Assert.Equal(2, editor.State.Document.Root.Children.Count);

            var rocket = Assert.Single(
                picker.EmojiPanel.Children.OfType<Button>(),
                option => Equals(option.Content, "🚀"));
            ClickButtonEvent(window, rocket);

            Assert.False(flyout.IsOpen);
            Assert.Equal(
                "🚀",
                editor.State.Document.Root.Children[1].Attributes.GetString(AttributeKeys.Icon));
            Assert.Equal("🚀", callout.Icon);
            Assert.Equal("🚀", iconText.Text);
            Assert.Equal(expectedSelection, editor.Selection);
            Assert.True(callout.HasCaret);
            Assert.Equal(3, callout.CaretOffset);
            Assert.True(surface.IsFocused);
            Assert.Equal(1, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            Pump(window);

            Assert.False(editor.State.Document.Root.Children[1].Attributes.ContainsKey(AttributeKeys.Icon));
            Assert.Null(editor.State.Document.Root.Children[1].Attributes.GetString(AttributeKeys.Icon));
            Assert.Equal(CalloutBlockViewModel.DefaultIcon, callout.Icon);
            Assert.Equal(CalloutBlockViewModel.DefaultIcon, iconText.Text);
            Assert.Equal(expectedSelection, editor.Selection);

            editor.RedoCommand.Execute(null);
            Pump(window);

            Assert.Equal("🚀", callout.Icon);
            Assert.Equal("🚀", iconText.Text);
            Assert.Equal(expectedSelection, editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CalloutIconRemoveClearsAttributeRestoresDefaultAndKeepsSelection()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.Callout,
                "Remember",
                BlockTestSupport.Attrs(
                    (AttributeKeys.Icon, "🔥"),
                    (AttributeKeys.BackgroundColor, "#FDE68A"))));
        var editor = new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 4))));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            var callout = Assert.IsType<CalloutBlockViewModel>(editor.Blocks[0]);
            var view = Assert.IsType<CalloutBlockView>(surface.FindBlockView(callout));
            var button = FindIconButton(view);
            var iconText = FindIconText(view);
            Assert.Equal("🔥", iconText.Text);
            var flyout = Assert.IsType<Flyout>(button.Flyout);
            var picker = Assert.IsType<EmojiPickerView>(flyout.Content);
            var expectedSelection = editor.Selection;
            InputTestSupport.FocusSurface(surface);

            ClickControl(window, button);
            Assert.True(flyout.IsOpen);
            Assert.Equal(expectedSelection, editor.Selection);

            var remove = Assert.Single(
                picker.GetVisualDescendants().OfType<Button>(),
                element => element.Classes.Contains("emoji-remove-button"));
            ClickButtonEvent(window, remove);

            Assert.False(flyout.IsOpen);
            var node = editor.State.Document.Root.Children[0];
            Assert.False(node.Attributes.ContainsKey(AttributeKeys.Icon));
            Assert.Equal("#FDE68A", node.Attributes.GetString(AttributeKeys.BackgroundColor));
            Assert.Equal("Remember", callout.Content.Text);
            Assert.Equal(CalloutBlockViewModel.DefaultIcon, callout.Icon);
            Assert.Equal(CalloutBlockViewModel.DefaultIcon, iconText.Text);
            Assert.Equal(expectedSelection, editor.Selection);
            Assert.True(callout.HasCaret);
            Assert.Equal(4, callout.CaretOffset);
            Assert.True(surface.IsFocused);
            Assert.Equal(1, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            Pump(window);

            Assert.Equal("🔥", callout.Icon);
            Assert.Equal("🔥", iconText.Text);
            Assert.Equal("🔥", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Icon));
            Assert.Equal(expectedSelection, editor.Selection);

            editor.RedoCommand.Execute(null);
            Pump(window);

            Assert.Equal(CalloutBlockViewModel.DefaultIcon, callout.Icon);
            Assert.Equal(CalloutBlockViewModel.DefaultIcon, iconText.Text);
            Assert.False(editor.State.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.Icon));
            Assert.Equal(expectedSelection, editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CalloutIconPickerSelectionIsIgnoredWhenReadOnly()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.Callout,
                "Locked",
                BlockTestSupport.Attrs((AttributeKeys.Icon, "🔥"))));
        var editor = new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2))));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            var callout = Assert.IsType<CalloutBlockViewModel>(editor.Blocks[0]);
            var view = Assert.IsType<CalloutBlockView>(surface.FindBlockView(callout));
            var button = FindIconButton(view);
            var iconText = FindIconText(view);
            var flyout = Assert.IsType<Flyout>(button.Flyout);
            var picker = Assert.IsType<EmojiPickerView>(flyout.Content);
            var expectedSelection = editor.Selection;
            editor.IsEditable = false;
            Pump(window);

            ClickControl(window, button);
            Assert.True(flyout.IsOpen);

            var rocket = Assert.Single(
                picker.EmojiPanel.Children.OfType<Button>(),
                option => Equals(option.Content, "🚀"));
            ClickButtonEvent(window, rocket);

            Assert.False(flyout.IsOpen);
            Assert.Equal("🔥", callout.Icon);
            Assert.Equal("🔥", iconText.Text);
            Assert.Equal("🔥", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Icon));
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.Equal(expectedSelection, editor.Selection);
            Assert.True(callout.HasCaret);
            Assert.Equal(2, callout.CaretOffset);
            Assert.True(surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CalloutIconFollowsBodySizeAndBundledEmojiFontTokens()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.Callout,
                "Sizing",
                BlockTestSupport.Attrs((AttributeKeys.Icon, "🔥"))));
        var editor = new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0))));
        var overrides = new ResourceDictionary
        {
            ["UnieditorBodyFontSize"] = 24d,
            ["UnieditorBodyLineHeight"] = 30d,
        };
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700, overrides: overrides);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            var callout = Assert.IsType<CalloutBlockViewModel>(editor.Blocks[0]);
            var view = Assert.IsType<CalloutBlockView>(surface.FindBlockView(callout));
            var iconText = FindIconText(view);
            Assert.Equal(24d, iconText.FontSize);
            Assert.Equal(30d, iconText.LineHeight);
            Assert.Contains("Noto Color Emoji", iconText.FontFamily.Name);
            Assert.NotNull(iconText.FontFamily.Key);
            Assert.Contains(
                "NotoColorEmoji.ttf",
                iconText.FontFamily.Key.Source.ToString(),
                StringComparison.Ordinal);
            var button = FindIconButton(view);
            Assert.Equal(new CornerRadius(6), button.CornerRadius);
            Assert.Equal(0, Assert.IsAssignableFrom<ISolidColorBrush>(button.Background).Color.A);
            var pseudo = (IPseudoClasses)button.Classes;
            pseudo.Set(":pointerover", true);
            pseudo.Set(":pressed", true);
            Assert.Equal(0, Assert.IsAssignableFrom<ISolidColorBrush>(button.Background).Color.A);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CalloutIconRendersColorEmojiAndPickerCapturesFrame()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.Callout,
                "Color check",
                BlockTestSupport.Attrs((AttributeKeys.Icon, "🔥"))));
        var editor = new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0))));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            var callout = Assert.IsType<CalloutBlockViewModel>(editor.Blocks[0]);
            var view = Assert.IsType<CalloutBlockView>(surface.FindBlockView(callout));
            var iconText = FindIconText(view);
            var origin = iconText.TranslatePoint(default, window);
            Assert.NotNull(origin);
            var area = new Rect(origin.Value, iconText.Bounds.Size);

            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            try
            {
                var colored = CountColoredPixels(frame, area);
                Assert.True(colored > 5, $"expected colored callout icon pixels, found {colored} in {area}");
            }
            finally
            {
                frame.Dispose();
            }

            var button = FindIconButton(view);
            ClickControl(window, button);
            var picker = Assert.IsType<EmojiPickerView>(Assert.IsType<Flyout>(button.Flyout).Content);
            Assert.True(Assert.IsType<Flyout>(button.Flyout).IsOpen);
            Assert.True(picker.Bounds.Width > 0d);
            var pickerFrame = window.CaptureRenderedFrame();
            Assert.NotNull(pickerFrame);
            try
            {
                Assert.True(pickerFrame.PixelSize.Width > 0);
                Assert.True(pickerFrame.PixelSize.Height > 0);
            }
            finally
            {
                pickerFrame.Dispose();
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
