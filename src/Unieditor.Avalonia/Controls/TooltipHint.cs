using Avalonia;
using Avalonia.Controls.Primitives;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Reusable two-line content for compact tooltips. The compact dark bubble chrome lives on
/// the shared <c>ToolTip</c> style while the primary and secondary lines are laid out by the
/// <c>controls|TooltipHint</c> style, keeping every color, font metric and gap in theme
/// resources instead of view code.
/// </summary>
public sealed class TooltipHint : TemplatedControl
{
    public static readonly StyledProperty<string?> PrimaryProperty =
        AvaloniaProperty.Register<TooltipHint, string?>(nameof(Primary));

    public static readonly StyledProperty<string?> SecondaryProperty =
        AvaloniaProperty.Register<TooltipHint, string?>(nameof(Secondary));

    /// <summary>Platform label for the block actions menu shortcut shown in gutter hints.</summary>
    public static string MenuShortcutLabel => OperatingSystem.IsMacOS() ? "Cmd+/" : "Ctrl+/";

    public static string GutterPlusPrimary => "Click to add below";

    public static string GutterPlusSecondary => "Alt-click to add a block above";

    public static string GutterDragPrimary => "Drag to move";

    public static string GutterDragSecondary => $"Click or {MenuShortcutLabel} to open menu";

    public static string GutterContentEditableOffPrimary => "Contenteditable: off";

    public static string GutterContentEditableOffSecondary => $"Click or {MenuShortcutLabel} to open menu";

    public static string GutterPlusAccessibleName => $"{GutterPlusPrimary}. {GutterPlusSecondary}";

    public static string GutterDragAccessibleName => $"{GutterDragPrimary}. {GutterDragSecondary}";

    public static string GutterContentEditableOffAccessibleName =>
        $"{GutterContentEditableOffPrimary}. {GutterContentEditableOffSecondary}";

    public string? Primary
    {
        get => GetValue(PrimaryProperty);
        set => SetValue(PrimaryProperty, value);
    }

    public string? Secondary
    {
        get => GetValue(SecondaryProperty);
        set => SetValue(SecondaryProperty, value);
    }

    public static TooltipHint CreateGutterPlus() => new()
    {
        Primary = GutterPlusPrimary,
        Secondary = GutterPlusSecondary,
    };

    public static TooltipHint CreateGutterDragHandle() => new()
    {
        Primary = GutterDragPrimary,
        Secondary = GutterDragSecondary,
    };

    public static TooltipHint CreateGutterContentEditableOff() => new()
    {
        Primary = GutterContentEditableOffPrimary,
        Secondary = GutterContentEditableOffSecondary,
    };

    /// <summary>
    /// Builds the accessible name for a hint by joining its non-empty lines so assistive
    /// technology announces both the primary action and the modifier variant.
    /// </summary>
    public static string AccessibleNameOf(TooltipHint hint)
    {
        ArgumentNullException.ThrowIfNull(hint);
        var primary = hint.Primary?.Trim() ?? string.Empty;
        var secondary = hint.Secondary?.Trim() ?? string.Empty;
        if (primary.Length == 0)
        {
            return secondary;
        }

        if (secondary.Length == 0)
        {
            return primary;
        }

        return $"{primary}. {secondary}";
    }
}
