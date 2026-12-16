using Avalonia;
using Unieditor.Avalonia.Controls;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class OverlayPlacementTests
{
    private static readonly Rect Viewport = new(0, 0, 800, 600);

    [Fact]
    public void PlacesBelowStartWhenPreferredSideFits()
    {
        var result = OverlayPlacement.Place(
            new Rect(100, 100, 80, 20),
            new Size(200, 100),
            Viewport,
            new OverlayPlacementOptions
            {
                PreferredSide = OverlaySide.Below,
                HorizontalAlignment = OverlayAlignment.Start,
                Gap = 6,
                ViewportInset = 8,
            });

        Assert.Equal(new Point(100, 126), result.Position);
        Assert.Equal(new Rect(100, 126, 200, 100), result.Bounds);
        Assert.Equal(OverlaySide.Below, result.Side);
        Assert.False(result.Flipped);
    }

    [Fact]
    public void PlacesAboveWhenPreferredSideFits()
    {
        var result = OverlayPlacement.Place(
            new Rect(100, 300, 80, 20),
            new Size(200, 100),
            Viewport,
            new OverlayPlacementOptions
            {
                PreferredSide = OverlaySide.Above,
                Gap = 4,
                ViewportInset = 8,
            });

        Assert.Equal(new Point(100, 196), result.Position);
        Assert.Equal(OverlaySide.Above, result.Side);
        Assert.False(result.Flipped);
    }

    [Fact]
    public void FlipsBelowToAboveWhenAnchorIsNearBottom()
    {
        var result = OverlayPlacement.Place(
            new Rect(100, 560, 80, 20),
            new Size(200, 100),
            Viewport,
            new OverlayPlacementOptions
            {
                PreferredSide = OverlaySide.Below,
                Gap = 6,
                ViewportInset = 8,
            });

        Assert.Equal(new Point(100, 454), result.Position);
        Assert.Equal(OverlaySide.Above, result.Side);
        Assert.True(result.Flipped);
    }

    [Fact]
    public void FlipsAboveToBelowWhenAnchorIsNearTop()
    {
        var result = OverlayPlacement.Place(
            new Rect(100, 20, 80, 20),
            new Size(200, 100),
            Viewport,
            new OverlayPlacementOptions
            {
                PreferredSide = OverlaySide.Above,
                Gap = 6,
                ViewportInset = 8,
            });

        Assert.Equal(new Point(100, 46), result.Position);
        Assert.Equal(OverlaySide.Below, result.Side);
        Assert.True(result.Flipped);
    }

    [Fact]
    public void HorizontalAlignmentsFollowAnchorStartCenterAndEnd()
    {
        var anchor = new Rect(300, 100, 80, 20);
        var popup = new Size(200, 100);

        var start = OverlayPlacement.Place(
            anchor,
            popup,
            Viewport,
            new OverlayPlacementOptions { HorizontalAlignment = OverlayAlignment.Start });
        var center = OverlayPlacement.Place(
            anchor,
            popup,
            Viewport,
            new OverlayPlacementOptions { HorizontalAlignment = OverlayAlignment.Center });
        var end = OverlayPlacement.Place(
            anchor,
            popup,
            Viewport,
            new OverlayPlacementOptions { HorizontalAlignment = OverlayAlignment.End });

        Assert.Equal(300d, start.Position.X);
        Assert.Equal(240d, center.Position.X);
        Assert.Equal(180d, end.Position.X);
        Assert.Equal(120d, start.Position.Y);
        Assert.Equal(120d, center.Position.Y);
        Assert.Equal(120d, end.Position.Y);
    }

    [Fact]
    public void ClampsHorizontallyAtBothViewportEdges()
    {
        var left = OverlayPlacement.Place(
            new Rect(2, 100, 80, 20),
            new Size(200, 100),
            Viewport,
            new OverlayPlacementOptions
            {
                HorizontalAlignment = OverlayAlignment.Center,
                ViewportInset = 8,
            });
        Assert.Equal(8d, left.Position.X);

        var right = OverlayPlacement.Place(
            new Rect(790, 100, 8, 20),
            new Size(200, 100),
            Viewport,
            new OverlayPlacementOptions
            {
                HorizontalAlignment = OverlayAlignment.Start,
                ViewportInset = 8,
            });
        Assert.Equal(592d, right.Position.X);
    }

    [Fact]
    public void ClampsVerticallyWhenNeitherSideFits()
    {
        var viewport = new Rect(0, 0, 800, 120);
        var result = OverlayPlacement.Place(
            new Rect(300, 40, 80, 20),
            new Size(200, 100),
            viewport,
            new OverlayPlacementOptions
            {
                PreferredSide = OverlaySide.Below,
                Gap = 4,
                ViewportInset = 8,
            });

        Assert.Equal(new Point(300, 12), result.Position);
        Assert.Equal(new Rect(300, 12, 200, 100), result.Bounds);
        Assert.Equal(OverlaySide.Below, result.Side);
        Assert.False(result.Flipped);
    }

    [Fact]
    public void ChoosesRoomierSideAndClampsWhenNeitherSideFits()
    {
        var viewport = new Rect(0, 0, 800, 120);
        var result = OverlayPlacement.Place(
            new Rect(300, 70, 80, 20),
            new Size(200, 100),
            viewport,
            new OverlayPlacementOptions
            {
                PreferredSide = OverlaySide.Below,
                Gap = 4,
                ViewportInset = 8,
            });

        Assert.Equal(8d, result.Position.Y);
        Assert.Equal(OverlaySide.Above, result.Side);
        Assert.True(result.Flipped);
    }

    [Fact]
    public void TinyViewportClampsToInsetStartAndKeepsPopupSize()
    {
        var result = OverlayPlacement.Place(
            new Rect(2, 2, 4, 4),
            new Size(100, 100),
            new Rect(0, 0, 10, 10),
            new OverlayPlacementOptions { ViewportInset = 2 });

        Assert.Equal(new Point(2, 2), result.Position);
        Assert.Equal(new Rect(2, 2, 100, 100), result.Bounds);
    }

    [Fact]
    public void PopupLargerThanViewportAnchorsAtInsetStart()
    {
        var result = OverlayPlacement.Place(
            new Rect(40, 40, 20, 20),
            new Size(200, 200),
            new Rect(0, 0, 100, 100),
            new OverlayPlacementOptions { ViewportInset = 10 });

        Assert.Equal(new Point(10, 10), result.Position);
        Assert.Equal(new Rect(10, 10, 200, 200), result.Bounds);
    }

    [Fact]
    public void ZeroSizedPopupStillHonorsAlignmentAndGap()
    {
        var anchor = new Rect(100, 100, 80, 20);

        var start = OverlayPlacement.Place(
            anchor,
            new Size(0, 0),
            Viewport,
            new OverlayPlacementOptions
            {
                HorizontalAlignment = OverlayAlignment.Start,
                Gap = 6,
                ViewportInset = 8,
            });
        var center = OverlayPlacement.Place(
            anchor,
            new Size(0, 0),
            Viewport,
            new OverlayPlacementOptions { HorizontalAlignment = OverlayAlignment.Center });
        var end = OverlayPlacement.Place(
            anchor,
            new Size(0, 0),
            Viewport,
            new OverlayPlacementOptions { HorizontalAlignment = OverlayAlignment.End });

        Assert.Equal(new Point(100, 126), start.Position);
        Assert.Equal(OverlaySide.Below, start.Side);
        Assert.False(start.Flipped);
        Assert.Equal(140d, center.Position.X);
        Assert.Equal(180d, end.Position.X);
        Assert.Equal(new Rect(100, 126, 0, 0), start.Bounds);
    }

    [Fact]
    public void InsetWiderThanTinyViewportCollapsesAvailableAreaToInsetStart()
    {
        var result = OverlayPlacement.Place(
            new Rect(0, 0, 0, 0),
            new Size(10, 10),
            new Rect(0, 0, 20, 20),
            new OverlayPlacementOptions { ViewportInset = 50 });

        Assert.Equal(new Point(50, 50), result.Position);
        Assert.Equal(new Rect(50, 50, 10, 10), result.Bounds);
    }

    [Fact]
    public void ConvenienceOverloadMatchesOptionsOverload()
    {
        var anchor = new Rect(100, 100, 80, 20);
        var popup = new Size(200, 100);

        var convenience = OverlayPlacement.Place(
            anchor,
            popup,
            Viewport,
            OverlaySide.Below,
            OverlayAlignment.End,
            6,
            8);
        var options = OverlayPlacement.Place(
            anchor,
            popup,
            Viewport,
            new OverlayPlacementOptions
            {
                PreferredSide = OverlaySide.Below,
                HorizontalAlignment = OverlayAlignment.End,
                Gap = 6,
                ViewportInset = 8,
            });

        Assert.Equal(options, convenience);
    }
}
