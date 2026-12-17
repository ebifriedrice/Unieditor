using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.Avalonia.Tests;

internal static class BlockOverlayTestSupport
{
    public static (Window Window, UnieditorView View, EditorViewModel Editor) ShowView(
        string[] lines,
        double width = 920,
        double height = 600,
        ResourceDictionary? overrides = null,
        ILongPressScheduler? longPressScheduler = null)
    {
        var nodes = new Node[lines.Length];
        for (var i = 0; i < lines.Length; i++)
        {
            nodes[i] = BlockTestSupport.TextBlock(BlockTypes.Paragraph, lines[i]);
        }

        var document = BlockTestSupport.Page(nodes);
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var view = CreateView(editor, longPressScheduler);
        var window = TestThemeSupport.ShowView(view, width, height, overrides);
        window.UpdateLayout();
        InputTestSupport.FocusSurface(view.Surface);
        return (window, view, editor);
    }

    public static (Window Window, UnieditorView View, EditorViewModel Editor) ShowDocument(
        Document document,
        NodePath selectionPath,
        int offset = 0,
        double width = 920,
        double height = 600,
        ResourceDictionary? overrides = null,
        ILongPressScheduler? longPressScheduler = null)
    {
        var editor = BlockTestSupport.EditorAt(document, selectionPath, offset);
        var view = CreateView(editor, longPressScheduler);
        var window = TestThemeSupport.ShowView(view, width, height, overrides);
        window.UpdateLayout();
        InputTestSupport.FocusSurface(view.Surface);
        return (window, view, editor);
    }

    private static UnieditorView CreateView(EditorViewModel editor, ILongPressScheduler? longPressScheduler)
    {
        var view = new UnieditorView { Editor = editor };
        if (longPressScheduler is not null)
        {
            view.Surface.SetLongPressScheduler(longPressScheduler);
        }

        return view;
    }

    public static Rect BlockRectInView(UnieditorView view, BlockViewModel block)
    {
        Assert.True(view.Surface.TryGetBlockBounds(block, out var inSurface));
        var topLeft = view.Surface.TranslatePoint(inSurface.TopLeft, view);
        var bottomRight = view.Surface.TranslatePoint(inSurface.BottomRight, view);
        Assert.NotNull(topLeft);
        Assert.NotNull(bottomRight);
        return new Rect(
            Math.Min(topLeft.Value.X, bottomRight.Value.X),
            Math.Min(topLeft.Value.Y, bottomRight.Value.Y),
            Math.Abs(bottomRight.Value.X - topLeft.Value.X),
            Math.Abs(bottomRight.Value.Y - topLeft.Value.Y));
    }

    public static Rect ControlRectInView(UnieditorView view, Control control)
    {
        var topLeft = control.TranslatePoint(default, view);
        var bottomRight = control.TranslatePoint(
            new Point(control.Bounds.Width, control.Bounds.Height),
            view);
        Assert.NotNull(topLeft);
        Assert.NotNull(bottomRight);
        return new Rect(
            Math.Min(topLeft.Value.X, bottomRight.Value.X),
            Math.Min(topLeft.Value.Y, bottomRight.Value.Y),
            Math.Abs(bottomRight.Value.X - topLeft.Value.X),
            Math.Abs(bottomRight.Value.Y - topLeft.Value.Y));
    }

    public static Point WindowPoint(UnieditorView view, Window window, Point pointInView)
    {
        var translated = view.TranslatePoint(pointInView, window);
        Assert.NotNull(translated);
        return translated!.Value;
    }

    public static void MoveMouse(Window window, UnieditorView view, Point pointInView)
    {
        window.MouseMove(WindowPoint(view, window, pointInView), RawInputModifiers.None);
        window.UpdateLayout();
    }

    public static Point BlockCenterInView(UnieditorView view, BlockViewModel block)
    {
        var rect = BlockRectInView(view, block);
        return new Point(rect.Left + Math.Min(100d, rect.Width / 2d), rect.Top + rect.Height / 2d);
    }

