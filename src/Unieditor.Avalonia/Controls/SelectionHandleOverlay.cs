using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Shared geometry for the lollipop-style touch selection handles. Anchors sit on the
/// bottom edge of the text line at the selection endpoint; the stem drops below the line
/// and ends in a circular knob sized for touch dragging.
/// </summary>
internal static class SelectionHandleMetrics
{
    public const double KnobRadius = 5d;
    public const double StemLength = 6d;
    public const double StemThickness = 2d;
    public const double KnobDiameter = KnobRadius * 2d;

    /// <summary>Minimum comfortable touch hit radius around the knob center.</summary>
    public const double HitRadius = 24d;

    public static Point GetKnobCenter(Point anchor)
    {
        return new Point(anchor.X, anchor.Y + StemLength + KnobRadius);
    }
}

/// <summary>
/// Non-interactive overlay that draws the touch selection handles above the editor content.
/// The surface owns hit testing and dragging; this control only renders the stems and knobs
/// using a themed fill brush supplied by the control template.
/// </summary>
public class SelectionHandleOverlay : Control
{
    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<SelectionHandleOverlay, IBrush?>(nameof(Fill));

    public static readonly StyledProperty<Point> StartAnchorProperty =
        AvaloniaProperty.Register<SelectionHandleOverlay, Point>(nameof(StartAnchor));

    public static readonly StyledProperty<Point> EndAnchorProperty =
        AvaloniaProperty.Register<SelectionHandleOverlay, Point>(nameof(EndAnchor));

    static SelectionHandleOverlay()
    {
        FocusableProperty.OverrideDefaultValue<SelectionHandleOverlay>(false);
        IsHitTestVisibleProperty.OverrideDefaultValue<SelectionHandleOverlay>(false);
        AffectsRender<SelectionHandleOverlay>(
            FillProperty,
            StartAnchorProperty,
            EndAnchorProperty);
    }

    /// <summary>Brush used for both handle stems and knobs.</summary>
    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Surface-space point on the selected line's bottom edge for the start handle.</summary>
    public Point StartAnchor
    {
        get => GetValue(StartAnchorProperty);
        set => SetValue(StartAnchorProperty, value);
    }

    /// <summary>Surface-space point on the selected line's bottom edge for the end handle.</summary>
    public Point EndAnchor
    {
        get => GetValue(EndAnchorProperty);
        set => SetValue(EndAnchorProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var brush = Fill;
        if (brush is null)
        {
            return;
        }

        DrawHandle(context, StartAnchor, brush);
        DrawHandle(context, EndAnchor, brush);
    }

    private static void DrawHandle(DrawingContext context, Point anchor, IBrush brush)
    {
        var knobCenter = SelectionHandleMetrics.GetKnobCenter(anchor);
        var stemPen = new Pen(
            brush,
            SelectionHandleMetrics.StemThickness,
            lineCap: PenLineCap.Round);
        context.DrawLine(stemPen, anchor, knobCenter);
        context.DrawEllipse(
            brush,
            null,
            knobCenter,
            SelectionHandleMetrics.KnobRadius,
            SelectionHandleMetrics.KnobRadius);
    }
}
