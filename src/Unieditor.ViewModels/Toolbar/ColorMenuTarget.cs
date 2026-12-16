using CommunityToolkit.Mvvm.ComponentModel;

namespace Unieditor.ViewModels.Toolbar;

/// <summary>
/// Which inline color attribute the color popover currently edits.
/// </summary>
public enum ColorMenuTarget
{
    Text,
    Background,
}

/// <summary>
/// The effective state of one inline color attribute across the current selection. A
/// selection with no color at all is <see cref="None"/>, a selection whose non-empty runs
/// disagree (or mix colored and uncolored text) is <see cref="Mixed"/>, and a uniform
/// non-empty color is <see cref="Current"/>.
/// </summary>
public enum ColorSelectionState
{
    None,
    Mixed,
    Current,
}
