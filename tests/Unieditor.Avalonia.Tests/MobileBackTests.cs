using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Input;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class MobileBackTests
{
    private static string[] BlockTexts(EditorViewModel editor)
    {
        return editor.State.Document.Root.Children
            .Select(node => node.Delta?.PlainText ?? string.Empty)
            .ToArray();
    }

    [AvaloniaFact]
    public void DispatcherRoutesToAttachedViewAndRegistrationIsIdempotent()
    {
        int calls = 0;
        bool CountingHandler()
        {
            calls++;
            return true;
        }

        PlatformBackDispatcher.Register(CountingHandler);
        try
        {
            PlatformBackDispatcher.Register(CountingHandler);
            Assert.True(PlatformBackDispatcher.HandleBack());
            Assert.Equal(1, calls);

            PlatformBackDispatcher.Unregister(CountingHandler);
            PlatformBackDispatcher.HandleBack();
            Assert.Equal(1, calls);
        }
        finally
        {
            PlatformBackDispatcher.Unregister(CountingHandler);
        }

        var (window, view, editor) = MobileTestSupport.ShowPhone(["alpha"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.3);
            Assert.True(view.IsMobileToolbarVisible);

            Assert.True(PlatformBackDispatcher.HandleBack());
            Assert.False(view.IsMobileToolbarVisible);
            Assert.False(view.Surface.IsFocused);
            Assert.False(PlatformBackDispatcher.HandleBack());
            Assert.Equal("alpha", InputTestSupport.TextOf(editor, 0));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HandleBackRequestIsSafeForReadOnlyAndMissingEditors()
    {
        Assert.False(new UnieditorView().HandleBackRequest());

        var (window, view, editor) = MobileTestSupport.ShowPhone(["alpha"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.3);
            Assert.True(view.IsMobileToolbarVisible);

            editor.IsEditable = false;
            MobileTestSupport.Pump(window);
            Assert.False(view.IsMobileToolbarVisible);
            var selection = editor.Selection;

            Assert.False(view.HandleBackRequest());
            Assert.False(PlatformBackDispatcher.HandleBack());
            Assert.Equal(selection, editor.Selection);
            Assert.Equal("alpha", InputTestSupport.TextOf(editor, 0));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
