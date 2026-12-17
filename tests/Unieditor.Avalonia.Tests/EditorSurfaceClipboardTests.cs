using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Input;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfaceClipboardTests
{
    private static EditorViewModel TextEditor(string text, int offset = 0)
    {
        return BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, text)),
            new NodePath(0),
            offset);
    }

    [AvaloniaFact]
    public void CopyThenMoveThenPasteRoundTripsThroughInjectedClipboard()
    {
        var fake = new FakeEditorClipboard();
        var editor = TextEditor("hello", 1);
        editor.Clipboard = fake;
        editor.SetSelection(new DocumentSelection(new NodePath(0), 1, 4));
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.PressKey(window, Key.C, RawInputModifiers.Control);

            Assert.Equal(1, fake.SetCount);
            Assert.NotNull(fake.Payload);
            Assert.Equal("ell", fake.Payload!.PlainText);
            Assert.True(fake.Payload.HasRichContent);
            Assert.NotNull(fake.Payload.RichDocument);
            Assert.Equal("hello", InputTestSupport.TextOf(editor, 0));

            editor.SetCaret(new DocumentPosition(new NodePath(0), 5));
            InputTestSupport.PressKey(window, Key.V, RawInputModifiers.Control);

            Assert.Equal(1, fake.GetCount);
            Assert.Equal("helloell", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(8, editor.Selection!.Start.Offset);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CutDeletesSelectionAndWritesPayload()
    {
        var fake = new FakeEditorClipboard();
        var editor = TextEditor("hello", 1);
        editor.Clipboard = fake;
        editor.SetSelection(new DocumentSelection(new NodePath(0), 1, 4));
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.PressKey(window, Key.X, RawInputModifiers.Control);

            Assert.Equal(1, fake.SetCount);
            Assert.Equal("ell", fake.Payload?.PlainText);
            Assert.Equal("ho", InputTestSupport.TextOf(editor, 0));
            Assert.NotNull(editor.Selection);
            Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)), editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PastePlainTextFromInjectedClipboard()
    {
        var fake = new FakeEditorClipboard { Payload = new ClipboardPayload("b", null) };
        var editor = TextEditor("ac", 1);
        editor.Clipboard = fake;
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.PressKey(window, Key.V, RawInputModifiers.Control);

            Assert.Equal("abc", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(1, fake.GetCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void InjectedClipboardIsPreservedAndMissingClipboardIsAssignedAndCleared()
    {
        var fake = new FakeEditorClipboard();
        var injectedEditor = TextEditor("abc", 0);
        injectedEditor.Clipboard = fake;
        var (injectedWindow, _) = InputTestSupport.ShowEditor(injectedEditor);
        try
        {
            Assert.Same(fake, injectedEditor.Clipboard);
        }
        finally
        {
            injectedWindow.Close();
            injectedEditor.Dispose();
        }

        var editor = TextEditor("abc", 0);
        var (window, _) = InputTestSupport.ShowEditor(editor);
        Assert.IsType<AvaloniaEditorClipboard>(editor.Clipboard);
        window.Close();
        Assert.Null(editor.Clipboard);
        editor.Dispose();
    }

    [AvaloniaFact]
    public async Task AsyncClipboardPasteCompletesAfterKeyPress()
    {
        var gate = new TaskCompletionSource<bool>();
        var fake = new FakeEditorClipboard
        {
            Payload = new ClipboardPayload("b"),
            GetGate = gate,
        };
        var editor = TextEditor("ac", 1);
        editor.Clipboard = fake;
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);

            InputTestSupport.PressKey(window, Key.V, RawInputModifiers.Control);

            Assert.Equal("ac", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(0, fake.GetCount);

            gate.SetResult(true);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, fake.GetCount);
            Assert.Equal("abc", InputTestSupport.TextOf(editor, 0));
            await Task.CompletedTask;
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
