using Avalonia;
using Avalonia.Controls;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Compact, themeable button used by toolbar surfaces. It adds an <see cref="IsActive"/>
/// styled property that mirrors the semantic <c>active</c> class so templates can bind the
/// active flag directly while styles target <c>controls|ToolbarButton.active</c>.
/// </summary>
public class ToolbarButton : Button
{
    public static readonly StyledProperty<bool> IsActiveProperty =
        AvaloniaProperty.Register<ToolbarButton, bool>(nameof(IsActive));

    public bool IsActive
    {
        get => GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsActiveProperty)
        {
            if (change.GetNewValue<bool>())
            {
                Classes.Add("active");
            }
            else
            {
                Classes.Remove("active");
            }
        }
    }
}
