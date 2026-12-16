using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class RichTextLineRenderTests
{
    [AvaloniaFact]
    public void RenderWithSelectionCompositionAndCaretDoesNotThrow()
    {
        var window = new Window { Width = 400, Height = 150 };
        var line = new RichTextLine
        {
            Content = RichTextLineTestSupport.MixedContent(),
            FontSize = 18,
            Foreground = Brushes.Black,
            LinkBrush = Brushes.Blue,
            CodeBackgroundBrush = Brushes.LightGray,
            CodeForegroundBrush = Brushes.DarkRed,
            SelectionBrush = Brushes.LightBlue,
            SelectionStart = 2,
            SelectionEnd = 12,
            SelectionCornerRadius = new CornerRadius(2),
            CompositionBrush = Brushes.LightGreen,
            CompositionStart = 6,
            CompositionLength = 4,
            CaretBrush = Brushes.Black,
            HasCaret = true,
            CaretOffset = 5,
        };
        window.Content = line;
        window.Show();
        try
        {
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
        }
    }

    [AvaloniaFact]
    public void RenderEmptyContentAndOutOfRangeOffsetsDoesNotThrow()
    {
        var window = new Window { Width = 200, Height = 100 };
        var line = new RichTextLine
        {
            Content = RichTextContent.Empty,
            SelectionBrush = Brushes.LightBlue,
            SelectionStart = -100,
            SelectionEnd = 999,
            CompositionBrush = Brushes.LightGreen,
            CompositionStart = -5,
            CompositionLength = 999,
            CaretBrush = Brushes.Black,
            HasCaret = true,
            CaretOffset = 999,
        };
        window.Content = line;
        window.Show();
        try
        {
            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            frame.Dispose();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void RenderWrappedAlignedTextDoesNotThrow()
    {
        var window = new Window { Width = 120, Height = 200 };
        var line = new RichTextLine
        {
            Content = new RichTextContent(new[] { new InlineRun("one two three four five six seven") }),
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            SelectionBrush = Brushes.LightBlue,
            SelectionStart = 4,
            SelectionEnd = 15,
            CaretBrush = Brushes.Black,
            HasCaret = true,
            CaretOffset = 8,
        };
        window.Content = line;
        window.Show();
        try
        {
            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            frame.Dispose();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void RenderInlineMathPlaceholderDoesNotThrow()
    {
        var window = new Window { Width = 200, Height = 100 };
        var line = new RichTextLine
        {
            Content = new RichTextContent(new[] { new InlineRun("\uFFFC", InlineMath: "x^2") }),
            SelectionBrush = Brushes.LightBlue,
            SelectionStart = 0,
            SelectionEnd = 1,
            CaretBrush = Brushes.Black,
            HasCaret = true,
            CaretOffset = 1,
        };
        window.Content = line;
        window.Show();
        try
        {
            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            frame.Dispose();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void DarkThemeContrastAdjustsInlineColorsAndDetectsLightHighlights()
    {
        var darkText = Color.Parse("#FFF0EFED");
        var colored = Color.Parse("#FF0F766E");
        var highlight = Color.Parse("#FFFDE68A");

        Assert.False(RichTextLine.IsLightColor(colored));
        Assert.True(RichTextLine.IsLightColor(highlight));
        Assert.True(RichTextLine.IsLightColor(Colors.White));
        Assert.False(RichTextLine.IsLightColor(Colors.Black));

        var adjusted = RichTextLine.EnsureDarkThemeContrast(colored, darkText);
        Assert.NotEqual(colored, adjusted);
        Assert.True(adjusted.R > colored.R && adjusted.G > colored.G && adjusted.B > colored.B);
        Assert.Equal(darkText, RichTextLine.EnsureDarkThemeContrast(darkText, darkText));
        Assert.Equal(highlight, RichTextLine.EnsureDarkThemeContrast(highlight, darkText));
    }

}
