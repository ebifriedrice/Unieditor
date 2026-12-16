using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

internal static class MobileTestSupport
{
    public const double PhoneWidth = 390d;
    public const double PhoneHeight = 844d;

    public static (Window Window, UnieditorView View, EditorViewModel Editor) ShowPhone(
        string[] lines,
        int caretBlock = 0,
        int caretOffset = 0,
        double width = PhoneWidth,
        double height = PhoneHeight)
    {
        var nodes = new Node[lines.Length];
        for (var i = 0; i < lines.Length; i++)
        {
            nodes[i] = BlockTestSupport.TextBlock(BlockTypes.Paragraph, lines[i]);
        }

        return ShowPhoneDocument(
            BlockTestSupport.Page(nodes),
            new NodePath(caretBlock),
            caretOffset,
            width,
            height);
    }

    public static (Window Window, UnieditorView View, EditorViewModel Editor) ShowPhoneDocument(
        Document document,
        NodePath caretPath,
        int caretOffset,
        double width = PhoneWidth,
        double height = PhoneHeight)
    {
        var editor = BlockTestSupport.EditorAt(document, caretPath, caretOffset);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, width, height);
        window.UpdateLayout();
        InputTestSupport.FocusSurface(view.Surface);
        Pump(window);
        return (window, view, editor);
    }

    public static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    public static Point WindowPoint(Window window, UnieditorView view, Point pointInView)
    {
        var translated = view.TranslatePoint(pointInView, window);
        Assert.NotNull(translated);
        return translated!.Value;
    }

    public static void TouchTapSurface(
        Window window,
        UnieditorView view,
        int blockIndex = 0,
        double fractionX = 0.25)
    {
        window.UpdateLayout();
        var block = Assert.IsAssignableFrom<TextBlockViewModel>(view.Editor!.Blocks[blockIndex]);
        var line = Assert.IsType<RichTextLine>(view.Surface.FindLine(block));
        var surfacePoint = InputTestSupport.LinePointSurface(view.Surface, line, fractionX);
        var windowPoint = view.Surface.TranslatePoint(surfacePoint, window);
        Assert.NotNull(windowPoint);
        using var touch = window.TouchBegin(windowPoint.Value, RawInputModifiers.None);
        window.TouchEnd(touch, windowPoint.Value, RawInputModifiers.None);
        Pump(window);
    }

    public static void MouseClickSurface(
        Window window,
        UnieditorView view,
        int blockIndex = 0,
        double fractionX = 0.25)
    {
        window.UpdateLayout();
        var block = Assert.IsAssignableFrom<TextBlockViewModel>(view.Editor!.Blocks[blockIndex]);
        var line = Assert.IsType<RichTextLine>(view.Surface.FindLine(block));
        var surfacePoint = InputTestSupport.LinePointSurface(view.Surface, line, fractionX);
        var windowPoint = view.Surface.TranslatePoint(surfacePoint, window);
        Assert.NotNull(windowPoint);
        InputTestSupport.Click(window, windowPoint.Value);
        Pump(window);
    }

    public static void SetCaret(Window window, EditorViewModel editor, NodePath path, int offset = 0)
    {
        editor.SetCaret(new DocumentPosition(path, offset));
        Pump(window);
    }

    public static void TouchTapControl(Window window, UnieditorView view, Control control)
    {
        Assert.True(control.IsEffectivelyVisible, $"{control} should be visible.");
        Assert.True(control.Bounds.Width > 0d && control.Bounds.Height > 0d, $"{control} has no bounds.");
        var rect = BlockOverlayTestSupport.ControlRectInView(view, control);
        TouchTapPoint(window, view, rect.Center);
    }

    public static void TouchTapPoint(Window window, UnieditorView view, Point pointInView)
    {
        var windowPoint = WindowPoint(window, view, pointInView);
        using var touch = window.TouchBegin(windowPoint, RawInputModifiers.None);
        window.TouchEnd(touch, windowPoint, RawInputModifiers.None);
        Pump(window);
    }

    public static void TouchDrag(
        Window window,
        UnieditorView view,
        Point startInView,
        Point endInView,
        int steps = 6)
    {
        var start = WindowPoint(window, view, startInView);
        var end = WindowPoint(window, view, endInView);
        using var touch = window.TouchBegin(start, RawInputModifiers.None);
        for (var i = 1; i <= steps; i++)
        {
            double t = (double)i / steps;
            var point = new Point(
                start.X + (end.X - start.X) * t,
                start.Y + (end.Y - start.Y) * t);
            window.TouchMove(touch, point, RawInputModifiers.None);
        }

        window.TouchEnd(touch, end, RawInputModifiers.None);
        Pump(window);
    }

    public static void TouchTapToolbarButton(
        Window window,
        UnieditorView view,
        string automationName)
    {
        var button = ToolbarButton(view, automationName);
        button.BringIntoView();
        Pump(window);
        TouchTapControl(window, view, button);
    }

    public static Button ToolbarButton(UnieditorView view, string automationName)
    {
        return view.MobileToolbarView.GetVisualDescendants()
            .OfType<Button>()
            .Single(button =>
                button.IsEffectivelyVisible &&
                AutomationProperties.GetName(button) == automationName);
    }

    public static void TouchTapSheetRow(Window window, UnieditorView view, string title)
    {
        var row = SheetRow(view, title);
        row.BringIntoView();
        Pump(window);
        TouchTapControl(window, view, row);
    }

    public static Border PopoverCard(UnieditorView view, Control sheet)
    {
        return sheet.GetVisualDescendants()
            .OfType<Border>()
            .Single(border => border.Classes.Contains("mobile-popover-card"));
    }

    public static Button SheetRow(UnieditorView view, string title)
    {
        return view.MobileSheetView.GetVisualDescendants()
            .OfType<Button>()
            .Single(button =>
                button.Classes.Contains("mobile-sheet-row") &&
                AutomationProperties.GetName(button) == title);
    }

    public static List<Button> SheetRows(UnieditorView view)
    {
        return view.MobileSheetView.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => button.Classes.Contains("mobile-sheet-row"))
            .ToList();
    }

    public static List<string> SheetSectionHeaders(UnieditorView view)
    {
        return view.MobileSheetView.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(block => block.Classes.Contains("mobile-sheet-section-header"))
            .Select(block => block.Text ?? string.Empty)
            .ToList();
    }

    public static Button ColorSwatch(UnieditorView view, string accessibleName)
    {
        return view.MobileColorSheetView.GetVisualDescendants()
            .OfType<Button>()
            .Single(button =>
                button.Classes.Contains("mobile-color-swatch") &&
                AutomationProperties.GetName(button) == accessibleName);
    }

    public static List<Button> ColorSwatches(UnieditorView view)
    {
        return view.MobileColorSheetView.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => button.Classes.Contains("mobile-color-swatch"))
            .ToList();
    }

    public static string PlainText(EditorViewModel editor, NodePath path)
    {
        var node = editor.State.Document.GetNode(path);
        return node.Delta?.PlainText ?? string.Empty;
    }
}
