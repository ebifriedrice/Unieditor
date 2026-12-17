using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Editing;
using Unieditor.Demo;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class GutterMenuHoverTests
{
    private static (Window Window, UnieditorView View, DemoViewModel Model, LinkCardBlockViewModel Block)
        ShowDemoAtBookmark(double width = 1100, double height = 820)
    {
        var model = new DemoViewModel();
        var view = new UnieditorView { Editor = model.Editor };
        var window = TestThemeSupport.ShowView(view, width, height);
        var block = Assert.IsType<LinkCardBlockViewModel>(model.Editor.Blocks[21]);
        Assert.True(view.Surface.TryGetBlockBounds(block, out var boundsInSurface));
        var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
        scrollViewer.Offset = new Vector(0, Math.Max(0d, boundsInSurface.Top - 120d));
        window.UpdateLayout();
        InputTestSupport.FocusSurface(view.Surface);
        return (window, view, model, block);
    }

    private static Point GutterPointBesidePanel(UnieditorView view)
    {
        var row = Assert.IsType<Unieditor.Avalonia.Controls.BlockRow>(view.ActiveRow);
        var lane = BlockOverlayTestSupport.ControlRectInView(view, row.Lane);
        return new Point(lane.Left + 4d, lane.Top + 4d);
    }

    [AvaloniaFact]
    public void DismissingActionsMenuInGutterKeepsLinkCardHandlesVisible()
    {
        var (window, view, model, block) = ShowDemoAtBookmark();
        try
        {
            var rect = BlockOverlayTestSupport.BlockRectInView(view, block);
            var center = new Point(rect.Left + 80d, rect.Top + rect.Height / 2d);
            BlockOverlayTestSupport.MoveMouse(window, view, center);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);

            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterDragHandle);
            Assert.True(view.IsBlockActionsMenuOpen);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);

            var gutterPoint = GutterPointBesidePanel(view);
            BlockOverlayTestSupport.MoveMouse(window, view, gutterPoint);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);

            BlockOverlayTestSupport.ClickAt(window, view, gutterPoint);
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.False(view.ActionsMenuOverlay.IsVisible);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);
            Assert.True(view.GutterPlusButton.IsVisible);
            Assert.True(view.GutterDragHandle.IsVisible);

            BlockOverlayTestSupport.MoveMouse(
                window,
                view,
                new Point(gutterPoint.X + 4d, gutterPoint.Y + 2d));
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);
        }
        finally
        {
            window.Close();
            model.Dispose();
        }
    }

    [AvaloniaFact]
    public void DismissingInsertMenuInGutterKeepsLinkCardHandlesVisible()
    {
        var (window, view, model, block) = ShowDemoAtBookmark();
        try
        {
            var rect = BlockOverlayTestSupport.BlockRectInView(view, block);
            var center = new Point(rect.Left + 80d, rect.Top + rect.Height / 2d);
            BlockOverlayTestSupport.MoveMouse(window, view, center);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);

            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterPlusButton);
            Assert.True(view.IsBlockInsertMenuOpen);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);

            var gutterPoint = GutterPointBesidePanel(view);
            BlockOverlayTestSupport.MoveMouse(window, view, gutterPoint);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);

            BlockOverlayTestSupport.ClickAt(window, view, gutterPoint);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);
            Assert.True(view.GutterPlusButton.IsVisible);
            Assert.True(view.GutterDragHandle.IsVisible);

            BlockOverlayTestSupport.MoveMouse(
                window,
                view,
                new Point(gutterPoint.X + 4d, gutterPoint.Y + 2d));
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);
        }
        finally
        {
            window.Close();
            model.Dispose();
        }
    }

    [AvaloniaFact]
    public void DismissingMenuWithEscapeWhilePointerRestsInGutterKeepsLinkCardHandlesVisible()
    {
        var (window, view, model, block) = ShowDemoAtBookmark();
        try
        {
            var rect = BlockOverlayTestSupport.BlockRectInView(view, block);
            var center = new Point(rect.Left + 80d, rect.Top + rect.Height / 2d);
            BlockOverlayTestSupport.MoveMouse(window, view, center);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);

            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterDragHandle);
            Assert.True(view.IsBlockActionsMenuOpen);
            var gutterPoint = GutterPointBesidePanel(view);
            BlockOverlayTestSupport.MoveMouse(window, view, gutterPoint);

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);
        }
        finally
        {
            window.Close();
            model.Dispose();
        }
    }

    [AvaloniaFact]
    public void LinkCardGutterHoverWorksWithoutMenuAndLeavingViewStillHidesIt()
    {
        var (window, view, model, block) = ShowDemoAtBookmark();
        try
        {
            var rect = BlockOverlayTestSupport.BlockRectInView(view, block);
            var gutterX = rect.Left - 30d;
            var gutterPoint = new Point(gutterX, rect.Top + rect.Height / 2d);
            Assert.False(rect.Contains(gutterPoint));
            BlockOverlayTestSupport.MoveMouse(window, view, gutterPoint);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);

            window.MouseMove(new Point(-10d, -10d), RawInputModifiers.None);
            window.UpdateLayout();
            Assert.False(view.IsGutterVisible);
            Assert.Null(view.GutterBlock);
        }
        finally
        {
            window.Close();
            model.Dispose();
        }
    }
}
