using Unieditor.Core.Documents;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class TableColumnSizingTests
{
    [Fact]
    public void ResolveDisplayWidthsReturnsEmptyForMissingOrEmptyInput()
    {
        Assert.Empty(TableColumnSizing.ResolveDisplayWidths(null, 600d, 1d));
        Assert.Empty(TableColumnSizing.ResolveDisplayWidths(Array.Empty<double>(), 600d, 1d));
    }

    [Fact]
    public void ResolveDisplayWidthsKeepsIntrinsicWidthsWhenTheyOverflowAvailableWidth()
    {
        var widths = TableColumnSizing.ResolveDisplayWidths([400d, 500d], 600d, 1d);

        Assert.Equal([400d, 500d], widths);
    }

    [Fact]
    public void ResolveDisplayWidthsDistributesSurplusProportionally()
    {
        var widths = TableColumnSizing.ResolveDisplayWidths([100d, 300d], 501d, 1d, minWidth: 50d);

        Assert.Equal(125d, widths[0], precision: 6);
        Assert.Equal(375d, widths[1], precision: 6);
        Assert.Equal(501d, widths[0] + widths[1] + 1d, precision: 6);
    }

    [Fact]
    public void ResolveDisplayWidthsStretchesSingleColumnToFillAvailableWidth()
    {
        var widths = TableColumnSizing.ResolveDisplayWidths([220d], 500d, 1d);

        Assert.Equal(500d, Assert.Single(widths), precision: 6);
    }

    [Fact]
    public void ResolveDisplayWidthsClampsMinimumAndDefaultsInvalidWidthsBeforeFilling()
    {
        var widths = TableColumnSizing.ResolveDisplayWidths(
            [50d, double.NaN, 300d],
            1000d,
            10d,
            minWidth: 120d);

        Assert.Equal(120d * 980d / 640d, widths[0], precision: 6);
        Assert.Equal(220d * 980d / 640d, widths[1], precision: 6);
        Assert.Equal(300d * 980d / 640d, widths[2], precision: 6);
        Assert.Equal(1000d, widths[0] + widths[1] + widths[2] + 20d, precision: 6);
    }

    [Fact]
    public void ResolveDisplayWidthsKeepsIntrinsicWidthsWhenAvailableWidthIsUnusable()
    {
        Assert.Equal([220d, 220d], TableColumnSizing.ResolveDisplayWidths([220d, 220d], double.NaN, 1d));
        Assert.Equal([220d, 220d], TableColumnSizing.ResolveDisplayWidths([220d, 220d], double.PositiveInfinity, 1d));
        Assert.Equal([220d, 220d], TableColumnSizing.ResolveDisplayWidths([220d, 220d], 0d, 1d));
        Assert.Equal([220d, 220d], TableColumnSizing.ResolveDisplayWidths([220d, 220d], -10d, 1d));
    }

    [Fact]
    public void ResolveDisplayWidthsTreatsExactFitAsIntrinsicAndNegativeGapAsZero()
    {
        Assert.Equal(
            [220d, 220d],
            TableColumnSizing.ResolveDisplayWidths([220d, 220d], 441d, 1d));

        var widths = TableColumnSizing.ResolveDisplayWidths([200d, 200d], 500d, -5d);

        Assert.Equal([250d, 250d], widths);
    }
}
