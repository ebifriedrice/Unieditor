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

    [AvaloniaFact]
    public void PanelLaysOutProportionalColumnWidthsInRow()
    {
        var panel = new ColumnListPanel
        {
            Gap = 10d,
            Breakpoint = 100d,
            ColumnWidths = new[] { 0.25d, 0.75d },
        };
        var first = new Border { Child = new Canvas { Width = 30d, Height = 20d } };
        var second = new Border { Child = new Canvas { Width = 30d, Height = 30d } };
        panel.Children.Add(first);
        panel.Children.Add(second);

        panel.Measure(new Size(200d, 100d));
        panel.Arrange(new Rect(0d, 0d, 200d, 40d));

        AssertRectClose(new Rect(0d, 0d, 47.5d, 40d), first.Bounds);
        AssertRectClose(new Rect(57.5d, 0d, 142.5d, 40d), second.Bounds);
        Assert.Equal(new[] { 0.25d, 0.75d }, panel.EffectiveWidths);

        panel.ColumnWidths = new[] { 0.2d, 0.3d, 0.5d };
        var third = new Border { Child = new Canvas { Width = 10d, Height = 10d } };
        panel.Children.Add(third);

        panel.Measure(new Size(210d, 100d));
        panel.Arrange(new Rect(0d, 0d, 210d, 40d));

        AssertRectClose(new Rect(0d, 0d, 38d, 40d), first.Bounds);
        AssertRectClose(new Rect(48d, 0d, 57d, 40d), second.Bounds);
        AssertRectClose(new Rect(115d, 0d, 95d, 40d), third.Bounds);
    }

    [AvaloniaFact]
    public void PanelFallsBackToEqualWidthsForMalformedColumnWidths()
    {
        double[]?[] malformed =
        [
            null,
            [],
            [0.25d],
            [0.25d, 0.75d, 0.5d],
            [0d, 1d],
            [-1d, 2d],
            [double.NaN, 0.5d],
            [0.5d, double.PositiveInfinity],
            [0.5d, double.NegativeInfinity],
        ];

        foreach (var widths in malformed)
        {
            var panel = new ColumnListPanel { Gap = 10d, Breakpoint = 100d, ColumnWidths = widths };
            var first = new Border { Child = new Canvas { Width = 30d, Height = 20d } };
            var second = new Border { Child = new Canvas { Width = 30d, Height = 30d } };
            panel.Children.Add(first);
            panel.Children.Add(second);

            panel.Measure(new Size(200d, 100d));
            panel.Arrange(new Rect(0d, 0d, 200d, 40d));

            Assert.Equal(new Rect(0d, 0d, 95d, 40d), first.Bounds);
            Assert.Equal(new Rect(105d, 0d, 95d, 40d), second.Bounds);
        }
    }

    [AvaloniaFact]
    public void PanelStacksFullWidthAtNarrowWidthEvenWithStoredRatiosAndHandlesInfiniteWidth()
    {
        var panel = new ColumnListPanel
        {
            Gap = 10d,
            Breakpoint = 100d,
            ColumnWidths = new[] { 0.25d, 0.75d },
        };
        var first = new Border { Child = new Canvas { Width = 30d, Height = 20d } };
        var second = new Border { Child = new Canvas { Width = 30d, Height = 30d } };
        panel.Children.Add(first);
        panel.Children.Add(second);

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

    [AvaloniaFact]
    public void PanelUpdatesLayoutWhenColumnWidthsChange()
    {
        var panel = new ColumnListPanel { Gap = 10d, Breakpoint = 100d };
        var first = new Border { Child = new Canvas { Width = 30d, Height = 20d } };
        var second = new Border { Child = new Canvas { Width = 30d, Height = 20d } };
        panel.Children.Add(first);
        panel.Children.Add(second);

        panel.Measure(new Size(200d, 100d));
        panel.Arrange(new Rect(0d, 0d, 200d, 40d));
        Assert.Equal(new Rect(0d, 0d, 95d, 40d), first.Bounds);

        panel.ColumnWidths = new[] { 0.25d, 0.75d };
        panel.Measure(new Size(200d, 100d));
        panel.Arrange(new Rect(0d, 0d, 200d, 40d));
        AssertRectClose(new Rect(0d, 0d, 47.5d, 40d), first.Bounds);
        AssertRectClose(new Rect(57.5d, 0d, 142.5d, 40d), second.Bounds);
    }

    private static void AssertRectClose(Rect expected, Rect actual)
    {
        const double tolerance = 1d;
        Assert.InRange(actual.X, expected.X - tolerance, expected.X + tolerance);
        Assert.InRange(actual.Y, expected.Y - tolerance, expected.Y + tolerance);
        Assert.InRange(actual.Width, expected.Width - tolerance, expected.Width + tolerance);
        Assert.InRange(actual.Height, expected.Height - tolerance, expected.Height + tolerance);
    }
}
