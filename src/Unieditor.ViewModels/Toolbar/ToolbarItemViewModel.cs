using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Unieditor.ViewModels.Toolbar;

/// <summary>
/// Presentation state for one reusable toolbar action: a semantic key, English fallback
/// label and tooltip, an executable command with optional parameter, and the observable
/// active and enabled flags a view binds to. Commands and item instances stay stable for the
/// lifetime of the owning toolbar surface; refreshes only update the two boolean flags.
/// <see cref="IconKey"/> maps the transport-independent action key to a semantic icon
/// resource key so views can render vector icons without hard-coding per-action glyphs.
/// </summary>
public partial class ToolbarItemViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isActive;

    [ObservableProperty]
    private bool _isEnabled = true;

    public ToolbarItemViewModel(
        string key,
        string label,
        string tooltip,
        ICommand command,
        object? commandParameter = null,
        string? iconKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(tooltip);
        ArgumentNullException.ThrowIfNull(command);

        Key = key;
        Label = label;
        ToolTip = tooltip;
        Command = command;
        CommandParameter = commandParameter;
        IconKey = string.IsNullOrWhiteSpace(iconKey) ? DefaultIconKey(key) : iconKey.Trim();
    }

    public string Key { get; }

    public string Label { get; }

    public string ToolTip { get; }

    public string IconKey { get; }

    public ICommand Command { get; }

    public object? CommandParameter { get; }

    private static string DefaultIconKey(string key)
    {
        return key switch
        {
            "code" => "code-inline",
            _ => key,
        };
    }
}
