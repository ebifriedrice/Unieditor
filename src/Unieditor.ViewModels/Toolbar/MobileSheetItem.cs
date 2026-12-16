using Unieditor.ViewModels.Menus;

namespace Unieditor.ViewModels.Toolbar;

/// <summary>
/// One row projected into a full-screen mobile sheet. Block rows keep a reference to the
/// shared <see cref="BlockMenuItem"/> catalog instance while actions carry an action key, so
/// sheet views render metadata without redefining titles, icons, groups or shortcut hints.
/// </summary>
public sealed class MobileSheetItem
{
    public MobileSheetItem(string key, string title, string iconKey, string group = "")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(iconKey);
        ArgumentNullException.ThrowIfNull(group);
        Key = key;
        Title = title;
        IconKey = iconKey;
        Group = group;
    }

    public string Key { get; }

    public string Title { get; }

    public string IconKey { get; }

    /// <summary>Optional group heading, or empty for ungrouped rows.</summary>
    public string Group { get; }

    /// <summary>Muted shortcut hint rendered at the right edge when present.</summary>
    public string? ShortcutHint { get; init; }

    public bool IsEnabled { get; init; } = true;

    /// <summary>Marks the current conversion type, rendering a check icon at the right.</summary>
    public bool IsActive { get; init; }

    /// <summary>Renders a trailing chevron for rows that open another surface.</summary>
    public bool ShowChevron { get; init; }

    /// <summary>Uses the destructive foreground token for actions such as Delete.</summary>
    public bool IsDestructive { get; init; }

    /// <summary>Stable key consumed by the host when the row is chosen.</summary>
    public string? ActionKey { get; init; }

    /// <summary>The shared catalog entry for block insert and conversion rows.</summary>
    public BlockMenuItem? BlockItem { get; init; }
}
