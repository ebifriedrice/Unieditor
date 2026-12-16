using System.Reflection;
using Unieditor.Core.Input;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class StandardKeymapTests
{
    [Fact]
    public void DefaultBindingsResolveEveryRegisteredGesture()
    {
        var keymap = StandardKeymap.CreateDefault();
        var expected = new Dictionary<KeyGesture, string>
        {
            [Gesture(EditorKey.Z, KeyModifiers.Control)] = EditorCommandIds.Undo,
            [Gesture(EditorKey.Z, KeyModifiers.Meta)] = EditorCommandIds.Undo,
            [Gesture(EditorKey.Z, KeyModifiers.Control | KeyModifiers.Shift)] = EditorCommandIds.Redo,
            [Gesture(EditorKey.Z, KeyModifiers.Meta | KeyModifiers.Shift)] = EditorCommandIds.Redo,
            [Gesture(EditorKey.Y, KeyModifiers.Control)] = EditorCommandIds.Redo,
            [Gesture(EditorKey.Y, KeyModifiers.Meta)] = EditorCommandIds.Redo,
            [Gesture(EditorKey.A, KeyModifiers.Control)] = EditorCommandIds.SelectAll,
            [Gesture(EditorKey.A, KeyModifiers.Meta)] = EditorCommandIds.SelectAll,
            [Gesture(EditorKey.C, KeyModifiers.Control)] = EditorCommandIds.Copy,
            [Gesture(EditorKey.C, KeyModifiers.Meta)] = EditorCommandIds.Copy,
            [Gesture(EditorKey.X, KeyModifiers.Control)] = EditorCommandIds.Cut,
            [Gesture(EditorKey.X, KeyModifiers.Meta)] = EditorCommandIds.Cut,
            [Gesture(EditorKey.V, KeyModifiers.Control)] = EditorCommandIds.Paste,
            [Gesture(EditorKey.V, KeyModifiers.Meta)] = EditorCommandIds.Paste,
            [Gesture(EditorKey.B, KeyModifiers.Control)] = EditorCommandIds.ToggleBold,
            [Gesture(EditorKey.B, KeyModifiers.Meta)] = EditorCommandIds.ToggleBold,
            [Gesture(EditorKey.I, KeyModifiers.Control)] = EditorCommandIds.ToggleItalic,
            [Gesture(EditorKey.I, KeyModifiers.Meta)] = EditorCommandIds.ToggleItalic,
            [Gesture(EditorKey.U, KeyModifiers.Control)] = EditorCommandIds.ToggleUnderline,
            [Gesture(EditorKey.U, KeyModifiers.Meta)] = EditorCommandIds.ToggleUnderline,
            [Gesture(EditorKey.X, KeyModifiers.Control | KeyModifiers.Shift)] = EditorCommandIds.ToggleStrikethrough,
            [Gesture(EditorKey.X, KeyModifiers.Meta | KeyModifiers.Shift)] = EditorCommandIds.ToggleStrikethrough,
            [Gesture(EditorKey.E, KeyModifiers.Control)] = EditorCommandIds.ToggleInlineCode,
            [Gesture(EditorKey.E, KeyModifiers.Meta)] = EditorCommandIds.ToggleInlineCode,
            [Gesture(EditorKey.K, KeyModifiers.Control)] = EditorCommandIds.OpenLink,
            [Gesture(EditorKey.K, KeyModifiers.Meta)] = EditorCommandIds.OpenLink,

            [Gesture(EditorKey.Enter, KeyModifiers.None)] = EditorCommandIds.InsertNewline,
            [Gesture(EditorKey.Enter, KeyModifiers.Shift)] = EditorCommandIds.InsertSoftLineBreak,
            [Gesture(EditorKey.Backspace, KeyModifiers.None)] = EditorCommandIds.DeleteBackward,
            [Gesture(EditorKey.Delete, KeyModifiers.None)] = EditorCommandIds.DeleteForward,
            [Gesture(EditorKey.Backspace, KeyModifiers.Control)] = EditorCommandIds.DeleteBackwardWord,
            [Gesture(EditorKey.Backspace, KeyModifiers.Meta)] = EditorCommandIds.DeleteBackwardWord,
            [Gesture(EditorKey.Delete, KeyModifiers.Control)] = EditorCommandIds.DeleteForwardWord,
            [Gesture(EditorKey.Delete, KeyModifiers.Meta)] = EditorCommandIds.DeleteForwardWord,
            [Gesture(EditorKey.Tab, KeyModifiers.None)] = EditorCommandIds.Indent,
            [Gesture(EditorKey.Tab, KeyModifiers.Shift)] = EditorCommandIds.Outdent,
            [Gesture(EditorKey.Escape, KeyModifiers.None)] = EditorCommandIds.ClearSelection,

            [Gesture(EditorKey.Left, KeyModifiers.None)] = EditorCommandIds.MoveLeft,
            [Gesture(EditorKey.Left, KeyModifiers.Shift)] = EditorCommandIds.ExtendLeft,
            [Gesture(EditorKey.Right, KeyModifiers.None)] = EditorCommandIds.MoveRight,
            [Gesture(EditorKey.Right, KeyModifiers.Shift)] = EditorCommandIds.ExtendRight,
            [Gesture(EditorKey.Left, KeyModifiers.Control)] = EditorCommandIds.MoveWordLeft,
            [Gesture(EditorKey.Left, KeyModifiers.Meta)] = EditorCommandIds.MoveWordLeft,
            [Gesture(EditorKey.Left, KeyModifiers.Control | KeyModifiers.Shift)] = EditorCommandIds.ExtendWordLeft,
            [Gesture(EditorKey.Left, KeyModifiers.Meta | KeyModifiers.Shift)] = EditorCommandIds.ExtendWordLeft,
            [Gesture(EditorKey.Right, KeyModifiers.Control)] = EditorCommandIds.MoveWordRight,
            [Gesture(EditorKey.Right, KeyModifiers.Meta)] = EditorCommandIds.MoveWordRight,
            [Gesture(EditorKey.Right, KeyModifiers.Control | KeyModifiers.Shift)] = EditorCommandIds.ExtendWordRight,
            [Gesture(EditorKey.Right, KeyModifiers.Meta | KeyModifiers.Shift)] = EditorCommandIds.ExtendWordRight,
            [Gesture(EditorKey.Home, KeyModifiers.None)] = EditorCommandIds.MoveLineStart,
            [Gesture(EditorKey.Home, KeyModifiers.Shift)] = EditorCommandIds.ExtendLineStart,
            [Gesture(EditorKey.End, KeyModifiers.None)] = EditorCommandIds.MoveLineEnd,
            [Gesture(EditorKey.End, KeyModifiers.Shift)] = EditorCommandIds.ExtendLineEnd,
            [Gesture(EditorKey.Home, KeyModifiers.Control)] = EditorCommandIds.MoveDocumentStart,
            [Gesture(EditorKey.Home, KeyModifiers.Meta)] = EditorCommandIds.MoveDocumentStart,
            [Gesture(EditorKey.Home, KeyModifiers.Control | KeyModifiers.Shift)] = EditorCommandIds.ExtendDocumentStart,
            [Gesture(EditorKey.Home, KeyModifiers.Meta | KeyModifiers.Shift)] = EditorCommandIds.ExtendDocumentStart,
            [Gesture(EditorKey.End, KeyModifiers.Control)] = EditorCommandIds.MoveDocumentEnd,
            [Gesture(EditorKey.End, KeyModifiers.Meta)] = EditorCommandIds.MoveDocumentEnd,
            [Gesture(EditorKey.End, KeyModifiers.Control | KeyModifiers.Shift)] = EditorCommandIds.ExtendDocumentEnd,
            [Gesture(EditorKey.End, KeyModifiers.Meta | KeyModifiers.Shift)] = EditorCommandIds.ExtendDocumentEnd,
            [Gesture(EditorKey.Up, KeyModifiers.None)] = EditorCommandIds.MoveUp,
            [Gesture(EditorKey.Up, KeyModifiers.Shift)] = EditorCommandIds.ExtendUp,
            [Gesture(EditorKey.Down, KeyModifiers.None)] = EditorCommandIds.MoveDown,
            [Gesture(EditorKey.Down, KeyModifiers.Shift)] = EditorCommandIds.ExtendDown,
            [Gesture(EditorKey.PageUp, KeyModifiers.None)] = EditorCommandIds.MovePageUp,
            [Gesture(EditorKey.PageUp, KeyModifiers.Shift)] = EditorCommandIds.ExtendPageUp,
            [Gesture(EditorKey.PageDown, KeyModifiers.None)] = EditorCommandIds.MovePageDown,
            [Gesture(EditorKey.PageDown, KeyModifiers.Shift)] = EditorCommandIds.ExtendPageDown,
        };

        Assert.Equal(expected.Count, keymap.Bindings.Count);
        foreach (var pair in expected)
        {
            Assert.True(keymap.TryResolve(pair.Key, out var commandId), $"Expected binding for {pair.Key}.");
            Assert.Equal(pair.Value, commandId);
            Assert.Equal(pair.Value, keymap.Bindings[pair.Key]);
        }
    }

    [Fact]
    public void ModifierCombinationsAreDistinctAndUnboundCombinationsMiss()
    {
        var keymap = StandardKeymap.CreateDefault();

        Assert.True(keymap.TryResolve(Gesture(EditorKey.B, KeyModifiers.Control), out var ctrlB));
        Assert.True(keymap.TryResolve(Gesture(EditorKey.B, KeyModifiers.Meta), out var metaB));
        Assert.Equal(EditorCommandIds.ToggleBold, ctrlB);
        Assert.Equal(EditorCommandIds.ToggleBold, metaB);

        Assert.True(keymap.TryResolve(Gesture(EditorKey.Z, KeyModifiers.Control), out var undo));
        Assert.True(keymap.TryResolve(
            Gesture(EditorKey.Z, KeyModifiers.Control | KeyModifiers.Shift),
            out var redo));
        Assert.Equal(EditorCommandIds.Undo, undo);
        Assert.Equal(EditorCommandIds.Redo, redo);

        KeyGesture[] unbound =
        [
            Gesture(EditorKey.Z, KeyModifiers.None),
            Gesture(EditorKey.Z, KeyModifiers.Alt),
            Gesture(EditorKey.B, KeyModifiers.Shift),
            Gesture(EditorKey.B, KeyModifiers.Control | KeyModifiers.Alt),
            Gesture(EditorKey.C, KeyModifiers.Control | KeyModifiers.Shift),
            Gesture(EditorKey.Left, KeyModifiers.Alt),
            Gesture(EditorKey.Left, KeyModifiers.Control | KeyModifiers.Alt),
            Gesture(EditorKey.Digit0, KeyModifiers.Control),
            Gesture(EditorKey.Space, KeyModifiers.None),
        ];

        foreach (var gesture in unbound)
        {
            Assert.False(keymap.TryResolve(gesture, out var commandId));
            Assert.Null(commandId);
        }

        Assert.True(keymap.TryResolve(Gesture(EditorKey.Enter, KeyModifiers.None), out var enter));
        Assert.True(keymap.TryResolve(Gesture(EditorKey.Enter, KeyModifiers.Shift), out var shiftEnter));
        Assert.Equal(EditorCommandIds.InsertNewline, enter);
        Assert.Equal(EditorCommandIds.InsertSoftLineBreak, shiftEnter);
    }

    [Fact]
    public void ShiftNavigationVariantsUseExtendCommands()
    {
        var keymap = StandardKeymap.CreateDefault();

        (KeyGesture Gesture, string Expected)[] cases =
        [
            (Gesture(EditorKey.Left, KeyModifiers.Shift), EditorCommandIds.ExtendLeft),
            (Gesture(EditorKey.Right, KeyModifiers.Shift), EditorCommandIds.ExtendRight),
            (Gesture(EditorKey.Left, KeyModifiers.Control | KeyModifiers.Shift), EditorCommandIds.ExtendWordLeft),
            (Gesture(EditorKey.Left, KeyModifiers.Meta | KeyModifiers.Shift), EditorCommandIds.ExtendWordLeft),
            (Gesture(EditorKey.Right, KeyModifiers.Control | KeyModifiers.Shift), EditorCommandIds.ExtendWordRight),
            (Gesture(EditorKey.Right, KeyModifiers.Meta | KeyModifiers.Shift), EditorCommandIds.ExtendWordRight),
            (Gesture(EditorKey.Home, KeyModifiers.Shift), EditorCommandIds.ExtendLineStart),
            (Gesture(EditorKey.End, KeyModifiers.Shift), EditorCommandIds.ExtendLineEnd),
            (Gesture(EditorKey.Home, KeyModifiers.Control | KeyModifiers.Shift), EditorCommandIds.ExtendDocumentStart),
            (Gesture(EditorKey.End, KeyModifiers.Meta | KeyModifiers.Shift), EditorCommandIds.ExtendDocumentEnd),
            (Gesture(EditorKey.Up, KeyModifiers.Shift), EditorCommandIds.ExtendUp),
            (Gesture(EditorKey.Down, KeyModifiers.Shift), EditorCommandIds.ExtendDown),
            (Gesture(EditorKey.PageUp, KeyModifiers.Shift), EditorCommandIds.ExtendPageUp),
            (Gesture(EditorKey.PageDown, KeyModifiers.Shift), EditorCommandIds.ExtendPageDown),
        ];

        foreach (var (gesture, expected) in cases)
        {
            Assert.True(keymap.TryResolve(gesture, out var commandId), $"Expected binding for {gesture}.");
            Assert.Equal(expected, commandId);
        }

        Assert.True(keymap.TryResolve(Gesture(EditorKey.Up, KeyModifiers.None), out var up));
        Assert.True(keymap.TryResolve(Gesture(EditorKey.Down, KeyModifiers.None), out var down));
        Assert.Equal(EditorCommandIds.MoveUp, up);
        Assert.Equal(EditorCommandIds.MoveDown, down);
    }

    [Fact]
    public void CommandIdsAreUniqueAndDefaultsCoverEveryConstant()
    {
        var constants = typeof(EditorCommandIds)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToArray();

        Assert.NotEmpty(constants);
        Assert.All(constants, id => Assert.False(string.IsNullOrWhiteSpace(id)));
        Assert.Equal(constants.Length, constants.Distinct(StringComparer.Ordinal).Count());

        var keymap = StandardKeymap.CreateDefault();
        var boundCommands = keymap.Bindings.Values.ToHashSet(StringComparer.Ordinal);
        Assert.All(boundCommands, id => Assert.Contains(id, constants));
        Assert.All(constants, id => Assert.Contains(id, boundCommands));
    }

    private static KeyGesture Gesture(EditorKey key, KeyModifiers modifiers = KeyModifiers.None)
    {
        return new KeyGesture(key, modifiers);
    }
}
