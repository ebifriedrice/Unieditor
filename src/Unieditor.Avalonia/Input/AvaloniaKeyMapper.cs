using Avalonia.Input;
using CoreKey = Unieditor.Core.Input.EditorKey;
using CoreKeyGesture = Unieditor.Core.Input.KeyGesture;
using CoreKeyModifiers = Unieditor.Core.Input.KeyModifiers;
using AvaloniaKeyModifiers = global::Avalonia.Input.KeyModifiers;

namespace Unieditor.Avalonia.Input;

/// <summary>
/// Translates Avalonia key codes and modifier flags into the toolkit-independent key gestures
/// understood by the core editor keymap. Keys outside the editor's logical set, including
/// toggle keys such as CapsLock and NumLock, are not mapped.
/// </summary>
public static class AvaloniaKeyMapper
{
    public static bool TryMapGesture(Key key, AvaloniaKeyModifiers modifiers, out CoreKeyGesture gesture)
    {
        if (!TryMapKey(key, out var mappedKey))
        {
            gesture = default;
            return false;
        }

        gesture = new CoreKeyGesture(mappedKey, MapModifiers(modifiers));
        return true;
    }

    public static CoreKeyModifiers MapModifiers(AvaloniaKeyModifiers modifiers)
    {
        var result = CoreKeyModifiers.None;
        if ((modifiers & AvaloniaKeyModifiers.Shift) != 0)
        {
            result |= CoreKeyModifiers.Shift;
        }

        if ((modifiers & AvaloniaKeyModifiers.Control) != 0)
        {
            result |= CoreKeyModifiers.Control;
        }

        if ((modifiers & AvaloniaKeyModifiers.Alt) != 0)
        {
            result |= CoreKeyModifiers.Alt;
        }

        if ((modifiers & AvaloniaKeyModifiers.Meta) != 0)
        {
            result |= CoreKeyModifiers.Meta;
        }

        return result;
    }

    public static bool TryMapKey(Key key, out CoreKey mappedKey)
    {
        switch (key)
        {
            case Key.A:
            case Key.B:
            case Key.C:
            case Key.D:
            case Key.E:
            case Key.F:
            case Key.G:
            case Key.H:
            case Key.I:
            case Key.J:
            case Key.K:
            case Key.L:
            case Key.M:
            case Key.N:
            case Key.O:
            case Key.P:
            case Key.Q:
            case Key.R:
            case Key.S:
            case Key.T:
            case Key.U:
            case Key.V:
            case Key.W:
            case Key.X:
            case Key.Y:
            case Key.Z:
                mappedKey = (CoreKey)((int)CoreKey.A + (key - Key.A));
                return true;

            case Key.D0:
            case Key.D1:
            case Key.D2:
            case Key.D3:
            case Key.D4:
            case Key.D5:
            case Key.D6:
            case Key.D7:
            case Key.D8:
            case Key.D9:
                mappedKey = (CoreKey)((int)CoreKey.Digit0 + (key - Key.D0));
                return true;

            case Key.NumPad0:
            case Key.NumPad1:
            case Key.NumPad2:
            case Key.NumPad3:
            case Key.NumPad4:
            case Key.NumPad5:
            case Key.NumPad6:
            case Key.NumPad7:
            case Key.NumPad8:
            case Key.NumPad9:
                mappedKey = (CoreKey)((int)CoreKey.Digit0 + (key - Key.NumPad0));
                return true;

            case Key.Enter:
                mappedKey = CoreKey.Enter;
                return true;

            case Key.Back:
                mappedKey = CoreKey.Backspace;
                return true;

            case Key.Delete:
                mappedKey = CoreKey.Delete;
                return true;

            case Key.Tab:
                mappedKey = CoreKey.Tab;
                return true;

            case Key.Escape:
                mappedKey = CoreKey.Escape;
                return true;

            case Key.Left:
                mappedKey = CoreKey.Left;
                return true;

            case Key.Right:
                mappedKey = CoreKey.Right;
                return true;

            case Key.Up:
                mappedKey = CoreKey.Up;
                return true;

            case Key.Down:
                mappedKey = CoreKey.Down;
                return true;

            case Key.Home:
                mappedKey = CoreKey.Home;
                return true;

            case Key.End:
                mappedKey = CoreKey.End;
                return true;

            case Key.PageUp:
                mappedKey = CoreKey.PageUp;
                return true;

            case Key.PageDown:
                mappedKey = CoreKey.PageDown;
                return true;

            case Key.Space:
                mappedKey = CoreKey.Space;
                return true;

            default:
                mappedKey = default;
                return false;
        }
    }
}
