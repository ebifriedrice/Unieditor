using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Code;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class RichTextLineSyntaxTests
{
    private static RichTextLine CreateLine(RichTextContent content, string? language, double width = 460)
    {
        var line = new RichTextLine
        {
            Content = content,
            SyntaxLanguage = language,
            Foreground = Brushes.Black,
            FontSize = 18,
            SyntaxKeywordBrush = new SolidColorBrush(Color.Parse("#FFFF0000")),
            SyntaxTypeBrush = new SolidColorBrush(Color.Parse("#FF0000FF")),
            SyntaxStringBrush = new SolidColorBrush(Color.Parse("#FFFF8800")),
            SyntaxNumberBrush = new SolidColorBrush(Color.Parse("#FF00AA00")),
            SyntaxCommentBrush = new SolidColorBrush(Color.Parse("#FF808080")),
            SyntaxFunctionBrush = new SolidColorBrush(Color.Parse("#FFAA00AA")),
            SyntaxPropertyBrush = new SolidColorBrush(Color.Parse("#FF008888")),
            SyntaxOperatorBrush = new SolidColorBrush(Color.Parse("#FF444444")),
            SyntaxPunctuationBrush = new SolidColorBrush(Color.Parse("#FF666666")),
            SyntaxTagBrush = new SolidColorBrush(Color.Parse("#FFCC0000")),
            SyntaxAttributeBrush = new SolidColorBrush(Color.Parse("#FF886600")),
            SyntaxConstantBrush = new SolidColorBrush(Color.Parse("#FF0066CC")),
        };
        line.Measure(new Size(width, double.PositiveInfinity));
        line.Arrange(new Rect(0, 0, width, line.DesiredSize.Height));
        return line;
    }

    private static byte[] CapturePixels(Window window)
    {
        window.UpdateLayout();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        try
        {
            int width = frame.PixelSize.Width;
            int height = frame.PixelSize.Height;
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

            return pixels;
        }
        finally
        {
            frame.Dispose();
        }
    }

    private static int CountNear(byte[] pixels, Color target, int tolerance = 28)
    {
        var count = 0;
        for (var i = 0; i + 3 < pixels.Length; i += 4)
        {
            var b = pixels[i];
            var g = pixels[i + 1];
            var r = pixels[i + 2];
            var a = pixels[i + 3];
            if (a > 200 &&
                Math.Abs(r - target.R) <= tolerance &&
                Math.Abs(g - target.G) <= tolerance &&
                Math.Abs(b - target.B) <= tolerance)
            {
                count++;
            }
        }

        return count;
    }

    [Fact]
    public void SyntaxHighlightingOnlyActivatesForKnownLanguagesAndCachesTokens()
    {
        var content = new RichTextContent(new[] { new InlineRun("var x = 42; // note") });
        var line = new RichTextLine { Content = content };

        Assert.Empty(line.SyntaxTokens);
        line.SyntaxLanguage = "text";
        Assert.Empty(line.SyntaxTokens);
        line.SyntaxLanguage = "unknown-lang";
        Assert.Empty(line.SyntaxTokens);

        line.SyntaxLanguage = "csharp";
        var tokens = line.SyntaxTokens;
        Assert.NotEmpty(tokens);
        Assert.Equal(SyntaxHighlighter.Tokenize(content.Text, "csharp"), tokens);
        Assert.Contains(tokens, token => token.Kind == SyntaxTokenKind.Keyword);
        Assert.Contains(tokens, token => token.Kind == SyntaxTokenKind.Number);
        Assert.Contains(tokens, token => token.Kind == SyntaxTokenKind.Comment);
        Assert.Same(tokens, line.SyntaxTokens);

        line.Content = new RichTextContent(new[] { new InlineRun("var x = 42; // note") });
        Assert.Same(tokens, line.SyntaxTokens);

        line.Content = new RichTextContent(new[] { new InlineRun("const y = 1;") });
        var updated = line.SyntaxTokens;
        Assert.NotSame(tokens, updated);
        Assert.Contains(updated, token => token.Kind == SyntaxTokenKind.Keyword);

        line.SyntaxLanguage = "javascript";
        var scriptTokens = line.SyntaxTokens;
        Assert.NotSame(updated, scriptTokens);
        Assert.Equal(SyntaxHighlighter.Tokenize("const y = 1;", "javascript"), scriptTokens);

        line.SyntaxLanguage = null;
        Assert.Empty(line.SyntaxTokens);
    }

    [AvaloniaFact]
    public void SyntaxHighlightingKeepsGeometryIdenticalToPlainRendering()
    {
        var content = new RichTextContent(new[]
        {
            new InlineRun("var value = 42; // note\nConsole.WriteLine(\"hi\");"),
        });
        var highlighted = CreateLine(content, "csharp");
        var plain = CreateLine(content, null);

        Assert.True(highlighted.HasLayout);
        Assert.Equal(plain.DesiredSize, highlighted.DesiredSize);
        Assert.Equal(plain.Bounds, highlighted.Bounds);
        for (var offset = 0; offset <= content.Length; offset += 3)
        {
            Assert.Equal(plain.GetCaretRect(offset), highlighted.GetCaretRect(offset));
        }

        Assert.Equal(plain.GetRangeBounds(0, 3), highlighted.GetRangeBounds(0, 3));
        Assert.Equal(plain.GetRangeBounds(4, 5), highlighted.GetRangeBounds(4, 5));
        Assert.Equal(plain.GetOffsetFromPoint(new Point(80, 10)), highlighted.GetOffsetFromPoint(new Point(80, 10)));
        Assert.NotEmpty(highlighted.SyntaxTokens);
    }

    [AvaloniaFact]
    public void SyntaxHighlightingRendersEachCategoryWithItsBrush()
    {
        var content = new RichTextContent(new[]
        {
            new InlineRun("var x = 42; // note\nConsole.WriteLine(\"hi\");"),
        });
        var line = CreateLine(content, "csharp");
        var window = new Window
        {
            Width = 640,
            Height = 140,
            Content = new Border
            {
                Background = Brushes.White,
                Padding = new Thickness(16),
                Child = line,
            },
        };
        window.Show();
        try
        {
            var pixels = CapturePixels(window);
            Assert.True(CountNear(pixels, Color.Parse("#FFFF0000")) > 0, "keyword red missing");
            Assert.True(CountNear(pixels, Color.Parse("#FF00AA00")) > 0, "number green missing");
            Assert.True(CountNear(pixels, Color.Parse("#FF808080")) > 0, "comment gray missing");
            Assert.True(CountNear(pixels, Color.Parse("#FF0000FF")) > 0, "type blue missing");
            Assert.True(CountNear(pixels, Color.Parse("#FFAA00AA")) > 0, "function magenta missing");
            Assert.True(CountNear(pixels, Color.Parse("#FFFF8800")) > 0, "string orange missing");

            line.SyntaxLanguage = "text";
            var plainPixels = CapturePixels(window);
            Assert.Equal(0, CountNear(plainPixels, Color.Parse("#FFFF0000")));
            Assert.Equal(0, CountNear(plainPixels, Color.Parse("#FFAA00AA")));
            Assert.Empty(line.SyntaxTokens);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SelectionAndCaretRemainVisibleOverSyntaxColors()
    {
        var content = new RichTextContent(new[] { new InlineRun("var x = 42; // note") });
        var line = CreateLine(content, "csharp");
        line.SelectionBrush = new SolidColorBrush(Color.Parse("#CC00FFFF"));
        line.SelectionStart = 0;
        line.SelectionEnd = 7;
        line.CaretBrush = new SolidColorBrush(Color.Parse("#FFFF00FF"));
        line.CaretWidth = 3;
        line.HasCaret = true;
        line.CaretOffset = 3;
        Assert.NotEmpty(line.GetSelectionRects(0, 7));
        Assert.True(line.GetCaretRect(3).Width > 0);

        var window = new Window
        {
            Width = 640,
            Height = 120,
            Content = new Border
            {
                Background = Brushes.White,
                Padding = new Thickness(16),
                Child = line,
            },
        };
        window.Show();
        try
        {
            var pixels = CapturePixels(window);
            Assert.True(CountNear(pixels, Color.Parse("#FFFF00FF")) > 0, "caret magenta missing");
            Assert.True(CountNear(pixels, Color.Parse("#FF00FFFF"), tolerance: 120) > 0, "selection cyan missing");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ExplicitRunFontColorWinsOverSyntaxBrush()
    {
        var content = new RichTextContent(new[]
        {
            new InlineRun("var", FontColor: "#FF00FF00"),
        });
        var line = CreateLine(content, "csharp");
        var window = new Window
        {
            Width = 300,
            Height = 100,
            Content = new Border
            {
                Background = Brushes.White,
                Padding = new Thickness(16),
                Child = line,
            },
        };
        window.Show();
        try
        {
            var pixels = CapturePixels(window);
            Assert.True(CountNear(pixels, Color.Parse("#FF00FF00")) > 0, "explicit green missing");
            Assert.Equal(0, CountNear(pixels, Color.Parse("#FFFF0000")));
        }
        finally
        {
            window.Close();
        }
    }
}
