namespace Unieditor.Avalonia.Input;

/// <summary>
/// Cross-platform hook for explicitly hiding the platform soft keyboard when the user taps
/// the mobile toolbar keyboard button. Clearing editor focus is enough on most hosts, but
/// Android benefits from an explicit InputMethodManager call supplied by the application
/// entry point; hosts that do not install a handler leave this as a no-op.
/// </summary>
public static class KeyboardDismissal
{
    /// <summary>
    /// Optional platform callback installed by the Android host to hide the soft keyboard.
    /// </summary>
    public static Action? HidePlatformKeyboard { get; set; }

    /// <summary>Invokes the installed platform keyboard-hide callback when present.</summary>
    public static void Hide()
    {
        HidePlatformKeyboard?.Invoke();
    }
}
