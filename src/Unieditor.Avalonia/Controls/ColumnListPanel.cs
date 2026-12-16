using Avalonia;
using Avalonia.Controls;
using Unieditor.Core.Documents;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Lays out column children side by side with proportional widths and a gap when the
/// available width is finite and at least <see cref="Breakpoint"/>. Width shares come from
/// <see cref="ColumnWidths"/> and fall back to equal shares when the list is unset, malformed
/// or has the wrong length. Narrower or infinite widths stack children vertically at full
/// width. Gap and breakpoint are styled properties so styles can bind them to theme tokens
/// without visual constants in code.
/// </summary>
public class ColumnListPanel : Panel
{
    public static readonly StyledProperty<double> GapProperty =
        AvaloniaProperty.Register<ColumnListPanel, double>(nameof(Gap));

    public static readonly StyledProperty<double> BreakpointProperty =
        AvaloniaProperty.Register<ColumnListPanel, double>(nameof(Breakpoint));

    public static readonly StyledProperty<IReadOnlyList<double>?> ColumnWidthsProperty =
        AvaloniaProperty.Register<ColumnListPanel, IReadOnlyList<double>?>(nameof(ColumnWidths));

    public double Gap
    {
        get => GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    public double Breakpoint
    {
        get => GetValue(BreakpointProperty);
        set => SetValue(BreakpointProperty, value);
    }

    /// <summary>
    /// Optional normalized or raw width shares for the visible column children. Null, empty,
    /// mismatched, non-finite or non-positive lists fall back to equal shares.
    /// </summary>
    public IReadOnlyList<double>? ColumnWidths
    {
        get => GetValue(ColumnWidthsProperty);
        set => SetValue(ColumnWidthsProperty, value);
    }

    /// <summary>
    /// The ratios currently used for layout, including a live drag preview when one is
    /// active. Malformed committed widths fall back to equal shares.
    /// </summary>
    public IReadOnlyList<double> EffectiveWidths
    {
        get
        {
            var count = GetVisibleChildren().Count;
            return count == 0 ? Array.Empty<double>() : ResolveEffectiveWidths(count);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var children = GetVisibleChildren();
        if (children.Count == 0)
        {
            return default;
        }

        var gap = EffectiveGap;
        if (IsRow(availableSize.Width))
        {
            var widths = ComputeColumnWidths(
                availableSize.Width,
                children.Count,
                gap,
                ResolveEffectiveWidths(children.Count));
            double height = 0d;
            for (var i = 0; i < children.Count; i++)
            {
                children[i].Measure(new Size(widths[i], availableSize.Height));
                height = Math.Max(height, children[i].DesiredSize.Height);
            }

            return new Size(availableSize.Width, height);
        }

        var finiteWidth = double.IsFinite(availableSize.Width);
        var childWidth = finiteWidth ? Math.Max(0d, availableSize.Width) : double.PositiveInfinity;
        double maxChildWidth = 0d;
        double stackedHeight = 0d;
        for (var i = 0; i < children.Count; i++)
        {
            var child = children[i];
            child.Measure(new Size(childWidth, availableSize.Height));
            maxChildWidth = Math.Max(maxChildWidth, child.DesiredSize.Width);
            if (i > 0)
            {
                stackedHeight += gap;
            }

            stackedHeight += child.DesiredSize.Height;
        }

        return new Size(finiteWidth ? availableSize.Width : maxChildWidth, stackedHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var children = GetVisibleChildren();
        if (children.Count == 0)
        {
            return finalSize;
        }

        var gap = EffectiveGap;
        var finiteWidth = double.IsFinite(finalSize.Width);
        var finiteHeight = double.IsFinite(finalSize.Height);
        var width = finiteWidth
            ? finalSize.Width
            : children.Max(child => child.DesiredSize.Width);
        if (IsRow(width))
        {
            var widths = ComputeColumnWidths(
                width,
                children.Count,
                gap,
                ResolveEffectiveWidths(children.Count));
            var rowHeight = finiteHeight
                ? finalSize.Height
                : children.Max(child => child.DesiredSize.Height);
            double x = 0d;
            for (var i = 0; i < children.Count; i++)
            {
                var columnWidth = widths[i];
                children[i].Arrange(new Rect(x, 0d, columnWidth, rowHeight));
                x += columnWidth + gap;
            }

            return new Size(width, finiteHeight ? finalSize.Height : rowHeight);
        }

        double y = 0d;
        foreach (var child in children)
        {
            var childHeight = child.DesiredSize.Height;
            child.Arrange(new Rect(0d, y, width, childHeight));
            y += childHeight + gap;
        }

        if (children.Count > 0)
        {
            y -= gap;
        }

        return new Size(width, finiteHeight ? finalSize.Height : y);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == GapProperty ||
            change.Property == BreakpointProperty ||
            change.Property == ColumnWidthsProperty)
        {
            InvalidateMeasure();
        }
    }

    private double EffectiveGap
    {
        get
        {
            var gap = Gap;
            return double.IsFinite(gap) && gap > 0d ? gap : 0d;
        }
    }

    private double[] ResolveEffectiveWidths(int count)
    {
        var widths = ColumnWidths;
        if (widths is not null &&
            widths.Count == count &&
            ColumnLayout.TryNormalizeWidths(widths, out var normalized))
        {
            return normalized;
        }

        return ColumnLayout.EqualWidths(count);
    }

    private static double[] ComputeColumnWidths(
        double availableWidth,
        int count,
        double gap,
        double[] ratios)
    {
        var totalGap = gap * (count - 1);
        var contentWidth = Math.Max(0d, availableWidth - totalGap);
        if (!double.IsFinite(contentWidth))
        {
            contentWidth = 0d;
        }

        var widths = new double[count];
        for (var i = 0; i < count; i++)
        {
            var ratio = i < ratios.Length ? ratios[i] : 0d;
            var width = contentWidth * ratio;
            if (!double.IsFinite(width) || width <= 0d)
            {
                width = 0d;
            }

            widths[i] = width;
        }

        return widths;
    }

    private bool IsRow(double width)
    {
        return double.IsFinite(width) && width >= Breakpoint;
    }

    private List<Control> GetVisibleChildren()
    {
        var result = new List<Control>();
        foreach (var child in Children)
        {
            if (child.IsVisible)
            {
                result.Add(child);
            }
        }

        return result;
    }
}
