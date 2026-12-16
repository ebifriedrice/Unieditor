using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

internal static class CaretTestSupport
{
    public static EditorViewModel TextEditor(string text = "hello", int offset = 0)
    {
        return BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, text)),
            new NodePath(0),
            offset);
    }

    public static (Window Window, EditorSurface Surface, FakeCaretBlinkScheduler Scheduler, EditorViewModel Editor) ShowCaretEditor(
        EditorViewModel? editor = null)
    {
        editor ??= TextEditor();
        var scheduler = new FakeCaretBlinkScheduler();
        var (window, surface) = InputTestSupport.ShowEditor(editor, caretBlinkScheduler: scheduler);
        Dispatcher.UIThread.RunJobs();
        return (window, surface, scheduler, editor);
    }

    public static void DeactivateWindow(WindowBase window)
    {
        Assert.True(window.IsActive);
        InvokeWindowActivation(window, "HandleDeactivated");
        Assert.False(window.IsActive);
    }

    public static void ActivateWindow(WindowBase window)
    {
        Assert.False(window.IsActive);
        InvokeWindowActivation(window, "HandleActivated");
        Assert.True(window.IsActive);
    }

    private static void InvokeWindowActivation(WindowBase window, string methodName)
    {
        var method = typeof(WindowBase).GetMethod(
            methodName,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(method);
        method.Invoke(window, null);
    }

    public static RichTextLine LineFor(EditorSurface surface, EditorViewModel editor, int blockIndex = 0)
    {
        return Assert.IsType<RichTextLine>(
            surface.FindLine(InputTestSupport.BlockAt(editor, blockIndex)));
    }

    public static byte[] CapturePixels(Window window)
    {
        return CapturePixels(window, out _, out _);
    }

    public static byte[] CapturePixels(Window window, out int width, out int height)
    {
        window.UpdateLayout();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        try
        {
            width = frame.PixelSize.Width;
            height = frame.PixelSize.Height;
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

            return pixels;
        }
        finally
        {
            frame.Dispose();
        }
    }
}
