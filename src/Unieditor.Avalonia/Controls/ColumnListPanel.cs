using Avalonia;
using Avalonia.Controls;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Lays out column children side by side with equal widths and a gap when the available width
/// is finite and at least <see cref="Breakpoint"/>. Narrower or infinite widths stack children
/// vertically at full width. Gap and breakpoint are styled properties so styles can bind them
/// to theme tokens without visual constants in code.
/// </summary>
public class ColumnListPanel : Panel
{
    public static readonly StyledProperty<double> GapProperty =
        AvaloniaProperty.Register<ColumnListPanel, double>(nameof(Gap));

    public static readonly StyledProperty<double> BreakpointProperty =
        AvaloniaProperty.Register<ColumnListPanel, double>(nameof(Breakpoint));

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

    protected override Size MeasureOverride(Size availableSize)
    {
        var children = GetVisibleChildren();
        if (children.Count == 0)
        {
            return default;
        }

        var gap = Math.Max(0d, Gap);
        if (IsRow(availableSize.Width))
        {
            var totalGap = gap * (children.Count - 1);
            var columnWidth = Math.Max(0d, (availableSize.Width - totalGap) / children.Count);
            double height = 0d;
            foreach (var child in children)
            {
                child.Measure(new Size(columnWidth, availableSize.Height));
                height = Math.Max(height, child.DesiredSize.Height);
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

        var gap = Math.Max(0d, Gap);
        var finiteWidth = double.IsFinite(finalSize.Width);
        var finiteHeight = double.IsFinite(finalSize.Height);
        var width = finiteWidth
            ? finalSize.Width
            : children.Max(child => child.DesiredSize.Width);
        if (IsRow(width))
        {
            var totalGap = gap * (children.Count - 1);
            var columnWidth = Math.Max(0d, (width - totalGap) / children.Count);
            var rowHeight = finiteHeight
                ? finalSize.Height
                : children.Max(child => child.DesiredSize.Height);
            double x = 0d;
            foreach (var child in children)
            {
                child.Arrange(new Rect(x, 0d, columnWidth, rowHeight));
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
        if (change.Property == GapProperty || change.Property == BreakpointProperty)
        {
            InvalidateMeasure();
        }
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
