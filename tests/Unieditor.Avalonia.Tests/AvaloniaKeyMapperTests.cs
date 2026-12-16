using Key = Avalonia.Input.Key;
using AvaloniaKeyModifiers = Avalonia.Input.KeyModifiers;
using Unieditor.Avalonia.Input;
using Unieditor.Core.Input;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class AvaloniaKeyMapperTests
{
    [Theory]
    [InlineData(Key.A, EditorKey.A)]
    [InlineData(Key.M, EditorKey.M)]
    [InlineData(Key.Z, EditorKey.Z)]
    [InlineData(Key.D0, EditorKey.Digit0)]
    [InlineData(Key.D5, EditorKey.Digit5)]
    [InlineData(Key.D9, EditorKey.Digit9)]
    [InlineData(Key.NumPad0, EditorKey.Digit0)]
    [InlineData(Key.NumPad7, EditorKey.Digit7)]
    [InlineData(Key.Enter, EditorKey.Enter)]
    [InlineData(Key.Back, EditorKey.Backspace)]
    [InlineData(Key.Delete, EditorKey.Delete)]
    [InlineData(Key.Tab, EditorKey.Tab)]
    [InlineData(Key.Escape, EditorKey.Escape)]
    [InlineData(Key.Left, EditorKey.Left)]
    [InlineData(Key.Right, EditorKey.Right)]
    [InlineData(Key.Up, EditorKey.Up)]
    [InlineData(Key.Down, EditorKey.Down)]
    [InlineData(Key.Home, EditorKey.Home)]
    [InlineData(Key.End, EditorKey.End)]
    [InlineData(Key.PageUp, EditorKey.PageUp)]
    [InlineData(Key.PageDown, EditorKey.PageDown)]
    [InlineData(Key.Space, EditorKey.Space)]
    public void MapsSupportedKeys(Key key, EditorKey expected)
    {
        Assert.True(AvaloniaKeyMapper.TryMapKey(key, out var mapped));
        Assert.Equal(expected, mapped);
        Assert.True(AvaloniaKeyMapper.TryMapGesture(key, AvaloniaKeyModifiers.None, out var gesture));
        Assert.Equal(new KeyGesture(expected), gesture);
    }

    [Theory]
    [InlineData(Key.CapsLock)]
    [InlineData(Key.NumLock)]
    [InlineData(Key.LeftShift)]
    [InlineData(Key.LeftCtrl)]
    [InlineData(Key.LeftAlt)]
    [InlineData(Key.F1)]
    [InlineData(Key.OemTilde)]
    [InlineData(Key.None)]
    public void DoesNotMapUnsupportedKeys(Key key)
    {
        Assert.False(AvaloniaKeyMapper.TryMapKey(key, out _));
        Assert.False(AvaloniaKeyMapper.TryMapGesture(key, AvaloniaKeyModifiers.None, out _));
    }

    [Fact]
    public void MapsAllModifierFlags()
    {
        var modifiers = AvaloniaKeyModifiers.Shift | AvaloniaKeyModifiers.Control | AvaloniaKeyModifiers.Alt | AvaloniaKeyModifiers.Meta;
        Assert.Equal(
            KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta,
            AvaloniaKeyMapper.MapModifiers(modifiers));
        Assert.True(AvaloniaKeyMapper.TryMapGesture(Key.Z, modifiers, out var gesture));
        Assert.Equal(EditorKey.Z, gesture.Key);
        Assert.Equal(KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta, gesture.Modifiers);
    }

    [Fact]
    public void MapsIndividualModifiers()
    {
        Assert.Equal(KeyModifiers.None, AvaloniaKeyMapper.MapModifiers(AvaloniaKeyModifiers.None));
        Assert.Equal(KeyModifiers.Shift, AvaloniaKeyMapper.MapModifiers(AvaloniaKeyModifiers.Shift));
        Assert.Equal(KeyModifiers.Control, AvaloniaKeyMapper.MapModifiers(AvaloniaKeyModifiers.Control));
        Assert.Equal(KeyModifiers.Alt, AvaloniaKeyMapper.MapModifiers(AvaloniaKeyModifiers.Alt));
        Assert.Equal(KeyModifiers.Meta, AvaloniaKeyMapper.MapModifiers(AvaloniaKeyModifiers.Meta));
    }
}
