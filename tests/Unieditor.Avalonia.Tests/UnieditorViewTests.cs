using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Editing;
using Unieditor.Core.Documents;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class UnieditorViewTests
{
    private sealed class CustomParagraphView : UserControl
    {
        public CustomParagraphView()
        {
            Content = new TextBlock { Text = "custom paragraph" };
        }
    }

    private static EditorViewModel CreateEditor(
        string[] lines,
        int selectionBlock = 0,
        int start = 0,
        int end = 5)
    {
        var nodes = new Node[lines.Length];
        for (var i = 0; i < lines.Length; i++)
        {
            nodes[i] = BlockTestSupport.TextBlock(BlockTypes.Paragraph, lines[i]);
        }

        var document = BlockTestSupport.Page(nodes);
        var selection = DocumentSelection.Create(new NodePath(selectionBlock), start, end);
        return new EditorViewModel(new EditorState(document, selection));
    }

    private static Rect GetSelectionRectInView(UnieditorView view)
    {
        Assert.True(view.Surface.TryGetSelectionBounds(out var bounds));
        var topLeft = view.Surface.TranslatePoint(bounds.TopLeft, view);
        var bottomRight = view.Surface.TranslatePoint(bounds.BottomRight, view);
        Assert.NotNull(topLeft);
        Assert.NotNull(bottomRight);
        return new Rect(
            Math.Min(topLeft.Value.X, bottomRight.Value.X),
            Math.Min(topLeft.Value.Y, bottomRight.Value.Y),
            Math.Abs(bottomRight.Value.X - topLeft.Value.X),
            Math.Abs(bottomRight.Value.Y - topLeft.Value.Y));
    }

    private static Rect GetToolbarRectInView(UnieditorView view)
    {
        var origin = view.ToolbarView.TranslatePoint(default, view);
        Assert.NotNull(origin);
        return new Rect(origin.Value, view.ToolbarView.Bounds.Size);
    }

    private static void AssertWithinView(UnieditorView view, Rect toolbarRect)
    {
        Assert.True(toolbarRect.Width > 0d);
        Assert.True(toolbarRect.Height > 0d);
        Assert.InRange(toolbarRect.Left, 0d, view.Bounds.Width + 0.01d);
        Assert.InRange(toolbarRect.Top, 0d, view.Bounds.Height + 0.01d);
        Assert.True(toolbarRect.Right <= view.Bounds.Width + 0.01d);
        Assert.True(toolbarRect.Bottom <= view.Bounds.Height + 0.01d);
    }

    [AvaloniaFact]
    public void ViewComposesSurfaceAndToolbarAndForwardsRegistry()
    {
        var editor = CreateEditor(["hello world"]);
        var registry = BlockViewRegistry.CreateDefault();
        registry.Register<ParagraphBlockViewModel, CustomParagraphView>();
        var view = new UnieditorView
        {
            Editor = editor,
            ViewRegistry = registry,
        };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            Assert.Same(editor, view.Surface.Editor);
            Assert.Same(registry, view.Surface.ViewRegistry);
            Assert.Same(editor.Toolbar, view.ToolbarView.Toolbar);
            Assert.Same(editor.Toolbar, view.ToolbarView.DataContext);
            Assert.Single(window.GetVisualDescendants().OfType<EditorSurface>());
            Assert.Single(window.GetVisualDescendants().OfType<SelectionToolbarView>());
            Assert.Same(view.Surface, view.GetVisualDescendants().OfType<EditorSurface>().Single());
            Assert.Same(view.ToolbarView, view.GetVisualDescendants().OfType<SelectionToolbarView>().Single());

            var paragraph = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            Assert.IsType<CustomParagraphView>(view.Surface.FindBlockView(paragraph));

            view.FocusEditor();
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ToolbarPositionsAboveSelectionAndFlipsBelowNearTop()
    {
        var editor = CreateEditor(
        [
            "first paragraph near the top of the page",
            "second paragraph",
            "third paragraph",
            "fourth paragraph",
            "fifth paragraph",
            "lorem ipsum dolor sit amet consectetur adipiscing elit sed do eiusmod tempor",
            "seventh paragraph",
            "eighth paragraph",
            "ninth paragraph",
            "tenth paragraph",
            "eleventh paragraph",
            "twelfth paragraph",
            "thirteenth paragraph",
            "fourteenth paragraph",
        ], selectionBlock: 5, start: 25, end: 36);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, width: 900, height: 600);
        try
        {
            window.UpdateLayout();
            Assert.True(view.ToolbarView.IsVisible);
            var selection = GetSelectionRectInView(view);
            var toolbar = GetToolbarRectInView(view);
            AssertWithinView(view, toolbar);
            Assert.True(toolbar.Bottom <= selection.Top + 0.01d);
            Assert.InRange(toolbar.Center.X, selection.Center.X - 0.5d, selection.Center.X + 0.5d);

            editor.SetSelection(
                new DocumentSelection(
                    new DocumentPosition(new NodePath(0), 0),
                    new DocumentPosition(new NodePath(0), 10)));
            window.UpdateLayout();

            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            scrollViewer.Offset = new Vector(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
            window.UpdateLayout();
            Assert.True(scrollViewer.Offset.Y > 0d);
            var topSelection = GetSelectionRectInView(view);
            Assert.True(topSelection.Top < 60d);
            var flippedToolbar = GetToolbarRectInView(view);
            AssertWithinView(view, flippedToolbar);
            Assert.True(flippedToolbar.Top >= topSelection.Bottom - 0.01d);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ToolbarHidesWhenSelectionCollapsesAndUpdatesForLinkEditor()
    {
        var editor = CreateEditor(
        [
            "line 0",
            "line 1",
            "line 2",
            "line 3",
            "line 4",
            "line 5 with a long stretch of selectable words in the middle",
        ], selectionBlock: 5, start: 25, end: 36);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, width: 900, height: 600);
        try
        {
            window.UpdateLayout();
            var selection = GetSelectionRectInView(view);
            var before = GetToolbarRectInView(view);
            Assert.True(before.Bottom <= selection.Top + 0.01d);

            editor.Toolbar.OpenLinkEditorCommand.Execute(null);
            window.UpdateLayout();

            var popup = view.ToolbarView.GetVisualDescendants()
                .OfType<Popup>()
                .Single(candidate => candidate.Name == "LinkPopover");
            Assert.True(popup.IsOpen);
            var afterOpen = GetToolbarRectInView(view);
            Assert.True(Math.Abs(afterOpen.Height - before.Height) <= 0.5d);
            Assert.True(Math.Abs(afterOpen.Top - before.Top) <= 0.5d);
            Assert.True(afterOpen.Bottom <= selection.Top + 0.01d);
            AssertWithinView(view, afterOpen);

            editor.Toolbar.LinkUrl = "not a url";
            editor.Toolbar.ApplyLinkCommand.Execute(null);
            window.UpdateLayout();

            var afterError = GetToolbarRectInView(view);
            Assert.True(Math.Abs(afterError.Height - before.Height) <= 0.5d);
            Assert.True(afterError.Bottom <= selection.Top + 0.01d);
            AssertWithinView(view, afterError);
            Assert.True(popup.IsOpen);
            Assert.NotNull(popup.Child);
            var error = popup.Child.GetLogicalDescendants()
                .OfType<TextBlock>()
                .Single(text => text.Classes.Contains("toolbar-link-error"));
            Assert.True(error.IsVisible);
            Assert.Equal(editor.Toolbar.LinkError, error.Text);

            editor.SetCaret(new DocumentPosition(new NodePath(0), 2));
            window.UpdateLayout();

            Assert.False(editor.Toolbar.IsVisible);
            Assert.False(view.ToolbarView.IsVisible);
            Assert.False(view.ToolbarOverlay.IsVisible);
            Assert.False(popup.IsOpen);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ToolbarTracksScrollAndWindowResizeWithinBounds()
    {
        var lines = new string[80];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i} with some text to select";
        }

        var editor = CreateEditor(lines, selectionBlock: 5, start: 0, end: 8);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, width: 800, height: 320);
        try
        {
            window.UpdateLayout();
            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            Assert.True(scrollViewer.Extent.Height > scrollViewer.Viewport.Height);
            var beforeScroll = GetToolbarRectInView(view);
            var selectionBefore = GetSelectionRectInView(view);

            scrollViewer.Offset = new Vector(0, 60);
            window.UpdateLayout();

            var afterScroll = GetToolbarRectInView(view);
            var selectionAfter = GetSelectionRectInView(view);
            Assert.True(selectionAfter.Top < selectionBefore.Top - 10d);
            Assert.True(afterScroll.Top < beforeScroll.Top - 10d);
            Assert.True(afterScroll.Bottom <= selectionAfter.Top + 0.01d);
            AssertWithinView(view, afterScroll);

            view.Width = 340;            view.Height = 300;
            window.UpdateLayout();

            var afterResize = GetToolbarRectInView(view);
            AssertWithinView(view, afterResize);
            var selectionAfterResize = GetSelectionRectInView(view);
            const double gap = 8d;
            const double inset = 4d;
            double expectedY = selectionAfterResize.Top - gap - afterResize.Height;
            if (expectedY < inset)
            {
                expectedY = selectionAfterResize.Bottom + gap;
            }

            expectedY = Math.Clamp(
                expectedY,
                inset,
                Math.Max(inset, view.Bounds.Height - inset - afterResize.Height));
            double expectedX = Math.Clamp(
                selectionAfterResize.Center.X - afterResize.Width / 2d,
                inset,
                Math.Max(inset, view.Bounds.Width - inset - afterResize.Width));
            Assert.True(Math.Abs(afterResize.Left - expectedX) <= 0.5d);
            Assert.True(Math.Abs(afterResize.Top - expectedY) <= 0.5d);
            Assert.True(
                afterResize.Bottom <= selectionAfterResize.Top + 0.01d ||
                afterResize.Top >= selectionAfterResize.Bottom - 0.01d);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchDragScrollsAndKeepsSelectionToolbarInSync()
    {
        var lines = new string[80];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i} with some text to select";
        }

        var editor = CreateEditor(lines, selectionBlock: 5, start: 0, end: 8);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, width: 800, height: 320);
        try
        {
            window.UpdateLayout();
            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            Assert.True(scrollViewer.Extent.Height > scrollViewer.Viewport.Height);
            var selectionBefore = editor.Selection;
            Assert.NotNull(selectionBefore);
            var selectionRectBefore = GetSelectionRectInView(view);
            var toolbarRectBefore = GetToolbarRectInView(view);

            var firstBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var firstLine = Assert.IsType<RichTextLine>(view.Surface.FindLine(firstBlock));
            var startSurface = InputTestSupport.CharCenterSurfacePoint(view.Surface, firstLine, 2);
            var endSurface = new Point(startSurface.X, startSurface.Y - 80);
            var startWindow = view.Surface.TranslatePoint(startSurface, window);
            var endWindow = view.Surface.TranslatePoint(endSurface, window);
            Assert.NotNull(startWindow);
            Assert.NotNull(endWindow);

            using var touch = window.TouchBegin(startWindow.Value, RawInputModifiers.None);
            window.TouchMove(touch, endWindow.Value, RawInputModifiers.None);
            window.TouchEnd(touch, endWindow.Value, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.InRange(scrollViewer.Offset.Y, 79d, 81d);
            Assert.Equal(selectionBefore, editor.Selection);
            var selectionRectAfter = GetSelectionRectInView(view);
            var toolbarRectAfter = GetToolbarRectInView(view);
            Assert.True(selectionRectAfter.Top < selectionRectBefore.Top - 10d);
            Assert.True(toolbarRectAfter.Top < toolbarRectBefore.Top - 10d);
            Assert.True(toolbarRectAfter.Bottom <= selectionRectAfter.Top + 0.01d);
            AssertWithinView(view, toolbarRectAfter);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchDragWithCollapsedSelectionDoesNotShowToolbar()
    {
        var lines = new string[80];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i} with some text";
        }

        var editor = CreateEditor(lines, selectionBlock: 0, start: 0, end: 0);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, width: 800, height: 320);
        try
        {
            window.UpdateLayout();
            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            Assert.True(scrollViewer.Extent.Height > scrollViewer.Viewport.Height);
            Assert.NotNull(editor.Selection);
            var selectionBefore = editor.Selection!;
            Assert.True(selectionBefore.IsCollapsed);
            Assert.False(editor.Toolbar.IsVisible);
            Assert.False(view.ToolbarOverlay.IsVisible);

            var firstBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var firstLine = Assert.IsType<RichTextLine>(view.Surface.FindLine(firstBlock));
            var startSurface = InputTestSupport.CharCenterSurfacePoint(view.Surface, firstLine, 2);
            var endSurface = new Point(startSurface.X, startSurface.Y - 80);
            var startWindow = view.Surface.TranslatePoint(startSurface, window);
            var endWindow = view.Surface.TranslatePoint(endSurface, window);
            Assert.NotNull(startWindow);
            Assert.NotNull(endWindow);

            using var touch = window.TouchBegin(startWindow.Value, RawInputModifiers.None);
            window.TouchMove(touch, endWindow.Value, RawInputModifiers.None);
            window.TouchEnd(touch, endWindow.Value, RawInputModifiers.None);
            window.UpdateLayout();

            Assert.InRange(scrollViewer.Offset.Y, 79d, 81d);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.False(editor.Toolbar.IsVisible);
            Assert.False(view.ToolbarOverlay.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PointerClickOutsideToolbarReachesEditorSurface()
    {
        var editor = CreateEditor(
        [
            "first paragraph",
            "second paragraph",
            "third paragraph",
            "fourth paragraph",
            "fifth paragraph",
        ], selectionBlock: 4, start: 0, end: 5);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, width: 800, height: 600);
        try
        {
            window.UpdateLayout();
            var toolbarRectInView = GetToolbarRectInView(view);
            var firstBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var firstLine = Assert.IsType<RichTextLine>(view.Surface.FindLine(firstBlock));
            var localPoint = InputTestSupport.CharCenterSurfacePoint(view.Surface, firstLine, 2);
            var windowPoint = view.Surface.TranslatePoint(localPoint, window);
            Assert.NotNull(windowPoint);
            Assert.False(toolbarRectInView.Contains(view.TranslatePoint(windowPoint.Value, view) ?? default));

            InputTestSupport.Click(window, windowPoint.Value);
            window.UpdateLayout();

            Assert.NotNull(editor.Selection);
            Assert.True(editor.Selection.IsCollapsed);
            Assert.Equal(new NodePath(0), editor.Selection.Start.Path);
            Assert.False(view.ToolbarView.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ResourceOverridesRestyleToolbarWithoutCodeChanges()
    {
        var editor = CreateEditor(["hello world"]);
        var overrides = new ResourceDictionary
        {
            ["UnieditorToolbarSurfaceBrush"] = new SolidColorBrush(Color.Parse("#FF00AA00")),
            ["UnieditorToolbarForegroundBrush"] = new SolidColorBrush(Color.Parse("#FFAA5500")),
            ["UnieditorToolbarActiveForegroundBrush"] = new SolidColorBrush(Color.Parse("#FF0000FF")),
        };
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, overrides: overrides);
        try
        {
            var surface = view.GetVisualDescendants()
                .OfType<Border>()
                .Single(border => border.Classes.Contains("toolbar-surface"));
            var surfaceBrush = Assert.IsAssignableFrom<ISolidColorBrush>(surface.Background);
            Assert.Equal(Color.Parse("#FF00AA00"), surfaceBrush.Color);

            var boldButton = view.GetVisualDescendants()
                .OfType<ToolbarButton>()
                .Single(button => button.DataContext is Unieditor.ViewModels.Toolbar.ToolbarItemViewModel item && item.Key == "bold");
            var idleForeground = Assert.IsAssignableFrom<ISolidColorBrush>(boldButton.Foreground);
            Assert.Equal(Color.Parse("#FFAA5500"), idleForeground.Color);
            BoldCommand(view, editor, boldButton);
            window.UpdateLayout();

            var activeBackground = Assert.IsAssignableFrom<ISolidColorBrush>(boldButton.Background);
            Assert.Equal(Color.Parse("#00000000"), activeBackground.Color);
            var activeForeground = Assert.IsAssignableFrom<ISolidColorBrush>(boldButton.Foreground);
            Assert.Equal(Color.Parse("#FF0000FF"), activeForeground.Color);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    private static void BoldCommand(UnieditorView view, EditorViewModel editor, ToolbarButton boldButton)
    {
        Assert.True(boldButton.Command?.CanExecute(boldButton.CommandParameter));
        boldButton.Command!.Execute(boldButton.CommandParameter);
        view.UpdateLayout();
    }

    [AvaloniaFact]
    public void ReplacingEditorRewiresSurfaceToolbarAndOverlay()
    {
        var firstEditor = CreateEditor(["first document"], selectionBlock: 0, start: 0, end: 5);
        var secondEditor = CreateEditor(["second document"], selectionBlock: 0, start: 0, end: 6);
        var view = new UnieditorView { Editor = firstEditor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            window.UpdateLayout();
            Assert.True(view.ToolbarView.IsVisible);

            view.Editor = secondEditor;
            window.UpdateLayout();

            Assert.Same(secondEditor, view.Surface.Editor);
            Assert.Same(secondEditor.Toolbar, view.ToolbarView.Toolbar);
            Assert.Same(secondEditor.Toolbar, view.ToolbarView.DataContext);
            Assert.Equal("second document", view.Surface.EnumerateRealizedLines().Single().Line.Content?.Text);

            firstEditor.SetCaret(new DocumentPosition(new NodePath(0), 0));
            Assert.True(view.ToolbarView.IsVisible);

            secondEditor.SetCaret(new DocumentPosition(new NodePath(0), 0));
            window.UpdateLayout();
            Assert.False(view.ToolbarView.IsVisible);

            view.Editor = null;
            window.UpdateLayout();
            Assert.Null(view.Surface.Editor);
            Assert.Null(view.ToolbarView.Toolbar);
            Assert.False(view.ToolbarOverlay.IsVisible);
        }
        finally
        {
            window.Close();
            firstEditor.Dispose();
            secondEditor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CaptureRenderedFrameWithVisibleToolbar()
    {
        var editor = CreateEditor(
            ["alpha beta gamma"],
            selectionBlock: 0,
            start: 0,
            end: 5);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            window.UpdateLayout();
            Assert.True(editor.Toolbar.IsVisible);
            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            try
            {
                Assert.True(frame.PixelSize.Width > 0);
                Assert.True(frame.PixelSize.Height > 0);
            }
            finally
            {
                frame.Dispose();
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
