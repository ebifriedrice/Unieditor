using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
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

    [AvaloniaFact]
    public void PanelHitTestsSplitterZonesOnlyInRowLayout()
    {
        var panel = new ColumnListPanel
        {
            Gap = 16d,
            Breakpoint = 100d,
            ColumnWidths = new[] { 0.25d, 0.75d },
        };
        var first = new Border { Child = new Canvas { Width = 30d, Height = 20d } };
        var second = new Border { Child = new Canvas { Width = 30d, Height = 20d } };
        panel.Children.Add(first);
        panel.Children.Add(second);

        panel.Measure(new Size(200d, 100d));
        panel.Arrange(new Rect(0d, 0d, 200d, 40d));

        var gapCenterX = (first.Bounds.Right + second.Bounds.Left) / 2d;
        Assert.True(panel.TryHitSplitter(new Point(gapCenterX, 20d), out var splitterIndex));
        Assert.Equal(0, splitterIndex);
        Assert.True(panel.TryHitSplitter(new Point(gapCenterX + 4.9d, 20d), out _));
        Assert.False(panel.TryHitSplitter(new Point(gapCenterX + 5.1d, 20d), out _));
        Assert.False(panel.TryHitSplitter(new Point(first.Bounds.Left + 10d, 20d), out _));
        Assert.False(panel.TryHitSplitter(new Point(gapCenterX, -1d), out _));
        Assert.False(panel.TryHitSplitter(new Point(gapCenterX, 50d), out _));

        panel.Measure(new Size(80d, 100d));
        panel.Arrange(new Rect(0d, 0d, 80d, 100d));
        Assert.False(panel.TryHitSplitter(new Point(40d, 20d), out _));

        var noGapPanel = new ColumnListPanel
        {
            Gap = 0d,
            Breakpoint = 100d,
            ColumnWidths = new[] { 0.5d, 0.5d },
        };
        noGapPanel.Children.Add(new Border { Child = new Canvas { Width = 30d, Height = 20d } });
        noGapPanel.Children.Add(new Border { Child = new Canvas { Width = 30d, Height = 20d } });
        noGapPanel.Measure(new Size(200d, 100d));
        noGapPanel.Arrange(new Rect(0d, 0d, 200d, 40d));
        Assert.False(noGapPanel.TryHitSplitter(new Point(100d, 20d), out _));
    }

    [AvaloniaFact]
    public void PanelClampsSplitterDragSensiblyWhenTwoMinimumsDoNotFit()
    {
        var panel = new ColumnListPanel
        {
            Gap = 10d,
            Breakpoint = 100d,
            MinColumnWidth = 96d,
            ColumnWidths = new[] { 0.25d, 0.75d },
        };
        var first = new Border { Child = new Canvas { Width = 30d, Height = 20d } };
        var second = new Border { Child = new Canvas { Width = 30d, Height = 20d } };
        panel.Children.Add(first);
        panel.Children.Add(second);
        var window = new Window
        {
            Width = 160d,
            Height = 80d,
            Content = panel,
        };
        window.Show();
        try
        {
            window.UpdateLayout();
            var local = new Point(
                (first.Bounds.Right + second.Bounds.Left) / 2d,
                first.Bounds.Height / 2d);
            Assert.True(panel.TryHitSplitter(local, out _));
            var point = panel.TranslatePoint(local, window);
            Assert.NotNull(point);

            double[]? committed = null;
            panel.ResizeCommitted += (_, e) =>
            {
                committed = e.Widths.ToArray();
                panel.ColumnWidths = e.Widths;
            };
            var end = new Point(point.Value.X + 1000d, point.Value.Y);
            window.MouseDown(point.Value, MouseButton.Left, RawInputModifiers.None);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            window.UpdateLayout();

            Assert.True(double.IsFinite(first.Bounds.Width));
            Assert.True(double.IsFinite(second.Bounds.Width));
            Assert.True(first.Bounds.Width >= 0d);
            Assert.True(second.Bounds.Width >= 0d);
            Assert.InRange(Math.Abs(first.Bounds.Width - second.Bounds.Width), 0d, 1d);

            window.MouseUp(end, MouseButton.Left, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.NotNull(committed);
            Assert.Equal(0.5d, committed![0], 6);
            Assert.Equal(0.5d, committed[1], 6);
            Assert.InRange(Math.Abs(first.Bounds.Width - second.Bounds.Width), 0d, 1d);
        }
        finally
        {
            window.Close();
        }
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
