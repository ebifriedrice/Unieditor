using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class PlaceholderTests
{
    private static RichTextLine CreateLine(
        RichTextContent? content = null,
        bool show = true,
        string? text = "Type something",
        IBrush? placeholderBrush = null,
        IBrush? foreground = null)
    {
        var line = new RichTextLine
        {
            Content = content,
            ShowPlaceholder = show,
            PlaceholderText = text,
            Foreground = foreground ?? Brushes.Black,
            FontSize = 16,
        };
        if (placeholderBrush is not null)
        {
            line.PlaceholderBrush = placeholderBrush;
        }

        return line;
    }

    private static Window ShowLine(RichTextLine line, ResourceDictionary? overrides = null)
    {
        var window = new Window
        {
            Width = 420,
            Height = 90,
            RequestedThemeVariant = ThemeVariant.Light,
        };
        TestThemeSupport.ApplyTheme(window, overrides);
        window.Content = new Border
        {
            Background = Brushes.White,
            Child = line,
        };
        window.Show();
        window.UpdateLayout();
        return window;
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

    private static int CountPixels(byte[] pixels, Func<byte, byte, byte, bool> predicate)
    {
        int count = 0;
        for (int i = 0; i + 3 < pixels.Length; i += 4)
        {
            if (predicate(pixels[i], pixels[i + 1], pixels[i + 2]))
            {
                count++;
            }
        }

        return count;
    }

    [AvaloniaFact]
    public void PlaceholderPropertiesDefaultToNeutralValues()
    {
        var line = new RichTextLine();

        Assert.Null(line.PlaceholderText);
        Assert.Null(line.PlaceholderBrush);
        Assert.False(line.ShowPlaceholder);
    }

    [AvaloniaFact]
    public void EmptyFocusedBlockShowsPlaceholderWhileUnfocusedOrNonEmptyBlocksHideIt()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, ""),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "text"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, ""));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var third = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var firstLine = Assert.IsType<RichTextLine>(surface.FindLine(first));
            var secondLine = Assert.IsType<RichTextLine>(surface.FindLine(second));
            var thirdLine = Assert.IsType<RichTextLine>(surface.FindLine(third));

            Assert.True(firstLine.ShowPlaceholder);
            Assert.Equal("Type '/' for commands", firstLine.PlaceholderText);
            var brush = Assert.IsAssignableFrom<ISolidColorBrush>(firstLine.PlaceholderBrush);
            Assert.Equal(Color.Parse("#FFA19E99"), brush.Color);
            Assert.False(secondLine.ShowPlaceholder);
            Assert.False(thirdLine.ShowPlaceholder);

            editor.SetCaret(new DocumentPosition(second.Path, 1));
            window.UpdateLayout();

            Assert.False(firstLine.ShowPlaceholder);
            Assert.True(secondLine.ShowPlaceholder);
            Assert.False(thirdLine.ShowPlaceholder);

            editor.SetCaret(new DocumentPosition(third.Path, 0));
            window.UpdateLayout();

            Assert.False(firstLine.ShowPlaceholder);
            Assert.False(secondLine.ShowPlaceholder);
            Assert.True(thirdLine.ShowPlaceholder);
            Assert.Equal("Type '/' for commands", thirdLine.PlaceholderText);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PlaceholderDoesNotAffectGeometryLengthOrHitTesting()
    {
        var content = RichTextContent.Empty;
        var withPlaceholder = new RichTextLine
        {
            Content = content,
            FontSize = 20,
            LineHeight = 30,
            PlaceholderText = "A long placeholder string",
            PlaceholderBrush = Brushes.Gray,
            ShowPlaceholder = true,
        };
        var withoutPlaceholder = new RichTextLine
        {
            Content = content,
            FontSize = 20,
            LineHeight = 30,
            PlaceholderText = "A long placeholder string",
            PlaceholderBrush = Brushes.Gray,
            ShowPlaceholder = false,
        };
        var constraint = new Size(240, double.PositiveInfinity);
        withPlaceholder.Measure(constraint);
        withoutPlaceholder.Measure(constraint);
        withPlaceholder.Arrange(new Rect(0, 0, 240, withPlaceholder.DesiredSize.Height));
        withoutPlaceholder.Arrange(new Rect(0, 0, 240, withoutPlaceholder.DesiredSize.Height));

        Assert.Equal(withoutPlaceholder.DesiredSize, withPlaceholder.DesiredSize);
        Assert.Equal(0, withPlaceholder.LogicalLength);
        Assert.Equal(0, withPlaceholder.GetOffsetFromPoint(new Point(200, 10)));
        Assert.Equal(withoutPlaceholder.GetCaretRect(0), withPlaceholder.GetCaretRect(0));
        Assert.Equal(withoutPlaceholder.GetCaretX(0), withPlaceholder.GetCaretX(0));
        Assert.Empty(withPlaceholder.GetSelectionRects(0, 1));
        Assert.Equal(withPlaceholder.GetCaretRect(0), withPlaceholder.GetRangeBounds(0, 0));
        Assert.Equal(withoutPlaceholder.LineCount, withPlaceholder.LineCount);
        Assert.Equal(withoutPlaceholder.GetOffsetFromPoint(new Point(10, 10)), withPlaceholder.GetOffsetFromPoint(new Point(10, 10)));
    }

    [AvaloniaFact]
    public void PlaceholderRendersOnlyForEmptyContentWhenShown()
    {
        var emptyVisible = new RichTextLine
        {
            Content = RichTextContent.Empty,
            ShowPlaceholder = true,
            PlaceholderText = "Hi",
            PlaceholderBrush = Brushes.Red,
            Foreground = Brushes.Black,
            FontSize = 16,
        };
        var emptyHidden = new RichTextLine
        {
            Content = RichTextContent.Empty,
            ShowPlaceholder = false,
            PlaceholderText = "Hi",
            PlaceholderBrush = Brushes.Red,
            Foreground = Brushes.Black,
            FontSize = 16,
        };
        byte[] emptyVisiblePixels;
        var window = ShowLine(emptyVisible);
        try
        {
            emptyVisiblePixels = CapturePixels(window);
        }
        finally
        {
            window.Close();
        }

        window = ShowLine(emptyHidden);
        try
        {
            var emptyHiddenPixels = CapturePixels(window);
            Assert.NotEqual(emptyHiddenPixels, emptyVisiblePixels);
            Assert.Equal(0, CountPixels(emptyHiddenPixels, (r, g, b) => r < 245 || g < 245 || b < 245));
            Assert.True(CountPixels(emptyVisiblePixels, (r, g, b) => r < 245 || g < 245 || b < 245) > 0);
        }
        finally
        {
            window.Close();
        }

        var nonEmptyVisible = new RichTextLine
        {
            Content = new RichTextContent(new[] { new InlineRun("content") }),
            ShowPlaceholder = true,
            PlaceholderText = "Hi",
            PlaceholderBrush = Brushes.Red,
            Foreground = Brushes.Black,
            FontSize = 16,
        };
        var nonEmptyHidden = new RichTextLine
        {
            Content = new RichTextContent(new[] { new InlineRun("content") }),
            ShowPlaceholder = false,
            PlaceholderText = "Hi",
            PlaceholderBrush = Brushes.Red,
            Foreground = Brushes.Black,
            FontSize = 16,
        };
        byte[] nonEmptyVisiblePixels;
        window = ShowLine(nonEmptyVisible);
        try
        {
            nonEmptyVisiblePixels = CapturePixels(window);
        }
        finally
        {
            window.Close();
        }

        window = ShowLine(nonEmptyHidden);
        try
        {
            var nonEmptyHiddenPixels = CapturePixels(window);
            Assert.Equal(nonEmptyHiddenPixels, nonEmptyVisiblePixels);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ThemePlaceholderBrushFlowsThroughStyleAndSupportsOverrides()
    {
        var line = CreateLine(show: true, text: "Themed", placeholderBrush: null);
        var overrides = new ResourceDictionary
        {
            ["UnieditorPlaceholderBrush"] = new SolidColorBrush(Color.Parse("#FFFF00FF")),
        };
        var window = ShowLine(line, overrides);
        try
        {
            var brush = Assert.IsAssignableFrom<ISolidColorBrush>(line.PlaceholderBrush);
            Assert.Equal(Color.Parse("#FFFF00FF"), brush.Color);
            var pixels = CapturePixels(window);
            Assert.True(CountPixels(pixels, (r, g, b) => r > 150 && g < 100 && b > 150) > 0);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void BlockViewsExposeBlockSpecificPlaceholderCopy()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, ""),
            BlockTestSupport.TextBlock(
                BlockTypes.Heading,
                "",
                BlockTestSupport.Attrs((AttributeKeys.Level, 2))),
            BlockTestSupport.TextBlock(BlockTypes.BulletedList, ""),
            BlockTestSupport.TextBlock(BlockTypes.NumberedList, ""),
            BlockTestSupport.TextBlock(BlockTypes.TodoList, ""),
            BlockTestSupport.TextBlock(BlockTypes.Quote, ""),
            BlockTestSupport.TextBlock(BlockTypes.Code, ""),
            BlockTestSupport.TextBlock(BlockTypes.Callout, ""));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var expected = new[]
            {
                "Type '/' for commands",
                "Heading 2",
                "List",
                "List",
                "To-do",
                "Quote",
                "Code",
                "Callout",
            };
            var blocks = editor.Blocks.Cast<TextBlockViewModel>().ToList();
            Assert.Equal(expected.Length, blocks.Count);

            for (var i = 0; i < blocks.Count; i++)
            {
                editor.SetCaret(new DocumentPosition(blocks[i].Path, 0));
                window.UpdateLayout();
                for (var j = 0; j < blocks.Count; j++)
                {
                    var line = Assert.IsType<RichTextLine>(surface.FindLine(blocks[j]));
                    Assert.Equal(j == i, line.ShowPlaceholder);
                    if (j == i)
                    {
                        Assert.Equal(expected[i], line.PlaceholderText);
                    }
                }
            }

            var headingBlock = blocks[1];
            editor.SetCaret(new DocumentPosition(headingBlock.Path, 0));
            window.UpdateLayout();
            var headingLine = Assert.IsType<RichTextLine>(surface.FindLine(headingBlock));
            Assert.Equal(expected[1], headingLine.PlaceholderText);
            Assert.Equal(24d, headingLine.FontSize);
            Assert.Equal(31.2d, headingLine.LineHeight, precision: 1);
            Assert.Equal(FontWeight.SemiBold, headingLine.FontWeight);

            var codeLine = Assert.IsType<RichTextLine>(surface.FindLine(blocks[6]));
            Assert.Contains("JetBrains Mono", codeLine.FontFamily.Name);
            Assert.Equal(13.6d, codeLine.FontSize);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PlaceholderAppearsOnNewBlocksAndAfterHeadingConversion()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, ""),
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "tail")),
            new NodePath(0),
            0);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Assert.True(editor.InsertBlockKind(BlockInsertKind.Heading1));
            window.UpdateLayout();

            var heading = Assert.IsType<HeadingBlockViewModel>(editor.Blocks[0]);
            Assert.Equal("Heading 1", Assert.IsType<RichTextLine>(surface.FindLine(heading)).PlaceholderText);
            Assert.True(surface.FindLine(heading)!.ShowPlaceholder);
            Assert.Equal(30d, surface.FindLine(heading)!.FontSize);

            Assert.True(editor.ConvertBlock(heading.Path, BlockTypes.Heading, 2));
            window.UpdateLayout();
            var converted = Assert.IsType<HeadingBlockViewModel>(editor.Blocks[0]);
            Assert.Equal(2, converted.Level);
            var convertedLine = Assert.IsType<RichTextLine>(surface.FindLine(converted));
            Assert.Equal("Heading 2", convertedLine.PlaceholderText);
            Assert.Equal(24d, convertedLine.FontSize);
            Assert.True(convertedLine.ShowPlaceholder);

            editor.SetCaret(new DocumentPosition(new NodePath(1), 4));
            Assert.True(editor.InsertNewline());
            window.UpdateLayout();
            var inserted = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            Assert.Equal(string.Empty, inserted.Content.Text);
            var insertedLine = Assert.IsType<RichTextLine>(surface.FindLine(inserted));
            Assert.True(insertedLine.ShowPlaceholder);
            Assert.Equal("Type '/' for commands", insertedLine.PlaceholderText);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
