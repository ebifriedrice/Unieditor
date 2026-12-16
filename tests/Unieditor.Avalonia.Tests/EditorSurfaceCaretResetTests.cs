using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Xunit;
using static Unieditor.Avalonia.Tests.CaretTestSupport;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfaceCaretResetTests
{
    [AvaloniaFact]
    public void TypingNavigationAndCaretChangesResetHiddenBlinkToSolidAndRestartInterval()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor(TextEditor("hello", 2));
        try
        {
            InputTestSupport.FocusSurface(surface);
            var line = LineFor(surface, editor);

            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            int schedules = scheduler.ScheduleCount;

            InputTestSupport.TypeText(window, "X");
            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(line.IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            Assert.True(scheduler.ScheduleCount > schedules);
            Assert.Equal(EditorSurface.CaretBlinkInterval, scheduler.LastInterval);

            schedules = scheduler.ScheduleCount;
            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            InputTestSupport.PressKey(window, Key.Right);
            Assert.True(surface.IsCaretVisible);
            Assert.True(scheduler.ScheduleCount > schedules);
            Assert.True(scheduler.IsRunning);

            schedules = scheduler.ScheduleCount;
            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            InputTestSupport.PressKey(window, Key.Left);
            Assert.True(surface.IsCaretVisible);
            Assert.True(scheduler.ScheduleCount > schedules);

            schedules = scheduler.ScheduleCount;
            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            editor.SetCaret(new DocumentPosition(new NodePath(0), 0));
            Assert.True(surface.IsCaretVisible);
            Assert.True(scheduler.ScheduleCount > schedules);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PointerClickResetsCaretBlinkEvenWhenCaretStaysAtSameOffset()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor(TextEditor("hello", 0));
        try
        {
            InputTestSupport.FocusSurface(surface);
            surface.UpdateLayout();
            var line = LineFor(surface, editor);
            var local = new Point(line.GetCaretRect(0).X + 0.5, line.Bounds.Height * 0.5);
            var windowPoint = line.TranslatePoint(local, window);
            Assert.True(windowPoint.HasValue);
            var offset = line.GetOffsetFromPoint(local);
            editor.SetCaret(new DocumentPosition(new NodePath(0), offset));

            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            int schedules = scheduler.ScheduleCount;

            InputTestSupport.Click(window, windowPoint!.Value);

            Assert.True(surface.IsFocused);
            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(scheduler.IsRunning);
            Assert.True(scheduler.ScheduleCount > schedules);
            Assert.Equal(EditorSurface.CaretBlinkInterval, scheduler.LastInterval);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void KeyPressThatDoesNotMoveCaretStillResetsHiddenBlink()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor(TextEditor("hello", 5));
        try
        {
            InputTestSupport.FocusSurface(surface);
            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            int schedules = scheduler.ScheduleCount;

            InputTestSupport.PressKey(window, Key.Right);

            Assert.Equal(new DocumentSelection(new NodePath(0), 5, 5), editor.Selection);
            Assert.True(surface.IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            Assert.True(scheduler.ScheduleCount > schedules);
            Assert.Equal(EditorSurface.CaretBlinkInterval, scheduler.LastInterval);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchTapResetsHiddenBlinkAndShowsSolidCaret()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor(TextEditor("hello", 2));
        try
        {
            InputTestSupport.FocusSurface(surface);
            surface.UpdateLayout();
            var line = LineFor(surface, editor);
            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            int schedules = scheduler.ScheduleCount;

            var surfacePoint = InputTestSupport.CharCenterSurfacePoint(surface, line, 3);
            var windowPoint = surface.TranslatePoint(surfacePoint, window);
            Assert.True(windowPoint.HasValue);
            using var touch = window.TouchBegin(windowPoint!.Value, RawInputModifiers.None);
            window.TouchEnd(touch, windowPoint.Value, RawInputModifiers.None);
            surface.UpdateLayout();

            Assert.True(surface.IsFocused);
            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(scheduler.IsRunning);
            Assert.True(scheduler.ScheduleCount > schedules);
            Assert.Equal(EditorSurface.CaretBlinkInterval, scheduler.LastInterval);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void UndoRedoAndImeCompositionUpdatesResetBlink()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor(TextEditor("hello", 2));
        try
        {
            InputTestSupport.FocusSurface(surface);
            InputTestSupport.TypeText(window, "X");
            var line = LineFor(surface, editor);

            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            int schedules = scheduler.ScheduleCount;
            editor.Undo();
            Assert.True(surface.IsCaretVisible);
            Assert.True(scheduler.ScheduleCount > schedules);
            Assert.True(scheduler.IsRunning);

            schedules = scheduler.ScheduleCount;
            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            editor.Redo();
            Assert.True(surface.IsCaretVisible);
            Assert.True(scheduler.ScheduleCount > schedules);

            var client = Assert.IsType<Unieditor.Avalonia.Input.EditorImeClient>(surface.ImeClient);
            schedules = scheduler.ScheduleCount;
            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            client.SetPreeditText("ni");
            Assert.True(surface.IsCaretVisible);
            Assert.True(scheduler.ScheduleCount > schedules);
            Assert.True(line.IsCaretVisible);

            schedules = scheduler.ScheduleCount;
            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            client.SetPreeditText("nih");
            Assert.True(surface.IsCaretVisible);
            Assert.True(scheduler.ScheduleCount > schedules);

            schedules = scheduler.ScheduleCount;
            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            client.SetPreeditText(null);
            Assert.True(surface.IsCaretVisible);
            Assert.True(scheduler.ScheduleCount > schedules);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NonCollapsedSelectionHasNoCaretAndCollapsingItShowsSolidCaret()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor(TextEditor("hello world", 0));
        try
        {
            InputTestSupport.FocusSurface(surface);
            var line = LineFor(surface, editor);
            var start = new DocumentPosition(new NodePath(0), 0);
            var end = new DocumentPosition(new NodePath(0), 5);
            editor.SetSelection(new DocumentSelection(start, end));

            Assert.False(line.HasCaret);
            Assert.Equal(0, line.SelectionStart);
            Assert.Equal(5, line.SelectionEnd);
            Assert.NotNull(line.SelectionBrush);
            var visiblePhasePixels = CapturePixels(window);

            Assert.True(scheduler.FireTick());
            Assert.False(line.IsCaretVisible);
            Assert.False(line.HasCaret);
            Assert.Equal(0, line.SelectionStart);
            Assert.Equal(5, line.SelectionEnd);
            Assert.NotNull(line.SelectionBrush);
            var hiddenPhasePixels = CapturePixels(window);
            Assert.Equal(visiblePhasePixels, hiddenPhasePixels);

            editor.SetCaret(new DocumentPosition(new NodePath(0), 3));
            Assert.True(line.HasCaret);
            Assert.True(line.IsCaretVisible);
            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(EditorSurface.CaretBlinkInterval, scheduler.LastInterval);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
