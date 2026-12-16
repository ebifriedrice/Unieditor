using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Unieditor.ViewModels.Toolbar;

/// <summary>
/// Presentation state for one block conversion choice. Key and Label describe the menu entry,
/// IconKey names the semantic icon resource, Type and optional HeadingLevel describe the Core
/// conversion target, and IsActive and IsEnabled expose the current selection state without
/// requiring the item to be rebuilt.
/// </summary>
public partial class BlockTypeItemViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isActive;

    [ObservableProperty]
    private bool _isEnabled = true;

    public BlockTypeItemViewModel(
        string key,
        string label,
        string type,
        int? headingLevel,
        ICommand command,
        string? iconKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentNullException.ThrowIfNull(command);

        Key = key;
        Label = label;
        Type = type;
        HeadingLevel = headingLevel;
        Command = command;
        IconKey = string.IsNullOrWhiteSpace(iconKey) ? key : iconKey.Trim();
    }

    public string Key { get; }

    public string Label { get; }

    public string IconKey { get; }

    public string Type { get; }

    public int? HeadingLevel { get; }

    public ICommand Command { get; }
}
