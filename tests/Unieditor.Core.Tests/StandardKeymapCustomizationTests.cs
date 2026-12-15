using Unieditor.Core.Input;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class StandardKeymapCustomizationTests
{
    [Fact]
    public void BindOverridesExistingGestureWithoutAffectingOtherBindings()
    {
        var keymap = StandardKeymap.CreateDefault();
        var gesture = new KeyGesture(EditorKey.B, KeyModifiers.Control);

        Assert.Same(keymap, keymap.Bind(gesture, EditorCommandIds.Copy));

        Assert.True(keymap.TryResolve(gesture, out var resolved));
        Assert.Equal(EditorCommandIds.Copy, resolved);
        Assert.Equal(EditorCommandIds.Copy, keymap.Bindings[gesture]);

        Assert.True(keymap.TryResolve(new KeyGesture(EditorKey.B, KeyModifiers.Meta), out var meta));
        Assert.Equal(EditorCommandIds.ToggleBold, meta);
    }

    [Fact]
    public void RemoveDeletesGestureAndReturnsWhetherItExisted()
    {
        var keymap = StandardKeymap.CreateDefault();
        var gesture = new KeyGesture(EditorKey.Tab, KeyModifiers.None);
        var countBefore = keymap.Bindings.Count;

        Assert.True(keymap.Remove(gesture));
        Assert.Equal(countBefore - 1, keymap.Bindings.Count);
        Assert.False(keymap.Bindings.ContainsKey(gesture));
        Assert.False(keymap.TryResolve(gesture, out var resolved));
        Assert.Null(resolved);
        Assert.False(keymap.Remove(gesture));

        Assert.True(keymap.TryResolve(new KeyGesture(EditorKey.Tab, KeyModifiers.Shift), out var outdent));
        Assert.Equal(EditorCommandIds.Outdent, outdent);
    }

    [Fact]
    public void BindAddsCustomGestureAndValidatesCommandId()
    {
        var keymap = new StandardKeymap();
        var gesture = new KeyGesture(EditorKey.Space, KeyModifiers.Control | KeyModifiers.Alt);

        Assert.Same(keymap, keymap.Bind(gesture, "customCommand"));
        Assert.True(keymap.TryResolve(gesture, out var commandId));
        Assert.Equal("customCommand", commandId);
        Assert.Single(keymap.Bindings);

        Assert.Throws<ArgumentNullException>(() => keymap.Bind(gesture, null!));
        Assert.Throws<ArgumentException>(() => keymap.Bind(gesture, string.Empty));
        Assert.Throws<ArgumentException>(() => keymap.Bind(gesture, "   "));
    }

    [Fact]
    public void CreateDefaultReturnsIndependentMutableInstances()
    {
        var first = StandardKeymap.CreateDefault();
        var second = StandardKeymap.CreateDefault();
        var gesture = new KeyGesture(EditorKey.A, KeyModifiers.Control);

        Assert.NotSame(first, second);
        first.Remove(gesture);
        first.Bind(new KeyGesture(EditorKey.Q, KeyModifiers.Control), "custom");

        Assert.False(first.TryResolve(gesture, out _));
        Assert.True(second.TryResolve(gesture, out var commandId));
        Assert.Equal(EditorCommandIds.SelectAll, commandId);
        Assert.False(second.TryResolve(new KeyGesture(EditorKey.Q, KeyModifiers.Control), out _));
    }
}