    public static void HoverBlock(Window window, UnieditorView view, BlockViewModel block)
    {
        MoveMouse(window, view, BlockCenterInView(view, block));
        Assert.True(view.IsGutterVisible);
        Assert.Same(block, view.GutterBlock);
    }

    public static void MoveThroughGutterGap(
        Window window,
        UnieditorView view,
        BlockViewModel block,
        Control target)
    {
        var blockRect = BlockRectInView(view, block);
        var laneRect = ControlRectInView(view, view.GutterPanel);
        var dragRect = ControlRectInView(view, view.GutterDragHandle);
        var targetRect = ControlRectInView(view, target);
        var row = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(block));
        var rowRect = ControlRectInView(view, row);
        double y = targetRect.Center.Y;
        var start = new Point(blockRect.Left + Math.Min(60d, blockRect.Width / 2d), y);
        Assert.True(blockRect.Contains(start));
        Assert.Equal(blockRect.Left, laneRect.Right, precision: 1);
        Assert.Equal(blockRect.Left - 52d, laneRect.Left, precision: 1);
        Assert.Equal(blockRect.Left - 4d, dragRect.Right, precision: 1);
        Assert.True(rowRect.Contains(laneRect));

        // The trailing gap before the content is part of the lane/row, not a shared
        // page-level overlay corridor; moving through it must keep the row active.
        var gapSamples = new[]
        {
            new Point(blockRect.Left - 0.25d, y),
            new Point((dragRect.Right + blockRect.Left) / 2d, y),
            new Point(dragRect.Right + 0.25d, y),
        };
        Assert.All(gapSamples, gap =>
        {
            Assert.False(blockRect.Contains(gap));
            Assert.True(laneRect.Contains(gap));
            Assert.True(rowRect.Contains(gap));
        });

        var xs = new SortedSet<double>(Comparer<double>.Create((a, b) => b.CompareTo(a)));
        for (double x = start.X; x > targetRect.Center.X; x -= 2d)
        {
            xs.Add(x);
        }

        xs.Add(targetRect.Center.X);
        foreach (var gap in gapSamples)
        {
            xs.Add(gap.X);
        }

        foreach (var x in xs)
        {
            MoveMouse(window, view, new Point(x, y));
            Assert.True(view.IsGutterVisible, $"Lane hid at x={x:0.##}.");
            Assert.Same(block, view.GutterBlock);
            Assert.Same(row, view.ActiveRow);
        }

        MoveMouse(window, view, targetRect.Center);
        Assert.True(view.IsGutterVisible);
        Assert.Same(block, view.GutterBlock);
    }

    public static void ClickControlInView(Window window, UnieditorView view, Control control)
    {
        var rect = ControlRectInView(view, control);
        InputTestSupport.Click(window, WindowPoint(view, window, rect.Center));
        window.UpdateLayout();
    }

    public static void ClickAt(Window window, UnieditorView view, Point pointInView)
    {
        InputTestSupport.Click(window, WindowPoint(view, window, pointInView));
        window.UpdateLayout();
    }

    public static List<Button> MenuRows(UnieditorView view)
    {
        return view.ActionsMenuView.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => button.Classes.Contains("menu-row") && !button.Classes.Contains("no-results"))
            .ToList();
    }

    public static Button ActionRowNamed(UnieditorView view, string name)
    {
        return MenuRows(view).Single(row => AutomationProperties.GetName(row) == name);
    }

    public static List<string> SectionHeaders(UnieditorView view)
    {
        return view.ActionsMenuView.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(block => block.Classes.Contains("menu-section-header"))
            .Select(block => block.Text ?? string.Empty)
            .ToList();
    }

    public static void OpenActionsByHandle(Window window, UnieditorView view, BlockViewModel block)
    {
        HoverBlock(window, view, block);
        ClickControlInView(window, view, view.GutterDragHandle);
        Assert.True(view.IsBlockActionsMenuOpen);
        Assert.Same(block, view.ActionsMenuView.TargetBlock);
    }
}
