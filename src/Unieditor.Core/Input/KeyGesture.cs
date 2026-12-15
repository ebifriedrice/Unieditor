using System.Text;

namespace Unieditor.Core.Input;

/// <summary>
/// A key plus its modifier flags. Construction normalizes modifiers to the defined flag bits
/// so unknown or irrelevant platform bits never create distinct gesture identities.
/// </summary>
public readonly record struct KeyGesture
{
    private readonly KeyModifiers _modifiers;

    public KeyGesture(EditorKey key, KeyModifiers modifiers = KeyModifiers.None)
    {
        Key = key;
        _modifiers = NormalizeModifiers(modifiers);
    }

    public EditorKey Key { get; init; }

    public KeyModifiers Modifiers
    {
        get => _modifiers;
        init => _modifiers = NormalizeModifiers(value);
    }

    public static KeyModifiers NormalizeModifiers(KeyModifiers modifiers)
    {
        return modifiers & (KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta);
    }

    public bool HasModifier(KeyModifiers modifier)
    {
        return (Modifiers & modifier) == modifier;
    }

    public void Deconstruct(out EditorKey key, out KeyModifiers modifiers)
    {
        key = Key;
        modifiers = Modifiers;
    }

    public override string ToString()
    {
        if (Modifiers == KeyModifiers.None)
        {
            return Key.ToString();
        }

        var builder = new StringBuilder();
        if ((Modifiers & KeyModifiers.Control) != 0)
        {
            builder.Append("Ctrl+");
        }

        if ((Modifiers & KeyModifiers.Alt) != 0)
        {
            builder.Append("Alt+");
        }

        if ((Modifiers & KeyModifiers.Shift) != 0)
        {
            builder.Append("Shift+");
        }

        if ((Modifiers & KeyModifiers.Meta) != 0)
        {
            builder.Append("Meta+");
        }

        builder.Append(Key);
        return builder.ToString();
    }
}
