using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Xunit;
using static Unieditor.Avalonia.Tests.CaretTestSupport;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfaceCaretFocusTests
{
    [AvaloniaFact]
    public void FocusedEditableSurfaceShowsCaretAndBlinkTicksToggleIt()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor();
        try
        {
            var line = LineFor(surface, editor);
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);
            Assert.False(scheduler.IsRunning);
            Assert.Equal(0, scheduler.ScheduleCount);

            editor.SetCaret(new DocumentPosition(new NodePath(0), 1));
            window.UpdateLayout();
            Assert.False(surface.IsCaretVisible);
            Assert.False(scheduler.IsRunning);
            Assert.Equal(0, scheduler.ScheduleCount);

            InputTestSupport.FocusSurface(surface);

            Assert.True(surface.IsFocused);
            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(line.IsCaretVisible);
            Assert.True(line.HasCaret);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(1, scheduler.ScheduleCount);
            Assert.Equal(EditorSurface.CaretBlinkInterval, scheduler.LastInterval);

            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretBlinkVisible);
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);
            Assert.True(line.HasCaret);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(1, scheduler.ScheduleCount);
            Assert.Equal(1, scheduler.TickCount);

            Assert.True(scheduler.FireTick());
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(surface.IsCaretVisible);
            Assert.True(line.IsCaretVisible);

            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);

            Assert.True(scheduler.FireTick());
            Assert.True(surface.IsCaretVisible);
            Assert.True(line.IsCaretVisible);
            Assert.Equal(1, scheduler.ScheduleCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void FocusMovingToPageTitleHidesCaretAndStopsBlinkTimer()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor();
        try
        {
            InputTestSupport.FocusSurface(surface);
            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            var scheduleCount = scheduler.ScheduleCount;

            var titleBox = surface.GetVisualDescendants()
                .OfType<TextBox>()
                .First(box => box.Classes.Contains("page-title"));
            Assert.True(titleBox.Focus());
            Assert.True(titleBox.IsFocused);
            Assert.False(surface.IsFocused);
            Assert.True(surface.IsKeyboardFocusWithin);

            var line = LineFor(surface, editor);
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);
            Assert.False(scheduler.IsRunning);
            Assert.False(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            Assert.Equal(scheduleCount, scheduler.ScheduleCount);

            InputTestSupport.FocusSurface(surface);
            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(line.IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(scheduleCount + 1, scheduler.ScheduleCount);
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
    public void ClearingFocusHidesCaretUntilSurfaceRegainsFocus()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor();
        try
        {
            InputTestSupport.FocusSurface(surface);
            Assert.True(surface.IsCaretVisible);

            var focusManager = TopLevel.GetTopLevel(surface)!.FocusManager!;
            focusManager.Focus(null, NavigationMethod.Unspecified, KeyModifiers.None);

            Assert.False(surface.IsFocused);
            Assert.False(surface.IsCaretVisible);
            Assert.False(LineFor(surface, editor).IsCaretVisible);
            Assert.False(scheduler.IsRunning);

            InputTestSupport.FocusSurface(surface);
            Assert.True(surface.IsCaretVisible);
            Assert.True(LineFor(surface, editor).IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(EditorSurface.CaretBlinkInterval, scheduler.LastInterval);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DetachingSurfaceStopsBlinkTimerAndHidesCaret()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor();
        try
        {
            InputTestSupport.FocusSurface(surface);
            Assert.True(surface.IsCaretVisible);
            Assert.True(scheduler.IsRunning);

            window.Content = null;

            Assert.False(surface.IsCaretVisible);
            Assert.False(scheduler.IsRunning);
            Assert.False(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NewlyRealizedLinesInheritSurfaceCaretVisibility()
    {
        var (window, surface, scheduler, editor) = ShowCaretEditor(TextEditor("alpha"));
        try
        {
            Assert.False(LineFor(surface, editor).IsCaretVisible);

            editor.SetCaret(new DocumentPosition(new NodePath(0), 5));
            editor.InsertNewline();
            window.UpdateLayout();
            Assert.Equal(2, editor.Blocks.Count);
            var inserted = LineFor(surface, editor, 1);
            Assert.False(inserted.IsCaretVisible);

            InputTestSupport.FocusSurface(surface);
            Assert.True(LineFor(surface, editor, 0).IsCaretVisible);
            Assert.True(inserted.IsCaretVisible);
            Assert.True(scheduler.FireTick());
            Assert.False(inserted.IsCaretVisible);

            var pageLayout = surface.GetVisualDescendants()
                .OfType<StackPanel>()
                .First(panel => panel.Classes.Contains("page-layout"));
            var extra = new RichTextLine
            {
                Content = new Unieditor.ViewModels.Presentation.RichTextContent(
                    new[] { new Unieditor.ViewModels.Presentation.InlineRun("extra") }),
                HasCaret = true,
                CaretOffset = 0,
                CaretBrush = Brushes.Black,
            };
            pageLayout.Children.Add(extra);
            window.UpdateLayout();
            Assert.False(extra.IsCaretVisible);

            Assert.True(scheduler.FireTick());
            Assert.True(extra.IsCaretVisible);
            Assert.True(inserted.IsCaretVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void FocusedCaretBlinkChangesRenderedPixels()
    {
        var editor = TextEditor("abc", 1);
        var (window, surface, scheduler, _) = ShowCaretEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            var visiblePixels = CapturePixels(window);

            Assert.True(scheduler.FireTick());
            var hiddenPixels = CapturePixels(window);
            Assert.NotEqual(visiblePixels, hiddenPixels);

            Assert.True(scheduler.FireTick());
            var visibleAgainPixels = CapturePixels(window);
            Assert.Equal(visiblePixels, visibleAgainPixels);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
