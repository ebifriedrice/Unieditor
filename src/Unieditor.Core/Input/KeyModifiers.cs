namespace Unieditor.Core.Input;

/// <summary>
/// Modifier keys held while a key gesture is performed. Values are flags so bindings can
/// require any combination of modifiers.
/// </summary>
[Flags]
public enum KeyModifiers
{
    None = 0,
    Shift = 1,
    Control = 2,
    Alt = 4,
    Meta = 8,
}
