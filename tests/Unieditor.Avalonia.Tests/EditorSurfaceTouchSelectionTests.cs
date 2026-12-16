using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Toolbar;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfaceTouchSelectionTests
{
    private static EditorViewModel TextEditor(string text, int offset = 0)
    {
        return BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, text)),
            new NodePath(0),
            offset);
    }

    private static EditorViewModel LongEditor(int blockCount = 60)
    {
        var nodes = new Node[blockCount];
        for (int i = 0; i < blockCount; i++)
        {
            nodes[i] = BlockTestSupport.TextBlock(BlockTypes.Paragraph, $"line {i}");
        }

        return BlockTestSupport.EditorAt(BlockTestSupport.Page(nodes), new NodePath(0), 0);
    }

    private static Point CharLocalPoint(RichTextLine line, int offset)
    {
        var bounds = line.GetRangeBounds(offset, 1);
        return new Point(bounds.Left + bounds.Width * 0.25, bounds.Top + bounds.Height * 0.5);
    }

    private static Point ToWindow(Window window, Visual source, Point point)
    {
        var translated = source.TranslatePoint(point, window);
        Assert.True(translated.HasValue);
        return translated!.Value;
    }

    private static RichTextLine LineFor(EditorSurface surface, EditorViewModel editor, int blockIndex)
    {
        return Assert.IsType<RichTextLine>(
            surface.FindLine(InputTestSupport.BlockAt(editor, blockIndex)));
    }

    private static void TouchTap(Window window, Point windowPoint)
    {
        using var touch = window.TouchBegin(windowPoint, RawInputModifiers.None);
        window.TouchEnd(touch, windowPoint, RawInputModifiers.None);
    }

    private static void TouchDrag(Window window, Point start, Point end)
    {
        using var touch = window.TouchBegin(start, RawInputModifiers.None);
        window.TouchMove(touch, end, RawInputModifiers.None);
        window.TouchEnd(touch, end, RawInputModifiers.None);
    }

    private static void LongPressWord(
        Window window,
        EditorSurface surface,
        FakeLongPressScheduler scheduler,
        RichTextLine line,
        int offset)
    {
        var local = CharLocalPoint(line, offset);
        var surfacePoint = InputTestSupport.SurfacePoint(surface, line, local);
        var windowPoint = ToWindow(window, surface, surfacePoint);
        using var touch = window.TouchBegin(windowPoint, RawInputModifiers.None);
        scheduler.Fire();
        window.TouchEnd(touch, windowPoint, RawInputModifiers.None);
        surface.UpdateLayout();
    }

    private static Point VisibleTextPoint(EditorSurface surface)
    {
        surface.UpdateLayout();
        var bounds = new Rect(0, 0, surface.Bounds.Width, surface.Bounds.Height);
        foreach (var (line, _) in surface.EnumerateRealizedLines())
        {
            var local = new Point(line.Bounds.Width * 0.25, line.Bounds.Height * 0.5);
            var point = InputTestSupport.SurfacePoint(surface, line, local);
            if (bounds.Contains(point))
            {
                return point;
            }
        }

        throw new InvalidOperationException("No visible text line found.");
    }

    private static void Pump(Window window)
    {
        for (int i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static SelectionHandleOverlay OverlayOf(EditorSurface surface)
    {
        return Assert.Single(surface.GetVisualDescendants().OfType<SelectionHandleOverlay>());
    }

    private sealed class FakeLongPressScheduler : ILongPressScheduler
    {
        private Action? _callback;

        public int ScheduleCount { get; private set; }

        public TimeSpan? LastDelay { get; private set; }

        public bool HasPending => _callback is not null;

        public IDisposable Schedule(TimeSpan delay, Action callback)
        {
            ScheduleCount++;
            LastDelay = delay;
            _callback = callback;
            return new Subscription(this, callback);
        }

        public void Fire()
        {
            var callback = _callback;
            _callback = null;
            callback?.Invoke();
        }

        private void Cancel(Action callback)
        {
            if (ReferenceEquals(_callback, callback))
            {
                _callback = null;
            }
        }

        private sealed class Subscription : IDisposable
        {
            private readonly FakeLongPressScheduler _owner;
            private readonly Action _callback;
            private bool _disposed;

            public Subscription(FakeLongPressScheduler owner, Action callback)
            {
                _owner = owner;
                _callback = callback;
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _owner.Cancel(_callback);
            }
        }
    }

    [AvaloniaFact]
    public void LongPressSelectsWordAndShowsHandlesUntilRelease()
    {
        var scheduler = new FakeLongPressScheduler();
        var editor = TextEditor("hello world");
        var (window, surface) = InputTestSupport.ShowEditor(editor, longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var line = LineFor(surface, editor, 0);
            var local = CharLocalPoint(line, 7);
            int pressOffset = line.GetOffsetFromPoint(local);
            Assert.InRange(pressOffset, 6, 10);
            var surfacePoint = InputTestSupport.SurfacePoint(surface, line, local);
            var windowPoint = ToWindow(window, surface, surfacePoint);

            using var touch = window.TouchBegin(windowPoint, RawInputModifiers.None);
            Assert.True(scheduler.HasPending);
            Assert.Equal(TimeSpan.FromMilliseconds(500), scheduler.LastDelay);

            scheduler.Fire();
            Assert.Equal(new DocumentSelection(new NodePath(0), 6, 11), editor.Selection);
            Assert.False(scheduler.HasPending);
            Assert.True(surface.TryGetSelectionHandleCenters(out var start, out var end));

            var caretStart = line.GetCaretRect(6);
            var anchor = line.TranslatePoint(new Point(caretStart.X, caretStart.Bottom), surface);
            Assert.NotNull(anchor);
            Assert.Equal(anchor.Value.X, start.X, 1);
            Assert.Equal(
                anchor.Value.Y + SelectionHandleMetrics.StemLength + SelectionHandleMetrics.KnobRadius,
                start.Y,
                1);
            Assert.True(start.Y > anchor.Value.Y);
            Assert.True(end.X > start.X);

            var overlay = OverlayOf(surface);
            Assert.True(overlay.IsVisible);

            window.TouchEnd(touch, windowPoint, RawInputModifiers.None);
            surface.UpdateLayout();
            Assert.Equal(new DocumentSelection(new NodePath(0), 6, 11), editor.Selection);
            Assert.True(surface.TryGetSelectionHandleCenters(out _, out _));
            var block = InputTestSupport.BlockAt(editor, 0);
            Assert.Equal(6, block.SelectionStart);
            Assert.Equal(11, block.SelectionEnd);
            Assert.False(block.HasCaret);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LongPressDragExtendsAndShrinksFromPressedWord()
    {
        var scheduler = new FakeLongPressScheduler();
        var editor = TextEditor("hello world again");
        var (window, surface) = InputTestSupport.ShowEditor(editor, longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var line = LineFor(surface, editor, 0);
            var pressLocal = CharLocalPoint(line, 7);
            var pressPoint = ToWindow(
                window,
                surface,
                InputTestSupport.SurfacePoint(surface, line, pressLocal));
            using var touch = window.TouchBegin(pressPoint, RawInputModifiers.None);
            scheduler.Fire();
            Assert.Equal(new DocumentSelection(new NodePath(0), 6, 11), editor.Selection);

            var leftLocal = CharLocalPoint(line, 2);
            int leftOffset = line.GetOffsetFromPoint(leftLocal);
            Assert.True(leftOffset < 6);
            var leftSurface = InputTestSupport.SurfacePoint(surface, line, leftLocal);
            var leftWindow = ToWindow(window, surface, leftSurface);
            window.TouchMove(touch, leftWindow, RawInputModifiers.None);
            surface.UpdateLayout();
            Assert.Equal(
                new DocumentSelection(new NodePath(0), leftOffset, 11),
                editor.Selection);
            Assert.True(surface.TryGetSelectionHandleCenters(out _, out _));

            var rightLocal = CharLocalPoint(line, 15);
            int rightOffset = line.GetOffsetFromPoint(rightLocal);
            Assert.True(rightOffset > 11);
            var rightSurface = InputTestSupport.SurfacePoint(surface, line, rightLocal);
            var rightWindow = ToWindow(window, surface, rightSurface);
            window.TouchMove(touch, rightWindow, RawInputModifiers.None);
            window.TouchEnd(touch, rightWindow, RawInputModifiers.None);
            surface.UpdateLayout();
            Assert.Equal(
                new DocumentSelection(new NodePath(0), 6, rightOffset),
                editor.Selection);
            Assert.True(surface.TryGetSelectionHandleCenters(out _, out _));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LongPressDragExtendsSelectionAcrossBlocks()
    {
        var scheduler = new FakeLongPressScheduler();
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "hello world"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "second line"));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor, longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var firstLine = LineFor(surface, editor, 0);
            var secondLine = LineFor(surface, editor, 1);
            var pressPoint = ToWindow(
                window,
                surface,
                InputTestSupport.SurfacePoint(surface, firstLine, CharLocalPoint(firstLine, 2)));
            using var touch = window.TouchBegin(pressPoint, RawInputModifiers.None);
            scheduler.Fire();
            Assert.Equal(new DocumentSelection(new NodePath(0), 0, 5), editor.Selection);

            var secondLocal = CharLocalPoint(secondLine, 3);
            int secondOffset = secondLine.GetOffsetFromPoint(secondLocal);
            Assert.True(secondOffset > 0);
            var secondSurface = InputTestSupport.SurfacePoint(surface, secondLine, secondLocal);
            var secondWindow = ToWindow(window, surface, secondSurface);
            window.TouchMove(touch, secondWindow, RawInputModifiers.None);
            window.TouchEnd(touch, secondWindow, RawInputModifiers.None);
            surface.UpdateLayout();

            Assert.NotNull(editor.Selection);
            Assert.Equal(new DocumentPosition(new NodePath(0), 0), editor.Selection!.Start);
            Assert.Equal(new DocumentPosition(new NodePath(1), secondOffset), editor.Selection.End);
            Assert.False(editor.Selection.IsCollapsed);
            Assert.True(surface.TryGetSelectionHandleCenters(out _, out _));

            var first = InputTestSupport.BlockAt(editor, 0);
            var second = InputTestSupport.BlockAt(editor, 1);
            Assert.Equal(0, first.SelectionStart);
            Assert.Equal(11, first.SelectionEnd);
            Assert.Equal(0, second.SelectionStart);
            Assert.Equal(secondOffset, second.SelectionEnd);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void VerticalDragBeyondSlopCancelsLongPressAndScrollsWithoutSelection()
    {
        var scheduler = new FakeLongPressScheduler();
        var editor = LongEditor();
        Assert.NotNull(editor.Selection);
        var initialSelection = editor.Selection!;
        var (window, surface) = InputTestSupport.ShowEditor(
            editor,
            width: 500,
            height: 220,
            longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            Assert.True(scrollViewer.Extent.Height > scrollViewer.Viewport.Height);
            var startSurface = VisibleTextPoint(surface);
            var startWindow = ToWindow(window, surface, startSurface);

            using var touch = window.TouchBegin(startWindow, RawInputModifiers.None);
            Assert.True(scheduler.HasPending);

            var movedSurface = new Point(startSurface.X, startSurface.Y - 40);
            var movedWindow = ToWindow(window, surface, movedSurface);
            window.TouchMove(touch, movedWindow, RawInputModifiers.None);
            Assert.False(scheduler.HasPending);
            Assert.InRange(scrollViewer.Offset.Y, 39d, 41d);
            Assert.Equal(initialSelection, editor.Selection);

            scheduler.Fire();
            Assert.Equal(initialSelection, editor.Selection);
            Assert.False(surface.TryGetSelectionHandleCenters(out _, out _));

            window.TouchEnd(touch, movedWindow, RawInputModifiers.None);
            surface.UpdateLayout();
            Assert.InRange(scrollViewer.Offset.Y, 39d, 41d);
            Assert.Equal(initialSelection, editor.Selection);
            Assert.False(surface.TryGetSelectionHandleCenters(out _, out _));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HorizontalDragBeyondSlopCancelsLongPressWithoutSelection()
    {
        var scheduler = new FakeLongPressScheduler();
        var editor = LongEditor();
        Assert.NotNull(editor.Selection);
        var initialSelection = editor.Selection!;
        var (window, surface) = InputTestSupport.ShowEditor(
            editor,
            width: 500,
            height: 220,
            longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            var startSurface = VisibleTextPoint(surface);
            var startWindow = ToWindow(window, surface, startSurface);
            var endSurface = new Point(startSurface.X + 120, startSurface.Y);
            var endWindow = ToWindow(window, surface, endSurface);

            using var touch = window.TouchBegin(startWindow, RawInputModifiers.None);
            Assert.True(scheduler.HasPending);
            window.TouchMove(touch, endWindow, RawInputModifiers.None);
            Assert.False(scheduler.HasPending);
            scheduler.Fire();
            window.TouchEnd(touch, endWindow, RawInputModifiers.None);
            surface.UpdateLayout();

            Assert.Equal(0, scrollViewer.Offset.Y);
            Assert.Equal(0, scrollViewer.Offset.X);
            Assert.Equal(initialSelection, editor.Selection);
            Assert.False(surface.TryGetSelectionHandleCenters(out _, out _));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EarlyReleaseBeforeTimeoutCancelsLongPressAndActsAsTap()
    {
        var scheduler = new FakeLongPressScheduler();
        var editor = TextEditor("hello world");
        var (window, surface) = InputTestSupport.ShowEditor(editor, longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var line = LineFor(surface, editor, 0);
            var local = CharLocalPoint(line, 7);
            var surfacePoint = InputTestSupport.SurfacePoint(surface, line, local);
            var windowPoint = ToWindow(window, surface, surfacePoint);

            using var touch = window.TouchBegin(windowPoint, RawInputModifiers.None);
            Assert.True(scheduler.HasPending);
            window.TouchEnd(touch, windowPoint, RawInputModifiers.None);
            Assert.False(scheduler.HasPending);
            scheduler.Fire();
            surface.UpdateLayout();

            Assert.NotNull(editor.Selection);
            Assert.True(editor.Selection!.IsCollapsed);
            Assert.NotEqual(new DocumentSelection(new NodePath(0), 6, 11), editor.Selection);
            Assert.False(surface.TryGetSelectionHandleCenters(out _, out _));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CaptureLostBeforeTimeoutCancelsLongPressAndLeavesSelection()
    {
        var scheduler = new FakeLongPressScheduler();
        var editor = TextEditor("hello world", offset: 2);
        Assert.NotNull(editor.Selection);
        var initialSelection = editor.Selection!;
        var (window, surface) = InputTestSupport.ShowEditor(editor, longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var line = LineFor(surface, editor, 0);
            var surfacePoint = InputTestSupport.SurfacePoint(surface, line, CharLocalPoint(line, 7));
            var windowPoint = ToWindow(window, surface, surfacePoint);

            var touch = window.TouchBegin(windowPoint, RawInputModifiers.None);
            Assert.True(scheduler.HasPending);
            touch.Dispose();
            Assert.False(scheduler.HasPending);
            scheduler.Fire();
            Assert.Equal(initialSelection, editor.Selection);
            Assert.False(surface.TryGetSelectionHandleCenters(out _, out _));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EditorSwapBeforeTimeoutCancelsLongPress()
    {
        var scheduler = new FakeLongPressScheduler();
        var firstEditor = TextEditor("hello world", offset: 2);
        var secondEditor = TextEditor("second editor");
        var (window, surface) = InputTestSupport.ShowEditor(firstEditor, longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var line = LineFor(surface, firstEditor, 0);
            var surfacePoint = InputTestSupport.SurfacePoint(surface, line, CharLocalPoint(line, 7));
            var windowPoint = ToWindow(window, surface, surfacePoint);
            var touch = window.TouchBegin(windowPoint, RawInputModifiers.None);
            Assert.True(scheduler.HasPending);

            surface.Editor = secondEditor;
            surface.UpdateLayout();
            Assert.False(scheduler.HasPending);
            scheduler.Fire();
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
                firstEditor.Selection);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
                secondEditor.Selection);
            Assert.False(surface.TryGetSelectionHandleCenters(out _, out _));
            touch.Dispose();
        }
        finally
        {
            window.Close();
            firstEditor.Dispose();
            secondEditor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchDoubleTapWordSelectionShowsHandlesAndMouseSelectionDoesNot()
    {
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var scheduler = new FakeLongPressScheduler();
        var editor = TextEditor("hello world");
        var (window, surface) = InputTestSupport.ShowEditor(
            editor,
            () => now,
            longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var line = LineFor(surface, editor, 0);
            var surfacePoint = InputTestSupport.SurfacePoint(surface, line, CharLocalPoint(line, 7));
            var windowPoint = ToWindow(window, surface, surfacePoint);

            TouchTap(window, windowPoint);
            TouchTap(window, windowPoint);
            surface.UpdateLayout();

            Assert.Equal(new DocumentSelection(new NodePath(0), 6, 11), editor.Selection);
            Assert.True(surface.TryGetSelectionHandleCenters(out _, out _));
            var overlay = OverlayOf(surface);
            Assert.True(overlay.IsVisible);
            Assert.NotNull(overlay.Fill);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MouseDragSelectionDoesNotShowTouchHandles()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "beta"));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            surface.UpdateLayout();
            var firstLine = LineFor(surface, editor, 0);
            var secondLine = LineFor(surface, editor, 1);
            var startWindow = ToWindow(
                window,
                surface,
                InputTestSupport.SurfacePoint(surface, firstLine, CharLocalPoint(firstLine, 0)));
            var endSurface = InputTestSupport.SurfacePoint(surface, secondLine, CharLocalPoint(secondLine, 2));
            var endWindow = ToWindow(window, surface, endSurface);

            window.MouseDown(startWindow, MouseButton.Left, RawInputModifiers.None);
            window.MouseMove(endWindow, RawInputModifiers.LeftMouseButton);
            window.MouseUp(endWindow, MouseButton.Left, RawInputModifiers.None);
            surface.UpdateLayout();

            Assert.NotNull(editor.Selection);
            Assert.False(editor.Selection!.IsCollapsed);
            Assert.False(surface.TryGetSelectionHandleCenters(out _, out _));
            Assert.False(OverlayOf(surface).IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ProgrammaticSelectionDoesNotShowTouchHandles()
    {
        var editor = TextEditor("hello world");
        editor.SetSelection(DocumentSelection.Create(new NodePath(0), 0, 5));
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            surface.UpdateLayout();
            Assert.False(surface.TryGetSelectionHandleCenters(out _, out _));
            Assert.False(OverlayOf(surface).IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DraggingStartAndEndHandlesChangesSelectionAndKeepsHandles()
    {
        var scheduler = new FakeLongPressScheduler();
        var editor = TextEditor("hello world again");
        var (window, surface) = InputTestSupport.ShowEditor(editor, longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var line = LineFor(surface, editor, 0);
            LongPressWord(window, surface, scheduler, line, 7);
            Assert.Equal(new DocumentSelection(new NodePath(0), 6, 11), editor.Selection);
            Assert.Equal(1, scheduler.ScheduleCount);

            Assert.True(surface.TryGetSelectionHandleCenters(out var startCenter, out _));
            var leftLocal = CharLocalPoint(line, 2);
            int leftOffset = line.GetOffsetFromPoint(leftLocal);
            Assert.True(leftOffset < 6);
            var leftSurface = InputTestSupport.SurfacePoint(surface, line, leftLocal);
            TouchDrag(
                window,
                ToWindow(window, surface, startCenter),
                ToWindow(window, surface, leftSurface));
            surface.UpdateLayout();

            Assert.Equal(
                new DocumentSelection(new NodePath(0), leftOffset, 11),
                editor.Selection);
            Assert.True(surface.TryGetSelectionHandleCenters(out _, out var endCenter));
            Assert.Equal(1, scheduler.ScheduleCount);
            Assert.False(scheduler.HasPending);

            var rightLocal = CharLocalPoint(line, 15);
            int rightOffset = line.GetOffsetFromPoint(rightLocal);
            Assert.True(rightOffset > 11);
            var rightSurface = InputTestSupport.SurfacePoint(surface, line, rightLocal);
            TouchDrag(
                window,
                ToWindow(window, surface, endCenter),
                ToWindow(window, surface, rightSurface));
            surface.UpdateLayout();

            Assert.Equal(
                new DocumentSelection(new NodePath(0), leftOffset, rightOffset),
                editor.Selection);
            Assert.True(surface.TryGetSelectionHandleCenters(out _, out _));
            Assert.True(OverlayOf(surface).IsVisible);
            Assert.Equal(1, scheduler.ScheduleCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DraggingHandlePastOppositeEndpointSwapsEndpointsAndKeepsHandles()
    {
        var scheduler = new FakeLongPressScheduler();
        var editor = TextEditor("hello world again");
        var (window, surface) = InputTestSupport.ShowEditor(editor, longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var line = LineFor(surface, editor, 0);
            LongPressWord(window, surface, scheduler, line, 7);
            Assert.Equal(new DocumentSelection(new NodePath(0), 6, 11), editor.Selection);
            Assert.True(surface.TryGetSelectionHandleCenters(out _, out var endCenter));

            var leftLocal = CharLocalPoint(line, 2);
            int leftOffset = line.GetOffsetFromPoint(leftLocal);
            Assert.True(leftOffset < 6);
            var leftSurface = InputTestSupport.SurfacePoint(surface, line, leftLocal);
            TouchDrag(
                window,
                ToWindow(window, surface, endCenter),
                ToWindow(window, surface, leftSurface));
            surface.UpdateLayout();

            Assert.Equal(
                new DocumentSelection(new NodePath(0), leftOffset, 6),
                editor.Selection);
            Assert.True(surface.TryGetSelectionHandleCenters(out var startCenter, out var swappedEndCenter));
            Assert.True(swappedEndCenter.X > startCenter.X);
            Assert.True(OverlayOf(surface).IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void OverlappingHandleHitTargetsChooseNearestAndTakePrecedenceOverTouchGesture()
    {
        var scheduler = new FakeLongPressScheduler();
        var editor = TextEditor("a-b");
        var (window, surface) = InputTestSupport.ShowEditor(editor, longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var line = LineFor(surface, editor, 0);
            LongPressWord(window, surface, scheduler, line, 1);
            Assert.Equal(new DocumentSelection(new NodePath(0), 1, 2), editor.Selection);
            Assert.True(surface.TryGetSelectionHandleCenters(out var startCenter, out var endCenter));
            Assert.Equal(startCenter.Y, endCenter.Y, 1);
            Assert.True(Math.Abs(endCenter.X - startCenter.X) < SelectionHandleMetrics.HitRadius * 2d);

            var pressSurface = new Point(
                startCenter.X + (endCenter.X - startCenter.X) * 0.75,
                startCenter.Y);
            Assert.True(Math.Abs(pressSurface.X - startCenter.X) <= SelectionHandleMetrics.HitRadius);
            Assert.True(Math.Abs(pressSurface.X - endCenter.X) <= SelectionHandleMetrics.HitRadius);

            var targetLocal = CharLocalPoint(line, 0);
            int targetOffset = line.GetOffsetFromPoint(targetLocal);
            Assert.Equal(0, targetOffset);
            var targetSurface = InputTestSupport.SurfacePoint(surface, line, targetLocal);
            var pressWindow = ToWindow(window, surface, pressSurface);
            using var touch = window.TouchBegin(pressWindow, RawInputModifiers.None);
            Assert.Equal(1, scheduler.ScheduleCount);
            var targetWindow = ToWindow(window, surface, targetSurface);
            window.TouchMove(touch, targetWindow, RawInputModifiers.None);
            window.TouchEnd(touch, targetWindow, RawInputModifiers.None);
            surface.UpdateLayout();

            Assert.Equal(new DocumentSelection(new NodePath(0), 0, 1), editor.Selection);
            Assert.True(surface.TryGetSelectionHandleCenters(out _, out _));
            Assert.Equal(1, scheduler.ScheduleCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchTapElsewhereCollapsesSelectionAndHidesHandles()
    {
        var scheduler = new FakeLongPressScheduler();
        var editor = TextEditor("hello world");
        var (window, surface) = InputTestSupport.ShowEditor(editor, longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var line = LineFor(surface, editor, 0);
            LongPressWord(window, surface, scheduler, line, 7);
            Assert.True(surface.TryGetSelectionHandleCenters(out _, out _));

            var tapLocal = CharLocalPoint(line, 2);
            int tapOffset = line.GetOffsetFromPoint(tapLocal);
            var tapSurface = InputTestSupport.SurfacePoint(surface, line, tapLocal);
            TouchTap(window, ToWindow(window, surface, tapSurface));
            surface.UpdateLayout();

            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), tapOffset)),
                editor.Selection);
            Assert.False(surface.TryGetSelectionHandleCenters(out _, out _));
            Assert.False(OverlayOf(surface).IsVisible);
            Assert.False(editor.Toolbar.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MouseAndKeyboardInputHideTouchSelectionHandles()
    {
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var scheduler = new FakeLongPressScheduler();
        var editor = TextEditor("hello world");
        var (window, surface) = InputTestSupport.ShowEditor(
            editor,
            () => now,
            longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var line = LineFor(surface, editor, 0);
            var surfacePoint = InputTestSupport.SurfacePoint(surface, line, CharLocalPoint(line, 7));
            var windowPoint = ToWindow(window, surface, surfacePoint);

            TouchTap(window, windowPoint);
            TouchTap(window, windowPoint);
            surface.UpdateLayout();
            Assert.True(surface.TryGetSelectionHandleCenters(out _, out _));

            InputTestSupport.FocusSurface(surface);
            InputTestSupport.PressKey(window, Key.Right, RawInputModifiers.Shift);
            surface.UpdateLayout();
            Assert.NotNull(editor.Selection);
            Assert.False(editor.Selection!.IsCollapsed);
            Assert.False(surface.TryGetSelectionHandleCenters(out _, out _));

            now = now.AddSeconds(2);
            TouchTap(window, windowPoint);
            TouchTap(window, windowPoint);
            surface.UpdateLayout();
            Assert.True(surface.TryGetSelectionHandleCenters(out _, out _));

            var shiftClickLocal = CharLocalPoint(line, 2);
            var shiftClickSurface = InputTestSupport.SurfacePoint(surface, line, shiftClickLocal);
            InputTestSupport.Click(
                window,
                ToWindow(window, surface, shiftClickSurface),
                RawInputModifiers.Shift);
            surface.UpdateLayout();
            Assert.NotNull(editor.Selection);
            Assert.False(editor.Selection!.IsCollapsed);
            Assert.False(surface.TryGetSelectionHandleCenters(out _, out _));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LongPressOnInteractiveCheckBoxDoesNotScheduleSelectionTimer()
    {
        var scheduler = new FakeLongPressScheduler();
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "hello"),
            BlockTestSupport.TextBlock(
                BlockTypes.TodoList,
                "task",
                BlockTestSupport.Attrs((AttributeKeys.Checked, false))));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 2);
        var (window, surface) = InputTestSupport.ShowEditor(editor, longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var checkBox = Assert.Single(surface.GetVisualDescendants().OfType<CheckBox>());
            var center = new Point(checkBox.Bounds.Width / 2d, checkBox.Bounds.Height / 2d);
            var point = checkBox.TranslatePoint(center, window);
            Assert.True(point.HasValue);

            using var touch = window.TouchBegin(point.Value, RawInputModifiers.None);
            Assert.Equal(0, scheduler.ScheduleCount);
            Assert.False(scheduler.HasPending);
            scheduler.Fire();
            Assert.Equal(new DocumentSelection(new NodePath(0), 2, 2), editor.Selection);
            window.TouchEnd(touch, point.Value, RawInputModifiers.None);
            surface.UpdateLayout();

            var todo = Assert.IsType<TodoBlockViewModel>(editor.Blocks[1]);
            Assert.True(todo.IsChecked);
            Assert.Equal(new DocumentSelection(new NodePath(0), 2, 2), editor.Selection);
            Assert.False(surface.TryGetSelectionHandleCenters(out _, out _));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HandlesForLastLineStayWithinPhoneSurfaceBounds()
    {
        var scheduler = new FakeLongPressScheduler();
        var editor = LongEditor(20);
        var (window, surface) = InputTestSupport.ShowEditor(
            editor,
            width: 360,
            height: 300,
            longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            scrollViewer.Offset = new Vector(0, Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height));
            surface.UpdateLayout();
            var lastLine = LineFor(surface, editor, 19);
            var surfacePoint = InputTestSupport.CharCenterSurfacePoint(surface, lastLine, 1);
            Assert.True(new Rect(0, 0, surface.Bounds.Width, surface.Bounds.Height).Contains(surfacePoint));

            using var touch = window.TouchBegin(
                ToWindow(window, surface, surfacePoint),
                RawInputModifiers.None);
            scheduler.Fire();
            window.TouchEnd(
                touch,
                ToWindow(window, surface, surfacePoint),
                RawInputModifiers.None);
            surface.UpdateLayout();

            Assert.True(surface.TryGetSelectionHandleCenters(out var start, out var end));
            Assert.True(start.Y + SelectionHandleMetrics.KnobRadius <= surface.Bounds.Height + 0.5d);
            Assert.True(end.Y + SelectionHandleMetrics.KnobRadius <= surface.Bounds.Height + 0.5d);
            Assert.True(start.Y - SelectionHandleMetrics.KnobRadius >= 0d);
            Assert.True(end.Y - SelectionHandleMetrics.KnobRadius >= 0d);
            Assert.True(start.X - SelectionHandleMetrics.KnobRadius >= 0d);
            Assert.True(end.X + SelectionHandleMetrics.KnobRadius <= surface.Bounds.Width + 0.5d);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SelectionHandleOverlayUsesThemeTokenAndRuntimeOverride()
    {
        var scheduler = new FakeLongPressScheduler();
        var editor = TextEditor("hello world");
        var surface = new EditorSurface(() => DateTime.UtcNow, scheduler) { Editor = editor };
        var overrides = new ResourceDictionary
        {
            ["UnieditorSelectionHandleBrush"] = new SolidColorBrush(Color.Parse("#FF00AA00")),
        };
        var window = TestThemeSupport.ShowSurface(surface, overrides: overrides);
        try
        {
            surface.UpdateLayout();
            var line = LineFor(surface, editor, 0);
            var surfacePoint = InputTestSupport.SurfacePoint(surface, line, CharLocalPoint(line, 7));
            using var touch = window.TouchBegin(
                ToWindow(window, surface, surfacePoint),
                RawInputModifiers.None);
            scheduler.Fire();
            window.TouchEnd(
                touch,
                ToWindow(window, surface, surfacePoint),
                RawInputModifiers.None);
            surface.UpdateLayout();

            Assert.True(surface.TryGetSelectionHandleCenters(out _, out _));
            var overlay = OverlayOf(surface);
            Assert.True(overlay.IsVisible);
            var fill = Assert.IsAssignableFrom<ISolidColorBrush>(overlay.Fill);
            Assert.Equal(Color.Parse("#FF00AA00"), fill.Color);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    private static void DoubleTapFirstWord(EditorViewModel editor, UnieditorView view, Window window)
    {
        view.Surface.UpdateLayout();
        var line = Assert.IsType<RichTextLine>(view.Surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
        var surfacePoint = InputTestSupport.SurfacePoint(view.Surface, line, CharLocalPoint(line, 7));
        var windowPoint = ToWindow(window, view.Surface, surfacePoint);
        TouchTap(window, windowPoint);
        TouchTap(window, windowPoint);
        Pump(window);
    }

    private static void AssertToolbarWithinView(UnieditorView view)
    {
        var origin = view.ToolbarView.TranslatePoint(default, view);
        Assert.NotNull(origin);
        Assert.True(origin.Value.X >= -0.01d);
        Assert.True(origin.Value.Y >= -0.01d);
        Assert.True(origin.Value.X + view.ToolbarView.Bounds.Width <= view.Bounds.Width + 0.5d);
        Assert.True(origin.Value.Y + view.ToolbarView.Bounds.Height <= view.Bounds.Height + 0.5d);
    }

    [AvaloniaFact]
    public void TouchToolbarBoldTappableWithTouchAndKeepsSelectionAndHandles()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "hello world"),
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "second paragraph")),
            new NodePath(0),
            0);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, width: 411, height: 740);
        try
        {
            DoubleTapFirstWord(editor, view, window);
            var selection = editor.Selection;
            Assert.Equal(new DocumentSelection(new NodePath(0), 6, 11), selection);
            Assert.True(editor.Toolbar.IsVisible);
            Assert.True(view.ToolbarView.IsVisible);
            Assert.True(view.ToolbarOverlay.IsVisible);
            Assert.True(view.Surface.TryGetSelectionHandleCenters(out _, out _));
            AssertToolbarWithinView(view);

            var boldButton = view.ToolbarView.GetVisualDescendants()
                .OfType<ToolbarButton>()
                .Single(button => button.DataContext is ToolbarItemViewModel item && item.Key == "bold");
            var boldCenter = boldButton.TranslatePoint(
                new Point(boldButton.Bounds.Width / 2d, boldButton.Bounds.Height / 2d),
                window);
            Assert.NotNull(boldCenter);
            TouchTap(window, boldCenter.Value);
            Pump(window);

            Assert.True(FormattingCommands.IsBoldActive(editor.State));
            Assert.True(editor.Toolbar.FormatItems.Single(item => item.Key == "bold").IsActive);
            Assert.Equal(selection, editor.Selection);
            Assert.True(editor.Toolbar.IsVisible);
            Assert.True(view.ToolbarView.IsVisible);
            Assert.True(view.ToolbarOverlay.IsVisible);
            Assert.True(view.Surface.TryGetSelectionHandleCenters(out _, out _));
            AssertToolbarWithinView(view);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchToolbarPopoverRowAndOutsideTapWorkWithTouchOnPhoneWidth()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "hello world"),
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "second paragraph"),
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "third paragraph")),
            new NodePath(0),
            0);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, width: 411, height: 740);
        try
        {
            DoubleTapFirstWord(editor, view, window);
            Assert.True(editor.Toolbar.IsVisible);
            var selection = editor.Selection;
            Assert.NotNull(selection);

            var blockTypeButton = view.ToolbarView.GetVisualDescendants()
                .OfType<ToolbarButton>()
                .Single(button => button.Classes.Contains("block-type-button"));
            var blockTypeCenter = blockTypeButton.TranslatePoint(
                new Point(blockTypeButton.Bounds.Width / 2d, blockTypeButton.Bounds.Height / 2d),
                window);
            Assert.NotNull(blockTypeCenter);
            TouchTap(window, blockTypeCenter.Value);
            Pump(window);

            Assert.True(editor.Toolbar.IsBlockTypePickerOpen);
            var popup = view.ToolbarView.GetVisualDescendants()
                .OfType<Popup>()
                .Single(candidate => candidate.Name == "BlockTypePopover");
            Assert.True(popup.IsOpen);
            Assert.NotNull(popup.Child);
            var heading2 = popup.Child.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.DataContext is BlockTypeItemViewModel item && item.Key == "heading2");
            var heading2Center = heading2.TranslatePoint(
                new Point(heading2.Bounds.Width / 2d, heading2.Bounds.Height / 2d),
                window);
            Assert.NotNull(heading2Center);
            TouchTap(window, heading2Center.Value);
            Pump(window);

            var node = editor.State.Document.Root.Children[0];
            Assert.Equal(BlockTypes.Heading, node.Type);
            Assert.Equal(2, node.Attributes.GetInt(AttributeKeys.Level));
            Assert.False(popup.IsOpen);
            Assert.True(editor.Toolbar.IsVisible);
            Assert.NotNull(editor.Selection);
            Assert.False(editor.Selection!.IsCollapsed);
            Assert.True(editor.Selection.Contains(selection.Start));
            Assert.True(editor.Selection.Contains(selection.End));
            Assert.True(view.Surface.TryGetSelectionHandleCenters(out _, out _));
            AssertToolbarWithinView(view);

            var firstLine = Assert.IsType<RichTextLine>(
                view.Surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var tapSurface = InputTestSupport.SurfacePoint(
                view.Surface,
                firstLine,
                CharLocalPoint(firstLine, 2));
            var tapWindow = ToWindow(window, view.Surface, tapSurface);
            TouchTap(window, tapWindow);
            Pump(window);

            Assert.True(editor.Selection!.IsCollapsed);
            Assert.False(view.Surface.TryGetSelectionHandleCenters(out _, out _));
            Assert.False(editor.Toolbar.IsVisible);
            Assert.False(view.ToolbarView.IsVisible);
            Assert.False(view.ToolbarOverlay.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
