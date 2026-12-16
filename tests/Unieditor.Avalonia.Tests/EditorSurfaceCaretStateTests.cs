using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Xunit;
using static Unieditor.Avalonia.Tests.CaretTestSupport;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfaceCaretStateTests
{
    [AvaloniaFact]
    public void EmptyBlockPlaceholderStaysVisibleWhenBlinkHidesCaret()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "")),
            new NodePath(0),
            0);
        var (window, surface, scheduler, _) = ShowCaretEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            var line = LineFor(surface, editor);
            Assert.True(line.ShowPlaceholder);
            Assert.True(line.HasCaret);
            Assert.True(line.IsCaretVisible);

            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);
            Assert.True(line.HasCaret);
            Assert.True(line.ShowPlaceholder);

            var lineOrigin = line.TranslatePoint(default, window);
            Assert.NotNull(lineOrigin);
            var pixels = CapturePixels(window, out int width, out int height);
            double scaleX = width / Math.Max(1d, window.Bounds.Width);
            double scaleY = height / Math.Max(1d, window.Bounds.Height);
            int nonBackground = 0;
            int lineLeft = (int)Math.Max(0, lineOrigin!.Value.X * scaleX);
            int lineRight = (int)Math.Min(width, (lineOrigin.Value.X + line.Bounds.Width) * scaleX);
            int lineTop = (int)Math.Max(0, lineOrigin.Value.Y * scaleY);
            int lineBottom = (int)Math.Min(height, (lineOrigin.Value.Y + line.Bounds.Height) * scaleY);
            for (int y = lineTop; y < lineBottom; y++)
            {
                for (int x = lineLeft; x < lineRight; x++)
                {
                    int index = (y * width + x) * 4;
                    if (pixels[index] < 245 || pixels[index + 1] < 245 || pixels[index + 2] < 245)
                    {
                        nonBackground++;
                    }
                }
            }

            Assert.True(nonBackground > 0);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReadOnlyEditorHidesCaretEvenFocusedAndEditableToggleRestartsBlink()
    {
        var editor = TextEditor("abc", 1);
        editor.IsEditable = false;
        var (window, surface, scheduler, _) = ShowCaretEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            var line = LineFor(surface, editor);

            Assert.True(surface.IsFocused);
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);
            Assert.True(line.HasCaret);
            Assert.False(scheduler.IsRunning);
            Assert.False(scheduler.FireTick());

            editor.IsEditable = true;
            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(line.IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(1, scheduler.ScheduleCount);
            Assert.Equal(EditorSurface.CaretBlinkInterval, scheduler.LastInterval);

            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);

            editor.IsEditable = false;
            Assert.False(surface.IsCaretVisible);
            Assert.False(line.IsCaretVisible);
            Assert.False(scheduler.IsRunning);

            editor.IsEditable = true;
            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(line.IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(2, scheduler.ScheduleCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SwappingEditorWhileFocusedUpdatesCaretStateAndBlinkTimer()
    {
        var first = TextEditor("first", 0);
        var second = TextEditor("second", 0);
        var (window, surface, scheduler, _) = ShowCaretEditor(first);
        try
        {
            InputTestSupport.FocusSurface(surface);
            Assert.True(surface.IsCaretVisible);
            Assert.True(scheduler.FireTick());
            Assert.False(surface.IsCaretVisible);

            surface.Editor = second;
            window.UpdateLayout();

            Assert.True(surface.IsCaretVisible);
            Assert.True(surface.IsCaretBlinkVisible);
            Assert.True(LineFor(surface, second).IsCaretVisible);
            Assert.True(scheduler.IsRunning);
            Assert.Equal(EditorSurface.CaretBlinkInterval, scheduler.LastInterval);

            second.IsEditable = false;
            Assert.False(surface.IsCaretVisible);
            Assert.False(scheduler.IsRunning);

            surface.Editor = null;
            Assert.False(surface.IsCaretVisible);
            Assert.False(scheduler.IsRunning);
        }
        finally
        {
            window.Close();
            first.Dispose();
            second.Dispose();
        }
    }
}
