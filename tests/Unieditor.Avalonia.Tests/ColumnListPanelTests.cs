using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Unieditor.Avalonia.Controls;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class ColumnListPanelTests
{
    [AvaloniaFact]
    public void PanelLaysOutEqualColumnsWideStacksNarrowAndHandlesInfiniteWidth()
    {
        var panel = new ColumnListPanel { Gap = 10d, Breakpoint = 100d };
        var first = new Border { Child = new Canvas { Width = 30d, Height = 20d } };
        var second = new Border { Child = new Canvas { Width = 30d, Height = 30d } };
        panel.Children.Add(first);
        panel.Children.Add(second);

        panel.Measure(new Size(200d, 100d));
        panel.Arrange(new Rect(0d, 0d, 200d, 40d));
        Assert.Equal(new Rect(0d, 0d, 95d, 40d), first.Bounds);
        Assert.Equal(new Rect(105d, 0d, 95d, 40d), second.Bounds);

        panel.Measure(new Size(80d, 100d));
        panel.Arrange(new Rect(0d, 0d, 80d, 100d));
        Assert.Equal(new Rect(0d, 0d, 80d, 20d), first.Bounds);
        Assert.Equal(new Rect(0d, 30d, 80d, 30d), second.Bounds);

        panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Assert.True(double.IsFinite(panel.DesiredSize.Width));
        Assert.True(double.IsFinite(panel.DesiredSize.Height));
        Assert.Equal(30d, panel.DesiredSize.Width);
        Assert.Equal(60d, panel.DesiredSize.Height);
    }
}
