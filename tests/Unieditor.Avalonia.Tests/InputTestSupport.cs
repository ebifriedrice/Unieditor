using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

internal static class InputTestSupport
{
    public static (Window Window, EditorSurface Surface) ShowEditor(
        EditorViewModel editor,
        Func<DateTime>? clock = null,
        double width = 800,
        double height = 600,
        ILongPressScheduler? longPressScheduler = null,
        ICaretBlinkScheduler? caretBlinkScheduler = null)
    {
        var surface = clock is null && longPressScheduler is null && caretBlinkScheduler is null
            ? new EditorSurface()
            : new EditorSurface(
                clock ?? (() => DateTime.UtcNow),
                longPressScheduler,
                caretBlinkScheduler);
        surface.Editor = editor;
        var window = TestThemeSupport.ShowSurface(surface, width, height);
        return (window, surface);
    }

    public static void FocusSurface(EditorSurface surface)
    {
        Assert.True(surface.Focus());
        Assert.True(surface.IsFocused);
    }

    public static void PressKey(
        Window window,
        Key key,
        RawInputModifiers modifiers = RawInputModifiers.None,
        string? keySymbol = null)
    {
        var physical = ToPhysicalKey(key);
        window.KeyPress(key, modifiers, physical, keySymbol ?? string.Empty);
        window.KeyRelease(key, modifiers, physical, keySymbol ?? string.Empty);
    }

    public static void TypeText(Window window, string text)
    {
        window.KeyTextInput(text);
    }

    public static void Click(Window window, Point point, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.MouseDown(point, MouseButton.Left, modifiers);
        window.MouseUp(point, MouseButton.Left, modifiers);
    }

    public static string TextOf(EditorViewModel editor, int index)
    {
        var block = editor.Blocks[index];
        return Assert.IsAssignableFrom<TextBlockViewModel>(block).Content.Text;
    }

    public static TextBlockViewModel BlockAt(EditorViewModel editor, int index)
    {
        return Assert.IsAssignableFrom<TextBlockViewModel>(editor.Blocks[index]);
    }

    public static Point SurfacePoint(EditorSurface surface, RichTextLine line, Point localPoint)
    {
        var point = line.TranslatePoint(localPoint, surface);
        Assert.True(point.HasValue);
        return point!.Value;
    }

    public static Point CharCenterSurfacePoint(EditorSurface surface, RichTextLine line, int offset)
    {
        var bounds = line.GetRangeBounds(offset, 1);
        var local = new Point(bounds.Left + bounds.Width * 0.25, bounds.Top + bounds.Height * 0.5);
        return SurfacePoint(surface, line, local);
    }

    public static Point LinePointSurface(EditorSurface surface, RichTextLine line, double fractionsX, double fractionsY = 0.5)
    {
        var local = new Point(line.Bounds.Width * fractionsX, line.Bounds.Height * fractionsY);
        return SurfacePoint(surface, line, local);
    }

    private static PhysicalKey ToPhysicalKey(Key key)
    {
        return key switch
        {
            Key.A => PhysicalKey.A,
            Key.B => PhysicalKey.B,
            Key.C => PhysicalKey.C,
            Key.D => PhysicalKey.D,
            Key.E => PhysicalKey.E,
            Key.F => PhysicalKey.F,
            Key.G => PhysicalKey.G,
            Key.H => PhysicalKey.H,
            Key.I => PhysicalKey.I,
            Key.J => PhysicalKey.J,
            Key.K => PhysicalKey.K,
            Key.L => PhysicalKey.L,
            Key.M => PhysicalKey.M,
            Key.N => PhysicalKey.N,
            Key.O => PhysicalKey.O,
            Key.P => PhysicalKey.P,
            Key.Q => PhysicalKey.Q,
            Key.R => PhysicalKey.R,
            Key.S => PhysicalKey.S,
            Key.T => PhysicalKey.T,
            Key.U => PhysicalKey.U,
            Key.V => PhysicalKey.V,
            Key.W => PhysicalKey.W,
            Key.X => PhysicalKey.X,
            Key.Y => PhysicalKey.Y,
            Key.Z => PhysicalKey.Z,
            Key.D0 => PhysicalKey.Digit0,
            Key.D1 => PhysicalKey.Digit1,
            Key.D2 => PhysicalKey.Digit2,
            Key.D3 => PhysicalKey.Digit3,
            Key.D4 => PhysicalKey.Digit4,
            Key.D5 => PhysicalKey.Digit5,
            Key.D6 => PhysicalKey.Digit6,
            Key.D7 => PhysicalKey.Digit7,
            Key.D8 => PhysicalKey.Digit8,
            Key.D9 => PhysicalKey.Digit9,
            Key.NumPad0 => PhysicalKey.NumPad0,
            Key.NumPad1 => PhysicalKey.NumPad1,
            Key.NumPad2 => PhysicalKey.NumPad2,
            Key.NumPad3 => PhysicalKey.NumPad3,
            Key.NumPad4 => PhysicalKey.NumPad4,
            Key.NumPad5 => PhysicalKey.NumPad5,
            Key.NumPad6 => PhysicalKey.NumPad6,
            Key.NumPad7 => PhysicalKey.NumPad7,
            Key.NumPad8 => PhysicalKey.NumPad8,
            Key.NumPad9 => PhysicalKey.NumPad9,
            Key.Enter => PhysicalKey.Enter,
            Key.Back => PhysicalKey.Backspace,
            Key.Delete => PhysicalKey.Delete,
            Key.Tab => PhysicalKey.Tab,
            Key.Escape => PhysicalKey.Escape,
            Key.Left => PhysicalKey.ArrowLeft,
            Key.Right => PhysicalKey.ArrowRight,
            Key.Up => PhysicalKey.ArrowUp,
            Key.Down => PhysicalKey.ArrowDown,
            Key.Home => PhysicalKey.Home,
            Key.End => PhysicalKey.End,
            Key.PageUp => PhysicalKey.PageUp,
            Key.PageDown => PhysicalKey.PageDown,
            Key.Space => PhysicalKey.Space,
            Key.Oem2 => PhysicalKey.Slash,
            Key.Oem5 => PhysicalKey.Backslash,
            _ => PhysicalKey.None,
        };
    }
}
