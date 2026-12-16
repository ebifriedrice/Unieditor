using Avalonia;
using Avalonia.Controls;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Gives its child a fixed width-to-height ratio (16:9 by default) while filling the available
/// width, centering the child if the available height is smaller than the derived height.
/// Used for the video player surface so controls overlay a responsive viewport without
/// platform-specific aspect-ratio layout primitives.
/// </summary>
public class AspectRatioDecorator : Decorator
{
    public static readonly StyledProperty<double> RatioProperty =
        AvaloniaProperty.Register<AspectRatioDecorator, double>(nameof(Ratio), 16d / 9d);

    public double Ratio
    {
        get => GetValue(RatioProperty);
        set => SetValue(RatioProperty, value);
    }

    static AspectRatioDecorator()
    {
        AffectsMeasure<AspectRatioDecorator>(RatioProperty);
        AffectsArrange<AspectRatioDecorator>(RatioProperty);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var ratio = Ratio > 0d ? Ratio : 16d / 9d;
        var width = double.IsInfinity(availableSize.Width) ? 0d : Math.Max(0d, availableSize.Width);
        var height = width / ratio;
        if (!double.IsInfinity(availableSize.Height) && availableSize.Height > 0d && height > availableSize.Height)
        {
            height = availableSize.Height;
            width = height * ratio;
        }

        var size = new Size(Math.Max(0d, width), Math.Max(0d, height));
        Child?.Measure(size);
        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var ratio = Ratio > 0d ? Ratio : 16d / 9d;
        var width = Math.Max(0d, finalSize.Width);
        var height = width / ratio;
        if (finalSize.Height > 0d && height > finalSize.Height)
        {
            height = finalSize.Height;
            width = height * ratio;
        }

        if (Child is not null)
        {
            var rect = new Rect(
                (finalSize.Width - width) / 2d,
                (finalSize.Height - height) / 2d,
                width,
                height);
            Child.Arrange(rect);
        }

        return finalSize;
    }
}
