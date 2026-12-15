using Unieditor.Core.Input;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class KeyGestureTests
{
    [Fact]
    public void ConstructorAndInitNormalizeModifiersToDefinedFlags()
    {
        var gesture = new KeyGesture(EditorKey.A, (KeyModifiers)0x7F);
        Assert.Equal(
            KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta,
            gesture.Modifiers);

        var unknownOnly = new KeyGesture(EditorKey.B, (KeyModifiers)0x100);
        Assert.Equal(KeyModifiers.None, unknownOnly.Modifiers);

        var withNormalized = new KeyGesture(EditorKey.C) with { Modifiers = KeyModifiers.Control | (KeyModifiers)0x40 };
        Assert.Equal(KeyModifiers.Control, withNormalized.Modifiers);
        Assert.Equal(0x0F, (int)(KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta));
        Assert.Equal(KeyModifiers.None, KeyGesture.NormalizeModifiers((KeyModifiers)0x80));
    }

    [Fact]
    public void EqualityAndDeconstructionReflectKeyAndNormalizedModifiers()
    {
        var ctrlZ = new KeyGesture(EditorKey.Z, KeyModifiers.Control);
        var ctrlZWithUnknown = new KeyGesture(EditorKey.Z, KeyModifiers.Control | (KeyModifiers)0x20);
        var metaZ = new KeyGesture(EditorKey.Z, KeyModifiers.Meta);

        Assert.Equal(ctrlZ, ctrlZWithUnknown);
        Assert.NotEqual(ctrlZ, metaZ);
        Assert.True(ctrlZ.HasModifier(KeyModifiers.Control));
        Assert.False(ctrlZ.HasModifier(KeyModifiers.Meta));

        var (key, modifiers) = ctrlZ;
        Assert.Equal(EditorKey.Z, key);
        Assert.Equal(KeyModifiers.Control, modifiers);
    }

    [Fact]
    public void ToStringFormatsReadableModifierCombination()
    {
        Assert.Equal("A", new KeyGesture(EditorKey.A).ToString());
        Assert.Equal(
            "Ctrl+Shift+Z",
            new KeyGesture(EditorKey.Z, KeyModifiers.Shift | KeyModifiers.Control).ToString());
        Assert.Equal(
            "Ctrl+Alt+Shift+Meta+Enter",
            new KeyGesture(
                EditorKey.Enter,
                KeyModifiers.Meta | KeyModifiers.Shift | KeyModifiers.Alt | KeyModifiers.Control).ToString());
        Assert.Equal("Escape", new KeyGesture(EditorKey.Escape).ToString());
    }
}
