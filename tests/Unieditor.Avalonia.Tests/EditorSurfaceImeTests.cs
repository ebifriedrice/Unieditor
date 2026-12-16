using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Interactivity;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Input;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfaceImeTests
{
    private static EditorViewModel TextEditor(string text, int offset = 0)
    {
        return BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, text)),
            new NodePath(0),
            offset);
    }

    private static EditorImeClient FocusAndGetClient(EditorSurface surface)
    {
        InputTestSupport.FocusSurface(surface);
        return Assert.IsType<EditorImeClient>(surface.ImeClient);
    }

    [AvaloniaFact]
    public void FocusingSurfaceRequestsImeClientAndAdvertisesCapabilities()
    {
        var editor = TextEditor("abc", 1);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            TextInputMethodClientRequestedEventArgs? requested = null;
            surface.AddHandler(
                InputElement.TextInputMethodClientRequestedEvent,
                (_, e) => requested = e,
                RoutingStrategies.Bubble);
            var existing = Assert.IsType<EditorImeClient>(surface.ImeClient);
            int activationRequests = 0;
            existing.InputPaneActivationRequested += (_, _) => activationRequests++;

            InputTestSupport.FocusSurface(surface);

            Assert.NotNull(requested);
            var client = Assert.IsType<EditorImeClient>(requested!.Client);
            Assert.Same(existing, client);
            Assert.Same(client, surface.ImeClient);
            Assert.Same(surface, client.TextViewVisual);
            Assert.True(client.SupportsPreedit);
            Assert.True(client.SupportsSurroundingText);
            Assert.Equal(1, activationRequests);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SettingEditorWhileFocusedRequestsImeClient()
    {
        var surface = new EditorSurface();
        var window = TestThemeSupport.ShowSurface(surface);
        EditorViewModel? editor = null;
        try
        {
            var requested = new List<TextInputMethodClient>();
            surface.AddHandler(
                InputElement.TextInputMethodClientRequestedEvent,
                (_, e) =>
                {
                    if (e.Client is not null)
                    {
                        requested.Add(e.Client);
                    }
                },
                RoutingStrategies.Bubble);

            InputTestSupport.FocusSurface(surface);
            Assert.Empty(requested);

            editor = TextEditor("first");
            surface.Editor = editor;

            var client = Assert.Single(requested);
            Assert.Same(surface.ImeClient, client);
            Assert.Equal("first", client.SurroundingText);
        }
        finally
        {
            window.Close();
            editor?.Dispose();
        }
    }
}
