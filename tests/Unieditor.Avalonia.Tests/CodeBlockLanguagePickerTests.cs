using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Code;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class CodeBlockLanguagePickerTests
{
    private static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static EditorViewModel EditorFor(string text, string? language, int caretOffset, bool withBlock)
    {
        var attributes = language is null
            ? null
            : BlockTestSupport.Attrs((AttributeKeys.Language, language));
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Code, text, attributes));
        return BlockTestSupport.EditorAt(document, new NodePath(0), caretOffset);
    }

    private static Button FindLanguageButton(CodeBlockView view)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<Button>(),
            button => button.Classes.Contains("code-language-button"));
    }

    private static TextBlock FindLanguageLabel(CodeBlockView view)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<TextBlock>(),
            text => text.Classes.Contains("code-language"));
    }

    private static Button FindOption(CodeLanguagePickerView picker, string displayName)
    {
        return Assert.Single(
            picker.GetVisualDescendants().OfType<Button>(),
            button => button.Classes.Contains("code-language-option") &&
                Equals(AutomationProperties.GetName(button), displayName));
    }

    private static List<Button> OptionButtons(CodeLanguagePickerView picker)
    {
        return picker.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => button.Classes.Contains("code-language-option"))
            .ToList();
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

    private sealed record CapturedFrame(byte[] Pixels, int Width, int Height);

    private static CapturedFrame CapturePixels(Window window)
    {
        window.UpdateLayout();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        try
        {
            int width = frame.PixelSize.Width;
            int height = frame.PixelSize.Height;
            var pixels = new byte[width * height * 4];
            var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                frame.CopyPixels(
                    new PixelRect(0, 0, width, height),
                    handle.AddrOfPinnedObject(),
                    pixels.Length,
                    width * 4);
            }
            finally
            {
                handle.Free();
            }

            return new CapturedFrame(pixels, width, height);
        }
        finally
        {
            frame.Dispose();
        }
    }

    private static int CountTintedInControl(
        CapturedFrame frame,
        Window window,
        Control control,
        Func<int, int, int, bool> predicate)
    {
        var origin = control.TranslatePoint(default, window);
        Assert.NotNull(origin);
        int left = Math.Clamp((int)Math.Floor(origin.Value.X), 0, frame.Width);
        int top = Math.Clamp((int)Math.Floor(origin.Value.Y), 0, frame.Height);
        int right = Math.Clamp((int)Math.Ceiling(origin.Value.X + control.Bounds.Width), left, frame.Width);
        int bottom = Math.Clamp((int)Math.Ceiling(origin.Value.Y + control.Bounds.Height), top, frame.Height);
        var count = 0;
        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                var offset = (y * frame.Width + x) * 4;
                var b = frame.Pixels[offset];
                var g = frame.Pixels[offset + 1];
                var r = frame.Pixels[offset + 2];
                var a = frame.Pixels[offset + 3];
                if (a > 200 && predicate(r, g, b))
                {
                    count++;
                }
            }
        }

        return count;
    }

    [AvaloniaFact]
    public void CodeBlockViewHighlightsCSharpAndUpdatesLive()
    {
        var editor = EditorFor("var x = 1;", "csharp", 10, withBlock: true);
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 600);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            var block = Assert.IsType<CodeBlockViewModel>(editor.Blocks[0]);
            var view = Assert.IsType<CodeBlockView>(surface.FindBlockView(block));
            var line = Assert.IsType<RichTextLine>(surface.FindLine(block));
            var label = FindLanguageLabel(view);

            Assert.Equal("csharp", line.SyntaxLanguage);
            Assert.Equal("C#", label.Text);
            Assert.Contains(line.SyntaxTokens, token => token.Kind == SyntaxTokenKind.Keyword);
            Assert.Contains(line.SyntaxTokens, token => token.Kind == SyntaxTokenKind.Number);
            Assert.Equal(Color.Parse("#FF8B3AA8"), Assert.IsAssignableFrom<ISolidColorBrush>(line.SyntaxKeywordBrush).Color);
            Assert.Equal(Color.Parse("#FFB45309"), Assert.IsAssignableFrom<ISolidColorBrush>(line.SyntaxNumberBrush).Color);
            Assert.Equal(Color.Parse("#FF6F6B66"), Assert.IsAssignableFrom<ISolidColorBrush>(line.SyntaxCommentBrush).Color);
            Assert.Equal(Color.Parse("#FF0369A1"), Assert.IsAssignableFrom<ISolidColorBrush>(line.SyntaxTypeBrush).Color);
            line.FontSize = 20;
            line.LineHeight = 28;
            Pump(window);

            var initialPixels = CapturePixels(window);
            Assert.True(
                CountTintedInControl(initialPixels, window, line, static (r, g, b) => r > g + 25 && b > g + 25) > 0,
                "theme keyword purple missing");
            Assert.True(
                CountTintedInControl(initialPixels, window, line, static (r, g, b) => r > g + 40 && r > b + 60) > 0,
                "theme number orange missing");

            InputTestSupport.FocusSurface(surface);
            InputTestSupport.TypeText(window, " // note");
            Pump(window);
            Assert.Equal("var x = 1; // note", line.Content!.Text);
            Assert.Equal("var x = 1; // note", block.Content.Text);
            Assert.Contains(line.SyntaxTokens, token => token.Kind == SyntaxTokenKind.Comment);
            var typedPixels = CapturePixels(window);
            Assert.True(
                CountTintedInControl(typedPixels, window, line, static (r, g, b) =>
                    r is >= 85 and <= 190 && g is >= 85 and <= 190 && b is >= 80 and <= 190 &&
                    Math.Abs(r - g) < 25 && Math.Abs(g - b) < 25) > 0,
                "theme comment gray missing after typing");

            Assert.True(block.SetCodeLanguage("text"));
            Pump(window);
            Assert.Equal(string.Empty, line.SyntaxLanguage);
            Assert.Empty(line.SyntaxTokens);
            Assert.Equal("Plain text", label.Text);
            var plainPixels = CapturePixels(window);
            Assert.Equal(
                0,
                CountTintedInControl(plainPixels, window, line, static (r, g, b) => r > g + 25 && b > g + 25));

            Assert.True(block.SetCodeLanguage("custom-language"));
            Pump(window);
            Assert.Equal("custom-language", label.Text);
            Assert.Equal("custom-language", line.SyntaxLanguage);
            Assert.Empty(line.SyntaxTokens);
            var rendered = CapturePixels(window); Assert.True(rendered.Width > 0 && rendered.Height > 0);

            Assert.True(block.SetCodeLanguage("javascript"));
            Pump(window);
            Assert.Equal("JavaScript", label.Text);
            Assert.Equal("javascript", line.SyntaxLanguage);
            Assert.Contains(line.SyntaxTokens, token => token.Kind == SyntaxTokenKind.Keyword);
            Assert.Contains(line.SyntaxTokens, token => token.Kind == SyntaxTokenKind.Comment);
            Assert.Contains(line.SyntaxTokens, token => token.Kind == SyntaxTokenKind.Number);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal("custom-language", block.Language);
            Assert.Equal("custom-language", label.Text);
            editor.RedoCommand.Execute(null);
            Pump(window);
            Assert.Equal("javascript", block.Language);
            Assert.Equal("JavaScript", label.Text);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LanguageButtonOpensPickerAndChoosingPreservesSelectionCaretAndUndo()
    {
        var editor = EditorFor("var x = 1;", "csharp", 3, withBlock: true);
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            var block = Assert.IsType<CodeBlockViewModel>(editor.Blocks[0]);
            var view = Assert.IsType<CodeBlockView>(surface.FindBlockView(block));
            var button = FindLanguageButton(view);
            var label = FindLanguageLabel(view);
            var line = Assert.IsType<RichTextLine>(surface.FindLine(block));
            var flyout = Assert.IsType<Flyout>(button.Flyout);
            var picker = Assert.IsType<CodeLanguagePickerView>(flyout.Content);
            var expectedSelection = editor.Selection;
            Assert.NotNull(expectedSelection);
            Assert.Equal("Code language: C#", AutomationProperties.GetName(button));
            Assert.Equal("Code language: C#", ToolTip.GetTip(button));
            InputTestSupport.FocusSurface(surface);

            ClickControl(window, button);

            Assert.True(flyout.IsOpen);
            Assert.Equal(SyntaxLanguages.All.Count, picker.OptionCount);
            var buttons = OptionButtons(picker);
            Assert.Equal(SyntaxLanguages.All.Select(info => info.DisplayName).ToArray(),
                buttons.Select(button => AutomationProperties.GetName(button)).ToArray());
            Assert.Equal("Plain text", AutomationProperties.GetName(buttons[0]));

            var csharpButton = FindOption(picker, "C#");
            Assert.Contains("selected", csharpButton.Classes);
            Assert.Equal("Current language", AutomationProperties.GetHelpText(csharpButton));
            var csharpCheck = Assert.Single(
                csharpButton.GetVisualDescendants().OfType<Icon>(),
                icon => icon.Classes.Contains("code-language-option-check"));
            Assert.True(csharpCheck.IsVisible);
            var pythonButton = FindOption(picker, "Python");
            Assert.DoesNotContain("selected", pythonButton.Classes);
            var pythonCheck = Assert.Single(
                pythonButton.GetVisualDescendants().OfType<Icon>(),
                icon => icon.Classes.Contains("code-language-option-check"));
            Assert.False(pythonCheck.IsVisible);
            Assert.Equal(expectedSelection, editor.Selection);
            Assert.Equal(3, block.CaretOffset);
            Assert.Equal(3, block.SelectionStart);
            Assert.Equal(3, block.SelectionEnd);
            Assert.Equal("var x = 1;", line.Content!.Text);

            ClickButtonEvent(window, pythonButton);

            Assert.False(flyout.IsOpen);
            Assert.Equal("python", block.Language);
            Assert.Equal("python", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Language));
            Assert.Equal("Python", label.Text);
            Assert.Equal("python", line.SyntaxLanguage);
            Assert.NotEmpty(line.SyntaxTokens);
            Assert.Equal(expectedSelection, editor.Selection);
            Assert.True(block.HasCaret);
            Assert.Equal(3, block.CaretOffset);
            Assert.Equal(3, block.SelectionStart);
            Assert.Equal(3, block.SelectionEnd);
            Assert.True(surface.IsFocused);
            Assert.Equal(1, editor.State.History.UndoCount);

            ClickControl(window, button);
            Assert.True(flyout.IsOpen);
            Assert.Contains("selected", FindOption(picker, "Python").Classes);
            Assert.DoesNotContain("selected", FindOption(picker, "C#").Classes);

            ClickButtonEvent(window, FindOption(picker, "Plain text"));

            Assert.False(flyout.IsOpen);
            Assert.Equal(string.Empty, block.Language);
            Assert.False(block.HasLanguage);
            Assert.False(editor.State.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.Language));
            Assert.Equal("Plain text", label.Text);
            Assert.Equal(string.Empty, line.SyntaxLanguage);
            Assert.Empty(line.SyntaxTokens);
            Assert.Equal(expectedSelection, editor.Selection);
            Assert.True(block.HasCaret);
            Assert.Equal(3, block.CaretOffset);
            Assert.True(surface.IsFocused);
            Assert.Equal(2, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal("python", block.Language);
            Assert.Equal("Python", label.Text);
            Assert.NotEmpty(line.SyntaxTokens);
            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal("csharp", block.Language);
            Assert.Equal("C#", label.Text);
            Assert.Equal(expectedSelection, editor.Selection);
            Assert.True(block.HasCaret);
            Assert.Equal(3, block.CaretOffset);

            editor.RedoCommand.Execute(null);
            Pump(window);
            Assert.Equal("python", block.Language);
            Assert.Equal("Python", label.Text);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LanguagePickerSupportsArrowEnterEscapeAndOutsideDismiss()
    {
        var editor = EditorFor("var x = 1;", "csharp", 2, withBlock: true);
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            var block = Assert.IsType<CodeBlockViewModel>(editor.Blocks[0]);
            var view = Assert.IsType<CodeBlockView>(surface.FindBlockView(block));
            var button = FindLanguageButton(view);
            var label = FindLanguageLabel(view);
            var flyout = Assert.IsType<Flyout>(button.Flyout);
            var picker = Assert.IsType<CodeLanguagePickerView>(flyout.Content);
            var expectedSelection = editor.Selection;
            InputTestSupport.FocusSurface(surface);

            ClickControl(window, button);
            Assert.True(flyout.IsOpen);
            picker.FocusSelected();
            Pump(window);
            var csharpButton = FindOption(picker, "C#");
            var cssButton = FindOption(picker, "CSS");
            Assert.True(csharpButton.IsFocused);

            InputTestSupport.PressKey(window, Key.Down);
            Pump(window);
            Assert.True(cssButton.IsFocused);

            InputTestSupport.PressKey(window, Key.End);
            Pump(window);
            Assert.True(FindOption(picker, SyntaxLanguages.Supported[^1].DisplayName).IsFocused);

            InputTestSupport.PressKey(window, Key.Home);
            Pump(window);
            Assert.True(FindOption(picker, "Plain text").IsFocused);

            InputTestSupport.PressKey(window, Key.Down);
            Pump(window);
            InputTestSupport.PressKey(window, Key.Down);
            Pump(window);
            Assert.True(cssButton.IsFocused);

            InputTestSupport.PressKey(window, Key.Enter);
            Pump(window);

            Assert.False(flyout.IsOpen);
            Assert.Equal("css", block.Language);
            Assert.Equal("CSS", label.Text);
            Assert.Equal("css", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Language));
            Assert.Equal(expectedSelection, editor.Selection);
            Assert.True(block.HasCaret);
            Assert.Equal(2, block.CaretOffset);
            Assert.True(surface.IsFocused);
            Assert.Equal(1, editor.State.History.UndoCount);

            ClickControl(window, button);
            Assert.True(flyout.IsOpen);
            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);
            Assert.False(flyout.IsOpen);
            Assert.Equal("css", block.Language);
            Assert.Equal(expectedSelection, editor.Selection);
            Assert.True(block.HasCaret);
            Assert.True(surface.IsFocused);
            Assert.Equal(1, editor.State.History.UndoCount);

            ClickControl(window, button);
            Assert.True(flyout.IsOpen);
            InputTestSupport.Click(window, new Point(20, 580));
            Pump(window);
            Assert.False(flyout.IsOpen);
            Assert.Equal("css", block.Language);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReadOnlyAndUnknownLanguageCodeBlocksRemainSafe()
    {
        var readOnlyEditor = EditorFor("var x = 1;", "csharp", 2, withBlock: true);
        var readOnlyWindow = TestThemeSupport.ShowEditor(readOnlyEditor, width: 900, height: 600);
        try
        {
            var surface = Assert.IsType<EditorSurface>(readOnlyWindow.Content);
            Pump(readOnlyWindow);
            var block = Assert.IsType<CodeBlockViewModel>(readOnlyEditor.Blocks[0]);
            var view = Assert.IsType<CodeBlockView>(surface.FindBlockView(block));
            var button = FindLanguageButton(view);
            var flyout = Assert.IsType<Flyout>(button.Flyout);

            readOnlyEditor.IsEditable = false;
            Pump(readOnlyWindow);
            Assert.False(button.IsEnabled);
            ClickButtonEvent(readOnlyWindow, button);
            Assert.False(flyout.IsOpen);
            Assert.False(block.SetCodeLanguage("python"));
            Assert.Equal("csharp", block.Language);
            Assert.Equal(0, readOnlyEditor.State.History.UndoCount);
        }
        finally
        {
            readOnlyWindow.Close();
            readOnlyEditor.Dispose();
        }

        var unknownEditor = EditorFor("select 1", "weird-lang", 1, withBlock: true);
        var unknownWindow = TestThemeSupport.ShowEditor(unknownEditor, width: 900, height: 600);
        try
        {
            var surface = Assert.IsType<EditorSurface>(unknownWindow.Content);
            Pump(unknownWindow);
            var block = Assert.IsType<CodeBlockViewModel>(unknownEditor.Blocks[0]);
            var view = Assert.IsType<CodeBlockView>(surface.FindBlockView(block));
            var button = FindLanguageButton(view);
            var label = FindLanguageLabel(view);
            var line = Assert.IsType<RichTextLine>(surface.FindLine(block));
            var flyout = Assert.IsType<Flyout>(button.Flyout);
            var picker = Assert.IsType<CodeLanguagePickerView>(flyout.Content);

            Assert.Equal("weird-lang", label.Text);
            Assert.Equal("Code language: weird-lang", AutomationProperties.GetName(button));
            Assert.Equal("weird-lang", line.SyntaxLanguage);
            Assert.Empty(line.SyntaxTokens);
            var rendered = CapturePixels(unknownWindow); Assert.True(rendered.Width > 0 && rendered.Height > 0);

            ClickControl(unknownWindow, button);
            Assert.True(flyout.IsOpen);
            Assert.Equal(SyntaxLanguages.All.Count, picker.OptionCount);
            Assert.DoesNotContain(OptionButtons(picker), option => option.Classes.Contains("selected"));

            ClickButtonEvent(unknownWindow, FindOption(picker, "SQL"));
            Assert.False(flyout.IsOpen);
            Assert.Equal("sql", block.Language);
            Assert.Equal("SQL", label.Text);
            Assert.Equal("sql", line.SyntaxLanguage);
            Assert.Contains(line.SyntaxTokens, token => token.Kind == SyntaxTokenKind.Keyword);
            Assert.Contains(line.SyntaxTokens, token => token.Kind == SyntaxTokenKind.Number);
            Assert.True(surface.IsFocused);
            Assert.Equal(1, unknownEditor.State.History.UndoCount);
        }
        finally
        {
            unknownWindow.Close();
            unknownEditor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CodeLanguageChromeAndSyntaxBrushesFollowThemeOverrides()
    {
        var editor = EditorFor("var x = 1;", "csharp", 1, withBlock: true);
        var overrides = new ResourceDictionary
        {
            ["UnieditorCodeLanguageForegroundBrush"] = new SolidColorBrush(Color.Parse("#FF445566")),
            ["UnieditorSyntaxKeywordBrush"] = new SolidColorBrush(Color.Parse("#FF00AADD")),
            ["UnieditorSyntaxNumberBrush"] = new SolidColorBrush(Color.Parse("#FFCC00AA")),
            ["UnieditorCodeFontSize"] = 24d,
        };
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 600, overrides: overrides);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            var block = Assert.IsType<CodeBlockViewModel>(editor.Blocks[0]);
            var view = Assert.IsType<CodeBlockView>(surface.FindBlockView(block));
            var line = Assert.IsType<RichTextLine>(surface.FindLine(block));
            var label = FindLanguageLabel(view);
            Assert.Equal(
                Color.Parse("#FF00AADD"),
                Assert.IsAssignableFrom<ISolidColorBrush>(line.SyntaxKeywordBrush).Color);
            Assert.Equal(
                Color.Parse("#FFCC00AA"),
                Assert.IsAssignableFrom<ISolidColorBrush>(line.SyntaxNumberBrush).Color);
            Assert.Equal(
                Color.Parse("#FF445566"),
                Assert.IsAssignableFrom<ISolidColorBrush>(label.Foreground).Color);
            var pixels = CapturePixels(window);
            Assert.True(
                CountTintedInControl(pixels, window, line, static (r, g, b) => b > r + 40 && g > r + 20) > 0,
                "overridden keyword color missing");
            Assert.True(
                CountTintedInControl(pixels, window, line, static (r, g, b) => r > g + 40 && b > g + 20 && b > 80) > 0,
                "overridden number color missing");
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ChangingLanguagePreservesRangedSelectionAndGeometry()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.Code,
                "print('hi')",
                BlockTestSupport.Attrs((AttributeKeys.Language, "python"))));
        var editor = new EditorViewModel(new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 1),
                new DocumentPosition(new NodePath(0), 6))));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 600);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            var block = Assert.IsType<CodeBlockViewModel>(editor.Blocks[0]);
            var line = Assert.IsType<RichTextLine>(surface.FindLine(block));
            Assert.Equal(1, line.SelectionStart);
            Assert.Equal(6, line.SelectionEnd);
            Assert.False(line.HasCaret);
            Assert.Equal(-1, line.CaretOffset);
            var beforeSelection = line.GetRangeBounds(1, 5);
            var beforeCaret = line.GetCaretRect(3);

            Assert.True(block.SetCodeLanguage("csharp"));
            Pump(window);

            Assert.Equal("csharp", block.Language);
            Assert.Equal(1, line.SelectionStart);
            Assert.Equal(6, line.SelectionEnd);
            Assert.False(line.HasCaret);
            Assert.Equal(-1, line.CaretOffset);
            Assert.Equal("print('hi')", line.Content!.Text);
            Assert.NotEmpty(line.SyntaxTokens);
            Assert.Equal(beforeSelection, line.GetRangeBounds(1, 5));
            Assert.Equal(beforeCaret, line.GetCaretRect(3));
            Assert.Equal(editor.Selection, editor.State.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
