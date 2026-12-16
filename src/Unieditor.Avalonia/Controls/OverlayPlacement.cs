using Avalonia;

namespace Unieditor.Avalonia.Controls;

/// <summary>Vertical side of an anchor used by <see cref="OverlayPlacement"/>.</summary>
public enum OverlaySide
{
    Above,
    Below,
}

/// <summary>Horizontal alignment of an overlay relative to its anchor.</summary>
public enum OverlayAlignment
{
    Start,
    Center,
    End,
}

/// <summary>Options describing where an overlay would prefer to sit.</summary>
public readonly record struct OverlayPlacementOptions
{
    public OverlayPlacementOptions()
    {
    }

    public OverlaySide PreferredSide { get; init; } = OverlaySide.Below;

    public OverlayAlignment HorizontalAlignment { get; init; } = OverlayAlignment.Start;

    /// <summary>Distance between the anchor edge and the popup edge.</summary>
    public double Gap { get; init; }

    /// <summary>Uniform inset kept clear of every viewport edge.</summary>
    public double ViewportInset { get; init; }
}

/// <summary>Resolved overlay position plus the side that actually fit.</summary>
public readonly record struct OverlayPlacementResult
{
    public Point Position { get; init; }

    /// <summary>Top-left corner of the popup, identical to <see cref="Position"/>.</summary>
    public Rect Bounds { get; init; }

    public OverlaySide Side { get; init; }

    /// <summary>True when the preferred side did not fit and the opposite side was chosen.</summary>
    public bool Flipped { get; init; }
}

/// <summary>
/// Pure geometry placement for anchored overlays such as slash menus, block action menus,
/// popovers and selection toolbars. The helper knows nothing about visuals: give it the
/// anchor rectangle, desired popup size, viewport bounds and options, and it returns the
/// top-left position after flipping vertically when the preferred side lacks room and
/// clamping horizontally and vertically into the inset viewport.
/// </summary>
public static class OverlayPlacement
{
    /// <summary>
    /// Places an overlay using an explicit <see cref="OverlayPlacementOptions"/> value.
    /// </summary>
    public static OverlayPlacementResult Place(
        Rect anchor,
        Size popupSize,
        Rect viewport,
        OverlayPlacementOptions options)
    {
        var width = Math.Max(0d, popupSize.Width);
        var height = Math.Max(0d, popupSize.Height);
        var inset = Math.Max(0d, options.ViewportInset);

        var availableLeft = viewport.Left + inset;
        var availableTop = viewport.Top + inset;
        var availableRight = Math.Max(availableLeft, viewport.Right - inset);
        var availableBottom = Math.Max(availableTop, viewport.Bottom - inset);

        var belowTop = anchor.Bottom + options.Gap;
        var aboveTop = anchor.Top - options.Gap - height;
        var belowFits = belowTop >= availableTop && belowTop + height <= availableBottom;
        var aboveFits = aboveTop >= availableTop && aboveTop + height <= availableBottom;

        OverlaySide side;
        if (options.PreferredSide == OverlaySide.Below)
        {
            if (belowFits)
            {
                side = OverlaySide.Below;
            }
            else if (aboveFits)
            {
                side = OverlaySide.Above;
            }
            else
            {
                var spaceBelow = availableBottom - anchor.Bottom - options.Gap;
                var spaceAbove = anchor.Top - availableTop - options.Gap;
                side = spaceAbove > spaceBelow ? OverlaySide.Above : OverlaySide.Below;
            }
        }
        else
        {
            if (aboveFits)
            {
                side = OverlaySide.Above;
            }
            else if (belowFits)
            {
                side = OverlaySide.Below;
            }
            else
            {
                var spaceAbove = anchor.Top - availableTop - options.Gap;
                var spaceBelow = availableBottom - anchor.Bottom - options.Gap;
                side = spaceBelow > spaceAbove ? OverlaySide.Below : OverlaySide.Above;
            }
        }

        var desiredY = side == OverlaySide.Below ? belowTop : aboveTop;
        var y = ClampAxis(desiredY, height, availableTop, availableBottom);

        var desiredX = options.HorizontalAlignment switch
        {
            OverlayAlignment.Center => anchor.Center.X - width / 2d,
            OverlayAlignment.End => anchor.Right - width,
            _ => anchor.Left,
        };
        var x = ClampAxis(desiredX, width, availableLeft, availableRight);

        return new OverlayPlacementResult
        {
            Position = new Point(x, y),
            Bounds = new Rect(x, y, width, height),
            Side = side,
            Flipped = side != options.PreferredSide,
        };
    }

    /// <summary>
    /// Convenience overload with named placement parameters.
    /// </summary>
    public static OverlayPlacementResult Place(
        Rect anchor,
        Size popupSize,
        Rect viewport,
        OverlaySide preferredSide = OverlaySide.Below,
        OverlayAlignment horizontalAlignment = OverlayAlignment.Start,
        double gap = 0d,
        double viewportInset = 0d)
    {
        return Place(
            anchor,
            popupSize,
            viewport,
            new OverlayPlacementOptions
            {
                PreferredSide = preferredSide,
                HorizontalAlignment = horizontalAlignment,
                Gap = gap,
                ViewportInset = viewportInset,
            });
    }

    private static double ClampAxis(double position, double size, double start, double end)
    {
        var maximum = end - size;
        if (maximum < start)
        {
            // The popup is larger than the available viewport: anchor at the inset start so
            // the leading content stays inside the viewport instead of overflowing off-screen.
            return start;
        }

        return Math.Clamp(position, start, maximum);
    }
}
