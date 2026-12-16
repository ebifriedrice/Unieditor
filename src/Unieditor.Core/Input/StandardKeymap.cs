using System.Diagnostics.CodeAnalysis;

namespace Unieditor.Core.Input;

/// <summary>
/// A mutable gesture-to-command table. Default bindings register both Control and Meta
/// variants for platform flexibility; callers can override or remove any gesture and resolve
/// unbound combinations to false.
/// </summary>
public sealed class StandardKeymap
{
    private readonly Dictionary<KeyGesture, string> _bindings = new();

    public IReadOnlyDictionary<KeyGesture, string> Bindings => _bindings;

    public StandardKeymap Bind(KeyGesture gesture, string commandId)
    {
        ArgumentNullException.ThrowIfNull(commandId);
        if (string.IsNullOrWhiteSpace(commandId))
        {
            throw new ArgumentException("Command id must be a non-empty string.", nameof(commandId));
        }

        _bindings[gesture] = commandId;
        return this;
    }

    public bool Remove(KeyGesture gesture)
    {
        return _bindings.Remove(gesture);
    }

    public bool TryResolve(KeyGesture gesture, [MaybeNullWhen(false)] out string commandId)
    {
        if (_bindings.TryGetValue(gesture, out var resolved))
        {
            commandId = resolved;
            return true;
        }

        commandId = null;
        return false;
    }

    public static StandardKeymap CreateDefault()
    {
        var keymap = new StandardKeymap();

        BindPlatform(keymap, EditorKey.Z, KeyModifiers.None, EditorCommandIds.Undo);
        BindPlatform(keymap, EditorKey.Z, KeyModifiers.Shift, EditorCommandIds.Redo);
        BindPlatform(keymap, EditorKey.Y, KeyModifiers.None, EditorCommandIds.Redo);
        BindPlatform(keymap, EditorKey.A, KeyModifiers.None, EditorCommandIds.SelectAll);
        BindPlatform(keymap, EditorKey.C, KeyModifiers.None, EditorCommandIds.Copy);
        BindPlatform(keymap, EditorKey.X, KeyModifiers.None, EditorCommandIds.Cut);
        BindPlatform(keymap, EditorKey.V, KeyModifiers.None, EditorCommandIds.Paste);
        BindPlatform(keymap, EditorKey.B, KeyModifiers.None, EditorCommandIds.ToggleBold);
        BindPlatform(keymap, EditorKey.I, KeyModifiers.None, EditorCommandIds.ToggleItalic);
        BindPlatform(keymap, EditorKey.U, KeyModifiers.None, EditorCommandIds.ToggleUnderline);
        BindPlatform(keymap, EditorKey.X, KeyModifiers.Shift, EditorCommandIds.ToggleStrikethrough);
        BindPlatform(keymap, EditorKey.E, KeyModifiers.None, EditorCommandIds.ToggleInlineCode);
        BindPlatform(keymap, EditorKey.K, KeyModifiers.None, EditorCommandIds.OpenLink);

        Bind(keymap, EditorKey.Enter, KeyModifiers.None, EditorCommandIds.InsertNewline);
        Bind(keymap, EditorKey.Enter, KeyModifiers.Shift, EditorCommandIds.InsertSoftLineBreak);
        Bind(keymap, EditorKey.Backspace, KeyModifiers.None, EditorCommandIds.DeleteBackward);
        Bind(keymap, EditorKey.Delete, KeyModifiers.None, EditorCommandIds.DeleteForward);
        BindPlatform(keymap, EditorKey.Backspace, KeyModifiers.None, EditorCommandIds.DeleteBackwardWord);
        BindPlatform(keymap, EditorKey.Delete, KeyModifiers.None, EditorCommandIds.DeleteForwardWord);
        Bind(keymap, EditorKey.Tab, KeyModifiers.None, EditorCommandIds.Indent);
        Bind(keymap, EditorKey.Tab, KeyModifiers.Shift, EditorCommandIds.Outdent);
        Bind(keymap, EditorKey.Escape, KeyModifiers.None, EditorCommandIds.ClearSelection);

        Bind(keymap, EditorKey.Left, KeyModifiers.None, EditorCommandIds.MoveLeft);
        Bind(keymap, EditorKey.Left, KeyModifiers.Shift, EditorCommandIds.ExtendLeft);
        Bind(keymap, EditorKey.Right, KeyModifiers.None, EditorCommandIds.MoveRight);
        Bind(keymap, EditorKey.Right, KeyModifiers.Shift, EditorCommandIds.ExtendRight);
        BindPlatform(keymap, EditorKey.Left, KeyModifiers.None, EditorCommandIds.MoveWordLeft);
        BindPlatform(keymap, EditorKey.Left, KeyModifiers.Shift, EditorCommandIds.ExtendWordLeft);
        BindPlatform(keymap, EditorKey.Right, KeyModifiers.None, EditorCommandIds.MoveWordRight);
        BindPlatform(keymap, EditorKey.Right, KeyModifiers.Shift, EditorCommandIds.ExtendWordRight);
        Bind(keymap, EditorKey.Home, KeyModifiers.None, EditorCommandIds.MoveLineStart);
        Bind(keymap, EditorKey.Home, KeyModifiers.Shift, EditorCommandIds.ExtendLineStart);
        Bind(keymap, EditorKey.End, KeyModifiers.None, EditorCommandIds.MoveLineEnd);
        Bind(keymap, EditorKey.End, KeyModifiers.Shift, EditorCommandIds.ExtendLineEnd);
        BindPlatform(keymap, EditorKey.Home, KeyModifiers.None, EditorCommandIds.MoveDocumentStart);
        BindPlatform(keymap, EditorKey.Home, KeyModifiers.Shift, EditorCommandIds.ExtendDocumentStart);
        BindPlatform(keymap, EditorKey.End, KeyModifiers.None, EditorCommandIds.MoveDocumentEnd);
        BindPlatform(keymap, EditorKey.End, KeyModifiers.Shift, EditorCommandIds.ExtendDocumentEnd);
        Bind(keymap, EditorKey.Up, KeyModifiers.None, EditorCommandIds.MoveUp);
        Bind(keymap, EditorKey.Up, KeyModifiers.Shift, EditorCommandIds.ExtendUp);
        Bind(keymap, EditorKey.Down, KeyModifiers.None, EditorCommandIds.MoveDown);
        Bind(keymap, EditorKey.Down, KeyModifiers.Shift, EditorCommandIds.ExtendDown);
        Bind(keymap, EditorKey.PageUp, KeyModifiers.None, EditorCommandIds.MovePageUp);
        Bind(keymap, EditorKey.PageUp, KeyModifiers.Shift, EditorCommandIds.ExtendPageUp);
        Bind(keymap, EditorKey.PageDown, KeyModifiers.None, EditorCommandIds.MovePageDown);
        Bind(keymap, EditorKey.PageDown, KeyModifiers.Shift, EditorCommandIds.ExtendPageDown);

        return keymap;
    }

    private static void Bind(StandardKeymap keymap, EditorKey key, KeyModifiers modifiers, string commandId)
    {
        keymap.Bind(new KeyGesture(key, modifiers), commandId);
    }

    private static void BindPlatform(StandardKeymap keymap, EditorKey key, KeyModifiers modifiers, string commandId)
    {
        keymap.Bind(new KeyGesture(key, modifiers | KeyModifiers.Control), commandId);
        keymap.Bind(new KeyGesture(key, modifiers | KeyModifiers.Meta), commandId);
    }
}
