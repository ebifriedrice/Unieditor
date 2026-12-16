using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Unieditor.ViewModels.Toolbar;

/// <summary>
/// Presentation state for one reusable palette swatch. The swatch carries both the text and
/// background variants of its hue so switching the color popover target only changes the
/// derived <see cref="SwatchColor"/> and accessible name; the item instance, command and
/// active flag stay stable across refreshes.
/// </summary>
public partial class ColorSwatchViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isActive;

    [ObservableProperty]
    private string _swatchColor = string.Empty;

    [ObservableProperty]
    private string _accessibleName = string.Empty;

    public ColorSwatchViewModel(
        string key,
        string label,
        string textColor,
        string backgroundColor,
        ICommand command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentException.ThrowIfNullOrWhiteSpace(textColor);
        ArgumentException.ThrowIfNullOrWhiteSpace(backgroundColor);
        ArgumentNullException.ThrowIfNull(command);

        Key = key;
        Label = label;
        TextColor = textColor;
        BackgroundColor = backgroundColor;
        SwatchColor = textColor;
        AccessibleName = label;
        Command = command;
    }

    public string Key { get; }

    public string Label { get; }

    public string TextColor { get; }

    public string BackgroundColor { get; }

    public ICommand Command { get; }
}
