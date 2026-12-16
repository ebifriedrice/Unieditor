using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Xunit;
using static Unieditor.Avalonia.Tests.CaretTestSupport;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfaceCaretWindowTests
{
    [AvaloniaFact]
    public void WindowDeactivationHidesCaretAndReactivationRestartsSolidBlink()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor();
        try
        {
            var line = LineFor(surface, editor);
            InputTestSupport.FocusSurface(surface);
            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(line.IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            var schedules = scheduler.ScheduleCount;

            DeactivateWindow(window);

            Assert.False(window.IsActive);
            Assert.True(surface.IsFocused);
            Assert.True(line.HasCaret);
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);
            Assert.False(scheduler.IsRunning);
            Assert.False(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);

            ActivateWindow(window);

            Assert.True(window.IsActive);
            Assert.True(surface.IsFocused);
            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(line.IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(schedules + 1, scheduler.ScheduleCount);
            Assert.Equal(EditorSurface.CaretBlinkInterval, scheduler.LastInterval);

            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);
            Assert.True(scheduler.FireTick());
            Assert.True(surface.IsCaretVisible);
            Assert.True(line.IsCaretVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DeactivatingDuringHiddenBlinkPhaseKeepsCaretHiddenUntilReactivationShowsSolid()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor();
        try
        {
            var line = LineFor(surface, editor);
            InputTestSupport.FocusSurface(surface);
            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            Assert.False(surface.IsCaretBlinkVisible);
            var schedules = scheduler.ScheduleCount;

            DeactivateWindow(window);

            Assert.True(surface.IsFocused);
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);
            Assert.False(scheduler.IsRunning);
            Assert.False(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);

            ActivateWindow(window);

            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(line.IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(schedules + 1, scheduler.ScheduleCount);
            Assert.Equal(EditorSurface.CaretBlinkInterval, scheduler.LastInterval);

            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void FocusingSurfaceInInactiveWindowWaitsForWindowActivation()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor();
        try
        {
            var line = LineFor(surface, editor);
            DeactivateWindow(window);

            InputTestSupport.FocusSurface(surface);

            Assert.True(surface.IsFocused);
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);
            Assert.False(scheduler.IsRunning);
            Assert.False(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            var schedules = scheduler.ScheduleCount;

            ActivateWindow(window);

            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(line.IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(schedules + 1, scheduler.ScheduleCount);
            Assert.Equal(EditorSurface.CaretBlinkInterval, scheduler.LastInterval);

            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReactivatingWindowWithoutSurfaceFocusKeepsCaretHidden()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor();
        try
        {
            InputTestSupport.FocusSurface(surface);
            Assert.True(surface.IsCaretVisible);
            DeactivateWindow(window);

            var focusManager = TopLevel.GetTopLevel(surface)!.FocusManager!;
            focusManager.Focus(null, NavigationMethod.Unspecified, KeyModifiers.None);
            Assert.False(surface.IsFocused);
            Assert.False(surface.IsCaretVisible);
            Assert.False(LineFor(surface, editor).IsCaretVisible);
            Assert.False(scheduler.IsRunning);

            var titleBox = surface.GetVisualDescendants()
                .OfType<TextBox>()
                .First(box => box.Classes.Contains("page-title"));
            Assert.True(titleBox.Focus());
            Assert.False(surface.IsFocused);
            Assert.True(surface.IsKeyboardFocusWithin);

            ActivateWindow(window);

            Assert.False(surface.IsFocused);
            Assert.False(surface.IsCaretVisible);
            Assert.False(LineFor(surface, editor).IsCaretVisible);
            Assert.False(scheduler.IsRunning);
            Assert.False(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);

            InputTestSupport.FocusSurface(surface);

            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(LineFor(surface, editor).IsCaretVisible);
            Assert.True(scheduler.IsRunning);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReadOnlyEditorStaysHiddenAcrossWindowReactivationUntilEditable()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor();
        try
        {
            var line = LineFor(surface, editor);
            InputTestSupport.FocusSurface(surface);
            Assert.True(surface.IsCaretVisible);
            var visibleSchedules = scheduler.ScheduleCount;

            editor.IsEditable = false;
            Assert.False(surface.IsCaretVisible);
            Assert.False(scheduler.IsRunning);

            DeactivateWindow(window);
            Assert.False(surface.IsCaretVisible);
            Assert.False(scheduler.IsRunning);

            ActivateWindow(window);
            Assert.True(window.IsActive);
            Assert.True(surface.IsFocused);
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);
            Assert.False(scheduler.IsRunning);
            Assert.False(scheduler.FireTick());
            Assert.Equal(visibleSchedules, scheduler.ScheduleCount);

            editor.IsEditable = true;

            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(line.IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(visibleSchedules + 1, scheduler.ScheduleCount);
            Assert.Equal(EditorSurface.CaretBlinkInterval, scheduler.LastInterval);

            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HidingSurfaceHidesCaretAndStopsBlinkUntilShownAgain()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor();
        try
        {
            var line = LineFor(surface, editor);
            InputTestSupport.FocusSurface(surface);
            Assert.True(surface.IsCaretVisible);
            var schedules = scheduler.ScheduleCount;

            surface.IsVisible = false;

            Assert.False(surface.IsEffectivelyVisible);
            Assert.False(surface.IsFocused);
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);
            Assert.False(scheduler.IsRunning);
            Assert.False(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);

            surface.IsVisible = true;

            Assert.True(surface.IsEffectivelyVisible);
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);
            Assert.False(scheduler.IsRunning);
            Assert.Equal(schedules, scheduler.ScheduleCount);

            InputTestSupport.FocusSurface(surface);

            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(line.IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(schedules + 1, scheduler.ScheduleCount);
            Assert.Equal(EditorSurface.CaretBlinkInterval, scheduler.LastInterval);

            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SwappingEditorWhileWindowInactiveKeepsCaretHiddenUntilReactivation()
    {
        var first = TextEditor("first", 0);
        var second = TextEditor("second", 0);
        var (window, surface, scheduler, _) = ShowCaretEditor(first);
        try
        {
            InputTestSupport.FocusSurface(surface);
            Assert.True(surface.IsCaretVisible);
            DeactivateWindow(window);

            surface.Editor = second;
            window.UpdateLayout();

            Assert.False(surface.IsCaretVisible);
            Assert.False(LineFor(surface, second).IsCaretVisible);
            Assert.False(scheduler.IsRunning);
            Assert.False(scheduler.FireTick());
            var schedules = scheduler.ScheduleCount;

            ActivateWindow(window);

            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(LineFor(surface, second).IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(schedules + 1, scheduler.ScheduleCount);
            Assert.Equal(EditorSurface.CaretBlinkInterval, scheduler.LastInterval);

            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
        }
        finally
        {
            window.Close();
            first.Dispose();
            second.Dispose();
        }
    }

    [AvaloniaFact]
    public void DetachingFromDeactivatedWindowReleasesWindowSubscriptions()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor();
        try
        {
            var line = LineFor(surface, editor);
            InputTestSupport.FocusSurface(surface);
            DeactivateWindow(window);
            Assert.False(surface.IsCaretVisible);
            Assert.False(scheduler.IsRunning);
            var schedules = scheduler.ScheduleCount;

            window.Content = null;
            ActivateWindow(window);

            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);
            Assert.False(scheduler.IsRunning);
            Assert.False(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            Assert.Equal(schedules, scheduler.ScheduleCount);

            DeactivateWindow(window);
            ActivateWindow(window);

            Assert.False(surface.IsCaretVisible);
            Assert.False(scheduler.IsRunning);
            Assert.Equal(schedules, scheduler.ScheduleCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReparentingSurfaceTracksOnlyTheNewWindowActivation()
    {
        var (firstWindow, surface, scheduler, editor) = ShowCaretEditor();
        Window? secondWindow = null;
        try
        {
            InputTestSupport.FocusSurface(surface);
            Assert.True(surface.IsCaretVisible);
            Assert.True(scheduler.IsRunning);

            firstWindow.Content = null;
            Assert.False(surface.IsCaretVisible);
            Assert.False(scheduler.IsRunning);

            secondWindow = TestThemeSupport.ShowSurface(surface);
            Dispatcher.UIThread.RunJobs();
            Assert.True(secondWindow.IsActive);

            InputTestSupport.FocusSurface(surface);
            Assert.True(surface.IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            var schedules = scheduler.ScheduleCount;

            DeactivateWindow(firstWindow);
            Assert.True(surface.IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(schedules, scheduler.ScheduleCount);

            DeactivateWindow(secondWindow);
            Assert.False(surface.IsCaretVisible);
            Assert.False(scheduler.IsRunning);

            ActivateWindow(secondWindow);
            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(schedules + 1, scheduler.ScheduleCount);
        }
        finally
        {
            secondWindow?.Close();
            firstWindow.Close();
            editor.Dispose();
        }
    }
}
