using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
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

public sealed class ColumnResizeTests
{
    private static EditorViewModel CreateColumnsEditor(int columnCount = 2)
    {
        var columns = new Node[columnCount];
        for (var i = 0; i < columnCount; i++)
        {
            columns[i] = BlockTestSupport.NonTextBlock(
                BlockTypes.Column,
                children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, string.Empty)]);
        }

        var document = BlockTestSupport.Page(
            BlockTestSupport.NonTextBlock(BlockTypes.ColumnList, children: columns));
        return BlockTestSupport.EditorAt(document, new NodePath(0, 0, 0), 0);
    }

    private static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static ColumnListPanel GetPanel(EditorSurface surface)
    {
        return Assert.Single(surface.GetVisualDescendants().OfType<ColumnListPanel>());
    }

    private static Point SplitterWindowPoint(ColumnListPanel panel, Window window, int splitterIndex = 0)
    {
        var left = panel.Children[splitterIndex];
        var right = panel.Children[splitterIndex + 1];
        var local = new Point(
            (left.Bounds.Right + right.Bounds.Left) / 2d,
            left.Bounds.Height / 2d);
        Assert.True(panel.TryHitSplitter(local, out var hit), $"Splitter hit test missed {local}.");
        Assert.Equal(splitterIndex, hit);
        var translated = panel.TranslatePoint(local, window);
        Assert.NotNull(translated);
        return translated!.Value;
    }

    private static Point TranslateToWindow(ColumnListPanel panel, Window window, Point local)
    {
        var translated = panel.TranslatePoint(local, window);
        Assert.NotNull(translated);
        return translated!.Value;
    }

    private static void MouseDown(Window window, Point point)
    {
        window.MouseDown(point, MouseButton.Left, RawInputModifiers.None);
        Pump(window);
    }

    private static void MouseDrag(Window window, Point point)
    {
        window.MouseMove(point, RawInputModifiers.LeftMouseButton);
        Pump(window);
    }

    private static void MouseUp(Window window, Point point)
    {
        window.MouseUp(point, MouseButton.Left, RawInputModifiers.None);
        Pump(window);
    }

    [AvaloniaFact]
    public void HoverSplitterShowsCursorAndLeavingClearsIt()
    {
        var editor = CreateColumnsEditor();
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 900, height: 600);
        try
        {
            Pump(window);
            var panel = GetPanel(surface);
            var splitter = SplitterWindowPoint(panel, window);

            window.MouseMove(splitter, RawInputModifiers.None);
            Pump(window);

            Assert.Equal(0, panel.HoveredSplitterIndex);
            Assert.NotNull(panel.Cursor);
            Assert.False(panel.IsDragging);

            var localInsideColumn = new Point(
                panel.Children[0].Bounds.Left + Math.Min(20d, panel.Children[0].Bounds.Width / 2d),
                Math.Min(10d, panel.Children[0].Bounds.Height / 2d));
            window.MouseMove(TranslateToWindow(panel, window, localInsideColumn), RawInputModifiers.None);
            Pump(window);

            Assert.Null(panel.HoveredSplitterIndex);
            Assert.Same(EditorCursors.Arrow, panel.Cursor);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DraggingSplitterPreviewsLiveAndCommitsOneUndoStep()
    {
        var editor = CreateColumnsEditor();
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 900, height: 600);
        try
        {
            Pump(window);
            var panel = GetPanel(surface);
            var first = panel.Children[0];
            var second = panel.Children[1];
            var initialFirst = first.Bounds.Width;
            var initialSecond = second.Bounds.Width;
            var originalDocument = editor.State.Document;
            var originalSelection = editor.Selection;
            Assert.Equal(initialFirst, initialSecond, 1);
            Assert.DoesNotContain("\"width\"", editor.SaveDocumentJson());

            var splitter = SplitterWindowPoint(panel, window);
            MouseDown(window, splitter);

            Assert.True(panel.IsDragging);
            Assert.Equal(0, panel.ActiveSplitterIndex);

            var moved = new Point(splitter.X + 40d, splitter.Y);
            MouseDrag(window, moved);

            var previewFirst = first.Bounds.Width;
            var previewSecond = second.Bounds.Width;
            Assert.InRange(previewFirst - initialFirst, 38d, 42d);
            Assert.InRange(initialSecond - previewSecond, 38d, 42d);
            Assert.InRange(previewFirst + previewSecond, initialFirst + initialSecond - 2d, initialFirst + initialSecond + 2d);
            Assert.Same(originalDocument, editor.State.Document);
            Assert.Equal(originalSelection, editor.Selection);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.DoesNotContain("\"width\"", editor.SaveDocumentJson());

            MouseUp(window, moved);

            Assert.False(panel.IsDragging);
            Assert.Null(panel.ActiveSplitterIndex);
            Assert.InRange(first.Bounds.Width, previewFirst - 2d, previewFirst + 2d);
            Assert.InRange(second.Bounds.Width, previewSecond - 2d, previewSecond + 2d);
            var json = editor.SaveDocumentJson();
            Assert.Contains("\"width\"", json);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Equal(originalSelection, editor.Selection);

            var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
            Assert.Equal(2, list.ColumnWidths.Count);
            Assert.True(list.ColumnWidths[0] > 0.5d);
            Assert.True(list.ColumnWidths[1] < 0.5d);
            Assert.Equal(1d, list.ColumnWidths.Sum(), 9);

            editor.UndoCommand.Execute(null);
            Pump(window);

            Assert.Equal(new[] { 0.5d, 0.5d }, list.ColumnWidths);
            Assert.Equal(initialFirst, first.Bounds.Width, 1);
            Assert.Equal(initialSecond, second.Bounds.Width, 1);
            Assert.DoesNotContain("\"width\"", editor.SaveDocumentJson());
            Assert.Equal(originalSelection, editor.Selection);

            editor.RedoCommand.Execute(null);
            Pump(window);

            Assert.True(list.ColumnWidths[0] > 0.5d);
            Assert.InRange(first.Bounds.Width, previewFirst - 2d, previewFirst + 2d);
            Assert.InRange(second.Bounds.Width, previewSecond - 2d, previewSecond + 2d);
            Assert.Contains("\"width\"", editor.SaveDocumentJson());
            Assert.Equal(originalSelection, editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DraggingSplitterClampsAdjacentColumnsToMinimumWidth()
    {
        var editor = CreateColumnsEditor();
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 900, height: 600);
        try
        {
            Pump(window);
            var panel = GetPanel(surface);
            var first = panel.Children[0];
            var second = panel.Children[1];
            var initialTotal = first.Bounds.Width + second.Bounds.Width;
            var splitter = SplitterWindowPoint(panel, window);

            MouseDown(window, splitter);
            MouseDrag(window, new Point(0d, splitter.Y));

            Assert.True(double.IsFinite(first.Bounds.Width));
            Assert.True(double.IsFinite(second.Bounds.Width));
            Assert.InRange(first.Bounds.Width, 95d, 97d);
            Assert.True(second.Bounds.Width > 95d);
            Assert.InRange(first.Bounds.Width + second.Bounds.Width, initialTotal - 2d, initialTotal + 2d);

            MouseUp(window, new Point(0d, splitter.Y));

            Assert.False(panel.IsDragging);
            Assert.InRange(first.Bounds.Width, 95d, 97d);
            Assert.True(second.Bounds.Width > 95d);
            Assert.Equal(1, editor.State.History.UndoCount);
            var json = editor.SaveDocumentJson();
            Assert.Contains("\"width\"", json);
            var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
            Assert.Equal(1d, list.ColumnWidths.Sum(), 9);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EscapeCancelsDragWithoutMutatingDocumentOrHistory()
    {
        var editor = CreateColumnsEditor();
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 900, height: 600);
        try
        {
            Pump(window);
            InputTestSupport.FocusSurface(surface);
            var panel = GetPanel(surface);
            var first = panel.Children[0];
            var second = panel.Children[1];
            var initialFirst = first.Bounds.Width;
            var initialSecond = second.Bounds.Width;
            var originalDocument = editor.State.Document;
            var originalSelection = editor.Selection;
            var splitter = SplitterWindowPoint(panel, window);

            MouseDown(window, splitter);
            var moved = new Point(splitter.X + 40d, splitter.Y);
            MouseDrag(window, moved);
            Assert.True(panel.IsDragging);
            Assert.InRange(first.Bounds.Width - initialFirst, 38d, 42d);

            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);

            Assert.False(panel.IsDragging);
            Assert.Null(panel.ActiveSplitterIndex);
            Assert.InRange(first.Bounds.Width, initialFirst - 2d, initialFirst + 2d);
            Assert.InRange(second.Bounds.Width, initialSecond - 2d, initialSecond + 2d);
            Assert.Same(originalDocument, editor.State.Document);
            Assert.Equal(originalSelection, editor.Selection);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.DoesNotContain("\"width\"", editor.SaveDocumentJson());

            MouseUp(window, moved);
            Assert.Same(originalDocument, editor.State.Document);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.DoesNotContain("\"width\"", editor.SaveDocumentJson());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DoubleClickingSplitterResetsWidthsUndoably()
    {
        var editor = CreateColumnsEditor();
        Assert.True(editor.ResizeColumns(new NodePath(0), [0.25d, 0.75d]));
        Assert.Equal(1, editor.State.History.UndoCount);
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 900, height: 600);
        try
        {
            Pump(window);
            var panel = GetPanel(surface);
            var first = panel.Children[0];
            var second = panel.Children[1];
            var resizedFirst = first.Bounds.Width;
            var resizedSecond = second.Bounds.Width;
            Assert.True(resizedFirst < resizedSecond);
            var selection = editor.Selection;
            var splitter = SplitterWindowPoint(panel, window);

            InputTestSupport.Click(window, splitter);
            Pump(window);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Contains("\"width\"", editor.SaveDocumentJson());

            InputTestSupport.Click(window, splitter);
            Pump(window);

            Assert.DoesNotContain("\"width\"", editor.SaveDocumentJson());
            Assert.Equal(2, editor.State.History.UndoCount);
            Assert.Equal(first.Bounds.Width, second.Bounds.Width, 1);
            Assert.Equal(selection, editor.Selection);
            var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
            Assert.Equal(new[] { 0.5d, 0.5d }, list.ColumnWidths);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Contains("\"width\"", editor.SaveDocumentJson());
            Assert.Equal(resizedFirst, first.Bounds.Width, 1);
            Assert.Equal(resizedSecond, second.Bounds.Width, 1);
            Assert.True(list.ColumnWidths[0] < list.ColumnWidths[1]);

            editor.RedoCommand.Execute(null);
            Pump(window);
            Assert.DoesNotContain("\"width\"", editor.SaveDocumentJson());
            Assert.Equal(first.Bounds.Width, second.Bounds.Width, 1);
            Assert.Equal(selection, editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NarrowStackedLayoutHasNoActiveSplitterAndIgnoresDrags()
    {
        var editor = CreateColumnsEditor();
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 360, height: 640);
        try
        {
            Pump(window);
            var panel = GetPanel(surface);
            var first = panel.Children[0];
            var second = panel.Children[1];
            var originalDocument = editor.State.Document;
            Assert.InRange(Math.Abs(first.Bounds.X - second.Bounds.X), 0d, 0.5d);
            Assert.InRange(Math.Abs(first.Bounds.Width - second.Bounds.Width), 0d, 0.5d);
            Assert.True(second.Bounds.Top > first.Bounds.Bottom);

            var localGap = new Point(
                (first.Bounds.Left + first.Bounds.Right) / 2d,
                (first.Bounds.Bottom + second.Bounds.Top) / 2d);
            Assert.False(panel.TryHitSplitter(localGap, out _));
            var gapWindowPoint = TranslateToWindow(panel, window, localGap);

            window.MouseMove(gapWindowPoint, RawInputModifiers.None);
            Pump(window);
            Assert.Null(panel.HoveredSplitterIndex);
            Assert.Same(EditorCursors.Arrow, panel.Cursor);

            MouseDown(window, gapWindowPoint);
            MouseDrag(window, new Point(gapWindowPoint.X + 40d, gapWindowPoint.Y));
            Assert.False(panel.IsDragging);
            Assert.Null(panel.ActiveSplitterIndex);
            MouseUp(window, new Point(gapWindowPoint.X + 40d, gapWindowPoint.Y));

            Assert.Same(originalDocument, editor.State.Document);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.DoesNotContain("\"width\"", editor.SaveDocumentJson());
            Assert.InRange(Math.Abs(first.Bounds.X - second.Bounds.X), 0d, 0.5d);
            Assert.True(second.Bounds.Top > first.Bounds.Bottom);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClickingColumnContentStillPlacesCaretAndEditsAfterSplitterHover()
    {
        var editor = CreateColumnsEditor();
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 900, height: 600);
        try
        {
            Pump(window);
            InputTestSupport.FocusSurface(surface);
            var panel = GetPanel(surface);
            var splitter = SplitterWindowPoint(panel, window);
            window.MouseMove(splitter, RawInputModifiers.None);
            Pump(window);
            Assert.Equal(0, panel.HoveredSplitterIndex);

            var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
            var secondColumn = Assert.IsType<ColumnBlockViewModel>(list.Columns[1]);
            var secondCell = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(secondColumn.Children));
            var line = surface.FindLine(secondCell);
            Assert.NotNull(line);
            var clickPoint = InputTestSupport.LinePointSurface(surface, line!, 0.25d, 0.5d);
            window.MouseMove(clickPoint, RawInputModifiers.None);
            Pump(window);
            Assert.Null(panel.HoveredSplitterIndex);

            InputTestSupport.Click(window, clickPoint);
            Pump(window);
            Assert.Equal(secondCell.Path, editor.Selection!.Start.Path);
            Assert.True(secondCell.HasCaret);

            InputTestSupport.TypeText(window, "right");
            Pump(window);
            Assert.Equal("right", secondCell.Content.Text);
            Assert.Equal(5, secondCell.CaretOffset);
            Assert.DoesNotContain("\"width\"", editor.SaveDocumentJson());
            Assert.All(
                editor.State.Document.Root.Children[0].Children,
                column => Assert.False(column.Attributes.ContainsKey(AttributeKeys.ColumnWidth)));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SplitterIndicatorRendersOnHoverUsingThemeBrush()
    {
        var editor = CreateColumnsEditor();
        var overrides = new ResourceDictionary
        {
            ["UnieditorColumnSplitterBrush"] = new SolidColorBrush(Color.Parse("#FFFF0000")),
            ["UnieditorColumnSplitterActiveBrush"] = new SolidColorBrush(Color.Parse("#FF00FF00")),
            ["UnieditorColumnSplitterThickness"] = 4d,
        };
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 600, overrides: overrides);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var panel = GetPanel(surface);
            Assert.Equal(4d, panel.SplitterThickness);
            var splitter = SplitterWindowPoint(panel, window);
            var before = SamplePixelRow(window, splitter, radius: 3);
            Assert.DoesNotContain(before, IsRedDominant);

            window.MouseMove(splitter, RawInputModifiers.None);
            Pump(window);

            Assert.Equal(0, panel.HoveredSplitterIndex);
            var after = SamplePixelRow(window, splitter, radius: 3);
            Assert.Contains(after, IsRedDominant);

            MouseDown(window, splitter);
            var active = SamplePixelRow(window, SplitterWindowPoint(panel, window), radius: 3);
            Assert.Contains(active, IsGreenDominant);
            MouseUp(window, splitter);

            Assert.False(panel.IsDragging);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.DoesNotContain("\"width\"", editor.SaveDocumentJson());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    private static bool IsRedDominant(Color color)
    {
        return color.R > 180 && color.G < 80 && color.B < 80;
    }

    private static bool IsGreenDominant(Color color)
    {
        return color.G > 180 && color.R < 80 && color.B < 80;
    }

    private static Color[] SamplePixelRow(Window window, Point point, int radius)
    {
        window.UpdateLayout();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        try
        {
            var width = frame.PixelSize.Width;
            var height = frame.PixelSize.Height;
            Assert.True(width > 0 && height > 0);
            var pixels = new byte[width * height * 4];
            var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                frame.CopyPixels(
                    new PixelRect(0, 0, width, height),
                    handle.AddrOfPinnedObject(),
                    pixels.Length,
                    width * 4);
            }
            finally
            {
                handle.Free();
            }

            var x = (int)Math.Round(point.X);
            var y = (int)Math.Round(point.Y);
            var result = new Color[radius * 2 + 1];
            for (var offset = -radius; offset <= radius; offset++)
            {
                var px = Math.Clamp(x + offset, 0, width - 1);
                var py = Math.Clamp(y, 0, height - 1);
                var index = (py * width + px) * 4;
                result[offset + radius] = Color.FromArgb(
                    pixels[index + 3],
                    pixels[index],
                    pixels[index + 1],
                    pixels[index + 2]);
            }

            return result;
        }
        finally
        {
            frame.Dispose();
        }
    }

    [AvaloniaFact]
    public void DraggingMiddleSplitterAdjustsOnlyAdjacentColumns()
    {
        var editor = CreateColumnsEditor(3);
        Assert.True(editor.ResizeColumns(new NodePath(0), [0.2d, 0.3d, 0.5d]));
        var undoBefore = editor.State.History.UndoCount;
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 900, height: 600);
        try
        {
            Pump(window);
            var panel = GetPanel(surface);
            var first = panel.Children[0];
            var second = panel.Children[1];
            var third = panel.Children[2];
            var firstBefore = first.Bounds.Width;
            var secondBefore = second.Bounds.Width;
            var thirdBefore = third.Bounds.Width;
            var splitter = SplitterWindowPoint(panel, window, splitterIndex: 1);

            MouseDown(window, splitter);
            var moved = new Point(splitter.X + 30d, splitter.Y);
            MouseDrag(window, moved);

            Assert.InRange(first.Bounds.Width, firstBefore - 2d, firstBefore + 2d);
            Assert.InRange(second.Bounds.Width - secondBefore, 28d, 32d);
            Assert.InRange(thirdBefore - third.Bounds.Width, 28d, 32d);
            Assert.Equal(undoBefore, editor.State.History.UndoCount);

            MouseUp(window, moved);

            Assert.Equal(undoBefore + 1, editor.State.History.UndoCount);
            Assert.InRange(first.Bounds.Width, firstBefore - 2d, firstBefore + 2d);
            Assert.InRange(second.Bounds.Width - secondBefore, 28d, 32d);
            Assert.InRange(thirdBefore - third.Bounds.Width, 28d, 32d);
            var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
            Assert.Equal(3, list.ColumnWidths.Count);
            Assert.Equal(1d, list.ColumnWidths.Sum(), 9);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClickingSplitterWithoutDragIsNoOpWhenStoredWidthsAreBelowMinimum()
    {
        var editor = CreateColumnsEditor();
        Assert.True(editor.ResizeColumns(new NodePath(0), [0.05d, 0.95d]));
        var undoBefore = editor.State.History.UndoCount;
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 900, height: 600);
        try
        {
            Pump(window);
            var panel = GetPanel(surface);
            var splitter = SplitterWindowPoint(panel, window);

            InputTestSupport.Click(window, splitter);
            Pump(window);

            Assert.Equal(undoBefore, editor.State.History.UndoCount);
            Assert.False(panel.IsDragging);
            var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
            Assert.Equal(0.05d, list.ColumnWidths[0], 6);
            Assert.Equal(0.95d, list.ColumnWidths[1], 6);
            Assert.Contains("\"width\"", editor.SaveDocumentJson());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReadOnlyEditorRejectsSplitterCommitAndRevertsPreview()
    {
        var editor = CreateColumnsEditor();
        editor.IsEditable = false;
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 900, height: 600);
        try
        {
            Pump(window);
            var panel = GetPanel(surface);
            var first = panel.Children[0];
            var second = panel.Children[1];
            var initialFirst = first.Bounds.Width;
            var initialSecond = second.Bounds.Width;
            var originalDocument = editor.State.Document;
            var splitter = SplitterWindowPoint(panel, window);

            MouseDown(window, splitter);
            var moved = new Point(splitter.X + 40d, splitter.Y);
            MouseDrag(window, moved);
            Assert.InRange(first.Bounds.Width - initialFirst, 38d, 42d);

            MouseUp(window, moved);

            Assert.False(panel.IsDragging);
            Assert.InRange(first.Bounds.Width, initialFirst - 2d, initialFirst + 2d);
            Assert.InRange(second.Bounds.Width, initialSecond - 2d, initialSecond + 2d);
            Assert.Same(originalDocument, editor.State.Document);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.DoesNotContain("\"width\"", editor.SaveDocumentJson());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ColumnPanelStylesFollowThemeResizeTokenOverrides()
    {
        var editor = CreateColumnsEditor();
        var hoverBrush = new SolidColorBrush(Color.Parse("#FF112233"));
        var activeBrush = new SolidColorBrush(Color.Parse("#FF445566"));
        var overrides = new ResourceDictionary
        {
            ["UnieditorColumnMinWidth"] = 120d,
            ["UnieditorColumnSplitterBrush"] = hoverBrush,
            ["UnieditorColumnSplitterActiveBrush"] = activeBrush,
            ["UnieditorColumnSplitterThickness"] = 3d,
        };
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 600, overrides: overrides);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var panel = GetPanel(surface);
            Assert.Equal(120d, panel.MinColumnWidth);
            Assert.Equal(3d, panel.SplitterThickness);
            Assert.Same(hoverBrush, panel.SplitterBrush);
            Assert.Same(activeBrush, panel.SplitterActiveBrush);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LosingPointerCaptureCancelsDragWithoutMutation()
    {
        var editor = CreateColumnsEditor();
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 900, height: 600);
        try
        {
            Pump(window);
            var panel = GetPanel(surface);
            var first = panel.Children[0];
            var second = panel.Children[1];
            var initialFirst = first.Bounds.Width;
            var initialSecond = second.Bounds.Width;
            var originalDocument = editor.State.Document;
            IPointer? pressedPointer = null;
            panel.AddHandler(
                InputElement.PointerPressedEvent,
                (_, e) => pressedPointer = e.Pointer,
                RoutingStrategies.Tunnel,
                handledEventsToo: true);
            var splitter = SplitterWindowPoint(panel, window);

            MouseDown(window, splitter);
            var moved = new Point(splitter.X + 40d, splitter.Y);
            MouseDrag(window, moved);
            Assert.True(panel.IsDragging);
            Assert.NotNull(pressedPointer);
            Assert.InRange(first.Bounds.Width - initialFirst, 38d, 42d);

            panel.RaiseEvent(new PointerCaptureLostEventArgs(panel, pressedPointer!));
            Pump(window);

            Assert.False(panel.IsDragging);
            Assert.Null(panel.ActiveSplitterIndex);
            Assert.InRange(first.Bounds.Width, initialFirst - 2d, initialFirst + 2d);
            Assert.InRange(second.Bounds.Width, initialSecond - 2d, initialSecond + 2d);
            Assert.Same(originalDocument, editor.State.Document);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.DoesNotContain("\"width\"", editor.SaveDocumentJson());

            MouseUp(window, moved);
            Assert.Same(originalDocument, editor.State.Document);
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchDragAtSplitterDoesNotResize()
    {
        var editor = CreateColumnsEditor();
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 900, height: 600);
        try
        {
            Pump(window);
            InputTestSupport.FocusSurface(surface);
            var panel = GetPanel(surface);
            var first = panel.Children[0];
            var second = panel.Children[1];
            var initialFirst = first.Bounds.Width;
            var initialSecond = second.Bounds.Width;
            var originalDocument = editor.State.Document;
            var splitter = SplitterWindowPoint(panel, window);

            var end = new Point(splitter.X + 40d, splitter.Y);
            using (var touch = window.TouchBegin(splitter, RawInputModifiers.None))
            {
                window.TouchMove(touch, end, RawInputModifiers.None);
                Pump(window);
                Assert.False(panel.IsDragging);
                Assert.Null(panel.ActiveSplitterIndex);
                window.TouchEnd(touch, end, RawInputModifiers.None);
            }

            Pump(window);
            Assert.False(panel.IsDragging);
            Assert.Same(originalDocument, editor.State.Document);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.Equal(initialFirst, first.Bounds.Width, 1);
            Assert.Equal(initialSecond, second.Bounds.Width, 1);
            Assert.DoesNotContain("\"width\"", editor.SaveDocumentJson());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
