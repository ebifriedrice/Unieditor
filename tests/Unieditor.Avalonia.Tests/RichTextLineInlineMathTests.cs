using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class RichTextLineInlineMathTests
{
    private static InlineRun Atom(string latex) => new("\uFFFC", InlineMath: latex);

    private static RichTextContent Content(params InlineRun[] runs) => new(runs);

    private static byte[] CapturePixels(Window window)
    {
        return CapturePixels(window, out _, out _);
    }

    private static byte[] CapturePixels(Window window, out int pixelWidth, out int pixelHeight)
    {
        window.UpdateLayout();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        try
        {
            int width = frame.PixelSize.Width;
            int height = frame.PixelSize.Height;
            Assert.True(width > 0);
            Assert.True(height > 0);
            pixelWidth = width;
            pixelHeight = height;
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

    private static int CountNonWhitePixels(byte[] pixels)
    {
        int count = 0;
        for (int i = 0; i + 3 < pixels.Length; i += 4)
        {
            if (pixels[i + 3] > 0 &&
                (pixels[i] < 250 || pixels[i + 1] < 250 || pixels[i + 2] < 250))
            {
                count++;
            }
        }

        return count;
    }

    private static Rect? FindInkBounds(byte[] pixels, int width, int height)
    {
        int minX = int.MaxValue;
        int minY = int.MaxValue;
        int maxX = -1;
        int maxY = -1;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = (y * width + x) * 4;
                if (pixels[i + 3] > 0 &&
                    (pixels[i] < 250 || pixels[i + 1] < 250 || pixels[i + 2] < 250))
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        return maxX < 0
            ? null
            : new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    private static int CountNonWhitePixelsInRegion(
        byte[] pixels,
        int width,
        int height,
        int x,
        int y,
        int regionWidth,
        int regionHeight)
    {
        int right = Math.Min(width, x + regionWidth);
        int bottom = Math.Min(height, y + regionHeight);
        int count = 0;
        for (int py = Math.Max(0, y); py < bottom; py++)
        {
            for (int px = Math.Max(0, x); px < right; px++)
            {
                int i = (py * width + px) * 4;
                if (pixels[i + 3] > 0 &&
                    (pixels[i] < 250 || pixels[i + 1] < 250 || pixels[i + 2] < 250))
                {
                    count++;
                }
            }
        }

        return count;
    }

    private sealed record GeometrySnapshot(
        int LogicalLength,
        int LineCount,
        Size DesiredSize,
        Size LineBounds,
        Rect[] Carets,
        Rect[] AtomSelectionRects,
        Rect AtomBounds,
        Rect SentenceBounds,
        int HitLeft,
        int HitRight,
        int PixelWidth,
        int PixelHeight);

    private static Rect? FindInkBoundsInRegion(
        byte[] pixels,
        int width,
        int height,
        int x,
        int y,
        int regionWidth,
        int regionHeight)
    {
        int right = Math.Min(width, x + regionWidth);
        int bottom = Math.Min(height, y + regionHeight);
        int minX = int.MaxValue;
        int minY = int.MaxValue;
        int maxX = -1;
        int maxY = -1;
        for (int py = Math.Max(0, y); py < bottom; py++)
        {
            for (int px = Math.Max(0, x); px < right; px++)
            {
                int i = (py * width + px) * 4;
                if (pixels[i + 3] > 0 &&
                    (pixels[i] < 250 || pixels[i + 1] < 250 || pixels[i + 2] < 250))
                {
                    if (px < minX) minX = px;
                    if (px > maxX) maxX = px;
                    if (py < minY) minY = py;
                    if (py > maxY) maxY = py;
                }
            }
        }

        return maxX < 0
            ? null
            : new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    [AvaloniaFact]
    public void InlineMathReservesMoreWidthThanPlainText()
    {
        var mathLine = RichTextLineTestSupport.CreateMeasured(
            Content(Atom("x^2")),
            width: 600,
            fontSize: 16);
        var plainLine = RichTextLineTestSupport.CreateMeasured(
            Content(new InlineRun("x")),
            width: 600,
            fontSize: 16);

        Assert.Equal(1, mathLine.LogicalLength);
        Assert.True(mathLine.HasLayout);
        Assert.Equal(1, mathLine.LineCount);
        Assert.True(mathLine.DesiredSize.Height > 0);
        Assert.True(mathLine.DesiredSize.Width > plainLine.DesiredSize.Width + 5, $"math={mathLine.DesiredSize.Width} plain={plainLine.DesiredSize.Width}");

        var before = mathLine.GetCaretRect(0);
        var after = mathLine.GetCaretRect(1);
        Assert.True(before.Height > 0);
        Assert.True(after.X > before.X);
    }

    [AvaloniaFact]
    public void TwoAtomsAndAtomsAtEdgesKeepLogicalGeometry()
    {
        var content = Content(
            new InlineRun("A "),
            Atom("x^2"),
            new InlineRun(" "),
            Atom("\\frac{1}{2}"),
            new InlineRun(" B"));
        var line = RichTextLineTestSupport.CreateMeasured(content, width: 600);
        Assert.Equal(7, line.LogicalLength);
        Assert.True(line.HasLayout);
        Assert.True(line.LineCount >= 1);

        double previousX = double.NegativeInfinity;
        for (int offset = 0; offset <= line.LogicalLength; offset++)
        {
            var caret = line.GetCaretRect(offset);
            Assert.True(caret.Height > 0, $"offset {offset}");
            Assert.True(caret.X >= previousX, $"offset {offset}: {caret.X} < {previousX}");
            previousX = caret.X;
        }

        Assert.True(line.GetRangeBounds(0, line.LogicalLength).Width > 0);

        var startAtom = RichTextLineTestSupport.CreateMeasured(
            Content(Atom("x^2"), new InlineRun(" tail")),
            width: 600);
        Assert.Equal(0, startAtom.GetOffsetFromPoint(new Point(-10, 5)));
        Assert.Equal(startAtom.LogicalLength, startAtom.GetOffsetFromPoint(new Point(10000, 5)));
        Assert.True(startAtom.GetCaretRect(1).X > startAtom.GetCaretRect(0).X);

        var endAtom = RichTextLineTestSupport.CreateMeasured(
            Content(new InlineRun("head "), Atom("x^2")),
            width: 600);
        Assert.Equal(0, endAtom.GetOffsetFromPoint(new Point(-10, 5)));
        Assert.Equal(endAtom.LogicalLength, endAtom.GetOffsetFromPoint(new Point(10000, 5)));
        Assert.True(endAtom.GetCaretRect(endAtom.LogicalLength).X > endAtom.GetCaretRect(5).X);
    }

    [AvaloniaFact]
    public void MalformedAndEmptyInlineMathBuildAndRenderWithoutExceptions()
    {
        foreach (var latex in new[] { "\\bad{", "\\frac{", string.Empty, "   " })
        {
            var line = new RichTextLine
            {
                Content = Content(Atom(latex)),
                FontSize = 16,
                Foreground = Brushes.Black,
                SelectionBrush = Brushes.LightBlue,
                SelectionStart = 0,
                SelectionEnd = 1,
                CaretBrush = Brushes.Black,
                HasCaret = true,
                CaretOffset = 1,
            };
            line.Measure(new Size(300, double.PositiveInfinity));
            line.Arrange(new Rect(0, 0, 300, line.DesiredSize.Height));

            Assert.True(line.HasLayout, $"latex '{latex}'");
            Assert.Equal(1, line.LogicalLength);
            Assert.True(line.DesiredSize.Width > 0, $"latex '{latex}' width={line.DesiredSize.Width} height={line.DesiredSize.Height}");
            Assert.True(line.DesiredSize.Height > 0, $"latex '{latex}'");
            Assert.True(line.GetCaretRect(0).Height > 0, $"latex '{latex}'");
            Assert.True(
                line.GetCaretRect(1).X >= line.GetCaretRect(0).X,
                $"latex '{latex}'");
            Assert.NotEmpty(line.GetSelectionRects(0, 1));

            var window = new Window
            {
                Width = 300,
                Height = 120,
                Background = Brushes.White,
                Content = line,
            };
            window.Show();
            try
            {
                var pixels = CapturePixels(window);
                Assert.True(pixels.Length > 0, $"latex '{latex}'");
            }
            finally
            {
                window.Close();
            }
        }
    }

    [AvaloniaFact]
    public void HitTestingInsideAtomPicksNearestLogicalBoundary()
    {
        var line = RichTextLineTestSupport.CreateMeasured(Content(Atom("x^2")), width: 400);
        var bounds = line.GetRangeBounds(0, 1);
        Assert.True(bounds.Width > 0);
        Assert.True(bounds.Height > 0);
        double y = bounds.Y + bounds.Height / 2d;

        Assert.Equal(0, line.GetOffsetFromPoint(new Point(bounds.X + bounds.Width * 0.25, y)));
        Assert.Equal(1, line.GetOffsetFromPoint(new Point(bounds.X + bounds.Width * 0.75, y)));

        var before = line.GetCaretRect(0);
        var after = line.GetCaretRect(1);
        Assert.Equal(before.X, bounds.X, precision: 1);
        Assert.Equal(after.X, bounds.Right, precision: 1);
        Assert.Equal(before, line.GetCaretRect(-10));
        Assert.Equal(after, line.GetCaretRect(10));
    }

    [AvaloniaFact]
    public void SelectionAndCaretMapAroundInlineMath()
    {
        var content = Content(new InlineRun("A "), Atom("x^2"), new InlineRun(" B"));
        var line = RichTextLineTestSupport.CreateMeasured(content, width: 500);
        Assert.Equal(5, line.LogicalLength);

        var textBefore = line.GetRangeBounds(0, 2);
        var atomOnly = line.GetSelectionRects(2, 1);
        Assert.NotEmpty(atomOnly);
        Assert.True(atomOnly[0].Width > 0);

        var includingAtom = line.GetRangeBounds(0, 3);
        Assert.True(includingAtom.Width > textBefore.Width + 5);

        var atomBounds = line.GetRangeBounds(2, 1);
        var afterAtom = line.GetRangeBounds(3, 2);
        Assert.True(afterAtom.X >= atomBounds.Right - 1);
        Assert.True(afterAtom.Width > 0);

        var whole = line.GetRangeBounds(0, line.LogicalLength);
        Assert.True(whole.Height > 0);
        Assert.True(whole.Width >= includingAtom.Width);
        Assert.Equal(line.GetCaretRect(2), line.GetRangeBounds(2, 0));
        Assert.Empty(line.GetSelectionRects(5, 5));
    }

    [AvaloniaFact]
    public void VerticalMoveAcrossWrappedLinesWithAtomStaysValid()
    {
        var content = Content(
            new InlineRun("one two three four five six seven eight nine "),
            Atom("x^2"),
            new InlineRun(" ten eleven twelve thirteen fourteen"));
        var line = RichTextLineTestSupport.CreateMeasured(content, width: 90);
        Assert.True(line.LineCount > 1, $"line count {line.LineCount}");
        int length = line.LogicalLength;

        double goalX = line.GetCaretX(0);
        int offset = 0;
        int guard = 0;
        while (true)
        {
            double preserved = goalX;
            bool moved = line.TryMoveVertically(offset, +1, ref goalX, out int next);
            Assert.Equal(preserved, goalX);
            if (!moved)
            {
                Assert.Equal(offset, next);
                break;
            }

            Assert.InRange(next, 0, length);
            Assert.True(line.GetCaretRect(next).Y > line.GetCaretRect(offset).Y);
            offset = next;
            Assert.True(++guard < 100);
        }

        Assert.True(offset > 0);
        int movedWithGoal = line.GetOffsetForVerticalMove(0, +1, out double resultX);
        Assert.InRange(movedWithGoal, 0, length);
        Assert.True(line.GetCaretRect(movedWithGoal).Y > line.GetCaretRect(0).Y);
        Assert.Equal(line.GetCaretX(movedWithGoal), resultX);

        while (true)
        {
            double preserved = goalX;
            bool moved = line.TryMoveVertically(offset, -1, ref goalX, out int next);
            Assert.Equal(preserved, goalX);
            if (!moved)
            {
                Assert.Equal(offset, next);
                break;
            }

            Assert.InRange(next, 0, length);
            Assert.True(line.GetCaretRect(next).Y < line.GetCaretRect(offset).Y);
            offset = next;
            Assert.True(++guard < 200);
        }

        Assert.Equal(0, offset);
    }

    [AvaloniaFact]
    public void RenderingInlineMathProducesPixelsDifferentFromPlainSpaces()
    {
        var window = new Window
        {
            Width = 240,
            Height = 120,
            Background = Brushes.White,
        };
        var line = new RichTextLine
        {
            Content = Content(Atom("x^2")),
            FontSize = 28,
            Foreground = Brushes.Black,
        };
        window.Content = line;
        window.Show();
        try
        {
            var mathPixels = CapturePixels(window);
            Assert.True(CountNonWhitePixels(mathPixels) > 0);

            line.Content = Content(new InlineRun(" "));
            var plainPixels = CapturePixels(window);
            Assert.False(mathPixels.AsSpan().SequenceEqual(plainPixels));
            Assert.Equal(0, CountNonWhitePixels(plainPixels));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void RenderingInlineMathAtFractionalRenderScalingMatchesUnitScaleInkBounds()
    {
        static (byte[] Pixels, int PixelWidth, int PixelHeight, Rect AtomBounds) Render(double scale)
        {
            var window = new Window
            {
                Width = 300,
                Height = 120,
                Background = Brushes.White,
            };
            var line = new RichTextLine
            {
                Content = Content(Atom("E = mc^2")),
                FontSize = 28,
                Foreground = Brushes.Black,
                TextWrapping = TextWrapping.NoWrap,
            };
            window.Content = line;
            window.Show();
            try
            {
                window.SetRenderScaling(scale);
                window.UpdateLayout();
                var pixels = CapturePixels(window, out int pixelWidth, out int pixelHeight);
                return (pixels, pixelWidth, pixelHeight, line.GetRangeBounds(0, 1));
            }
            finally
            {
                window.Close();
            }
        }

        var baseline = Render(1d);
        Assert.Equal(300, baseline.PixelWidth);
        Assert.Equal(120, baseline.PixelHeight);
        var baselineInk = FindInkBounds(baseline.Pixels, baseline.PixelWidth, baseline.PixelHeight);
        Assert.NotNull(baselineInk);
        int baselineCount = CountNonWhitePixels(baseline.Pixels);
        Assert.True(baselineCount > 200, $"baseline ink count {baselineCount}");

        foreach (double scale in new[] { 2d, 2.625 })
        {
            var scaled = Render(scale);
            Assert.InRange(
                scaled.PixelWidth,
                (int)Math.Round(300d * scale) - 1,
                (int)Math.Round(300d * scale) + 1);
            Assert.InRange(
                scaled.PixelHeight,
                (int)Math.Round(120d * scale) - 1,
                (int)Math.Round(120d * scale) + 1);
            Assert.Equal(baseline.AtomBounds.Width, scaled.AtomBounds.Width, precision: 3);
            Assert.Equal(baseline.AtomBounds.Height, scaled.AtomBounds.Height, precision: 3);

            var scaledInk = FindInkBounds(scaled.Pixels, scaled.PixelWidth, scaled.PixelHeight);
            Assert.NotNull(scaledInk);
            var ink = scaledInk!.Value;
            double tolerance = 2d * scale;
            Assert.InRange(ink.X, baselineInk!.Value.X * scale - tolerance, baselineInk.Value.X * scale + tolerance);
            Assert.InRange(ink.Y, baselineInk.Value.Y * scale - tolerance, baselineInk.Value.Y * scale + tolerance);
            Assert.InRange(ink.Right, baselineInk.Value.Right * scale - tolerance, baselineInk.Value.Right * scale + tolerance);
            Assert.InRange(ink.Bottom, baselineInk.Value.Bottom * scale - tolerance, baselineInk.Value.Bottom * scale + tolerance);

            int scaledCount = CountNonWhitePixels(scaled.Pixels);
            double normalizedCount = scaledCount / (scale * scale);
            Assert.InRange(normalizedCount, baselineCount * 0.5, baselineCount * 1.5);
        }
    }

    [AvaloniaFact]
    public void RenderingInlineMathAtFractionalRenderScalingFillsAtomRegionUnlikePlainSpace()
    {
        using var cache = new InlineMathCache();
        var typeface = new Typeface(
            FontFamily.Default,
            FontStyle.Normal,
            FontWeight.Normal,
            FontStretch.Normal);
        var metrics = cache.GetMetrics(
            "E = mc^2",
            20d,
            InlineMathCache.PackColor(Colors.Black),
            typeface);
        Assert.False(metrics.IsFallback);
        Assert.True(metrics.Width > 0d);
        Assert.True(metrics.Height > 0d);

        const double scale = 2.625;
        var window = new Window
        {
            Width = 320,
            Height = 120,
            Background = Brushes.White,
        };
        var line = new RichTextLine
        {
            Content = Content(Atom("E = mc^2")),
            FontSize = 20,
            Foreground = Brushes.Black,
            TextWrapping = TextWrapping.NoWrap,
        };
        window.Content = line;
        window.Show();
        try
        {
            window.SetRenderScaling(scale);
            window.UpdateLayout();
            var mathPixels = CapturePixels(window, out int mathWidth, out int mathHeight);
            var atomBounds = line.GetRangeBounds(0, 1);
            Assert.True(atomBounds.Width > 0d);
            Assert.True(atomBounds.Height > 0d);
            var origin = line.TranslatePoint(atomBounds.TopLeft, window);
            Assert.True(origin.HasValue);

            int regionLeft = (int)Math.Floor(origin.Value.X * scale);
            int regionTop = (int)Math.Floor(origin.Value.Y * scale);
            int regionRight = (int)Math.Ceiling((origin.Value.X + atomBounds.Width) * scale);
            int regionBottom = (int)Math.Ceiling((origin.Value.Y + atomBounds.Height) * scale);
            regionLeft = Math.Clamp(regionLeft, 0, mathWidth - 1);
            regionTop = Math.Clamp(regionTop, 0, mathHeight - 1);
            regionRight = Math.Clamp(regionRight, regionLeft + 1, mathWidth);
            regionBottom = Math.Clamp(regionBottom, regionTop + 1, mathHeight);
            int regionWidth = regionRight - regionLeft;
            int regionHeight = regionBottom - regionTop;

            int mathInkCount = CountNonWhitePixelsInRegion(
                mathPixels,
                mathWidth,
                mathHeight,
                regionLeft,
                regionTop,
                regionWidth,
                regionHeight);
            Assert.True(mathInkCount > 150, $"math ink pixels in atom region: {mathInkCount}");

            var ink = FindInkBoundsInRegion(
                mathPixels,
                mathWidth,
                mathHeight,
                regionLeft,
                regionTop,
                regionWidth,
                regionHeight);
            Assert.NotNull(ink);
            Assert.True(
                ink!.Value.Width > regionWidth * 0.7,
                $"ink width {ink.Value.Width} of atom region width {regionWidth}");
            Assert.True(
                ink.Value.Height > regionHeight * 0.5,
                $"ink height {ink.Value.Height} of atom region height {regionHeight}");
            Assert.True(
                ink.Value.X < regionLeft + regionWidth * 0.15,
                $"ink left {ink.Value.X} in atom region starting at {regionLeft}");
            Assert.True(
                ink.Value.Right > regionLeft + regionWidth * 0.85,
                $"ink right {ink.Value.Right} in atom region ending at {regionRight}");

            line.Content = Content(new InlineRun(" "));
            var plainPixels = CapturePixels(window, out int plainWidth, out int plainHeight);
            Assert.Equal(mathWidth, plainWidth);
            Assert.Equal(mathHeight, plainHeight);
            Assert.False(mathPixels.AsSpan().SequenceEqual(plainPixels));
            Assert.Equal(
                0,
                CountNonWhitePixelsInRegion(
                    plainPixels,
                    plainWidth,
                    plainHeight,
                    regionLeft,
                    regionTop,
                    regionWidth,
                    regionHeight));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void InlineMathGeometryStaysStableAcrossRenderScaling()
    {
        const string prefix = "Inline math like ";
        int atomIndex = prefix.Length;
        var content = Content(
            new InlineRun(prefix),
            Atom("E = mc^2"),
            new InlineRun(" renders in a sentence"));

        GeometrySnapshot Capture(double scale)
        {
            var window = new Window
            {
                Width = 480,
                Height = 160,
                Background = Brushes.White,
            };
            var line = new RichTextLine
            {
                Content = content,
                FontSize = 20,
                Foreground = Brushes.Black,
                TextWrapping = TextWrapping.NoWrap,
                SelectionBrush = Brushes.LightBlue,
                SelectionStart = atomIndex,
                SelectionEnd = atomIndex + 1,
            };
            window.Content = line;
            window.Show();
            try
            {
                window.SetRenderScaling(scale);
                window.UpdateLayout();
                var pixels = CapturePixels(window, out int pixelWidth, out int pixelHeight);
                Assert.True(pixels.Length > 0);
                var carets = new Rect[line.LogicalLength + 1];
                for (int offset = 0; offset <= line.LogicalLength; offset++)
                {
                    carets[offset] = line.GetCaretRect(offset);
                }

                var atomSelections = line.GetSelectionRects(atomIndex, 1).ToArray();
                var atomBounds = line.GetRangeBounds(atomIndex, 1);
                double sampleY = atomBounds.Y + atomBounds.Height / 2d;
                int hitLeft = line.GetOffsetFromPoint(new Point(atomBounds.X + atomBounds.Width * 0.25, sampleY));
                int hitRight = line.GetOffsetFromPoint(new Point(atomBounds.X + atomBounds.Width * 0.75, sampleY));
                return new GeometrySnapshot(
                    line.LogicalLength,
                    line.LineCount,
                    line.DesiredSize,
                    line.Bounds.Size,
                    carets,
                    atomSelections,
                    atomBounds,
                    line.GetRangeBounds(0, line.LogicalLength),
                    hitLeft,
                    hitRight,
                    pixelWidth,
                    pixelHeight);
            }
            finally
            {
                window.Close();
            }
        }

        static void AssertRectClose(Rect expected, Rect actual, string context)
        {
            Assert.True(
                Math.Abs(expected.X - actual.X) < 0.01 &&
                Math.Abs(expected.Y - actual.Y) < 0.01 &&
                Math.Abs(expected.Width - actual.Width) < 0.01 &&
                Math.Abs(expected.Height - actual.Height) < 0.01,
                $"{context}: expected {expected}, actual {actual}");
        }

        var baseline = Capture(1d);
        Assert.Equal(40, baseline.LogicalLength);
        Assert.Equal(1, baseline.LineCount);
        Assert.True(baseline.Carets.Length == baseline.LogicalLength + 1);
        Assert.NotEmpty(baseline.AtomSelectionRects);
        Assert.Equal(atomIndex, baseline.HitLeft);
        Assert.Equal(atomIndex + 1, baseline.HitRight);
        Assert.Equal(480, baseline.PixelWidth);
        Assert.Equal(160, baseline.PixelHeight);

        foreach (double scale in new[] { 2d, 2.625 })
        {
            var scaled = Capture(scale);
            Assert.InRange(
                scaled.PixelWidth,
                (int)Math.Round(480d * scale) - 1,
                (int)Math.Round(480d * scale) + 1);
            Assert.InRange(
                scaled.PixelHeight,
                (int)Math.Round(160d * scale) - 1,
                (int)Math.Round(160d * scale) + 1);
            Assert.Equal(baseline.LogicalLength, scaled.LogicalLength);
            Assert.Equal(baseline.LineCount, scaled.LineCount);
            Assert.Equal(baseline.DesiredSize.Width, scaled.DesiredSize.Width, precision: 3);
            // Font line-height reporting can shift by a fraction of a DIP when headless
            // scaling changes, but the shaped content geometry below must stay pinned.
            Assert.InRange(
                scaled.DesiredSize.Height,
                baseline.DesiredSize.Height - 1d,
                baseline.DesiredSize.Height + 1d);
            Assert.Equal(baseline.LineBounds, scaled.LineBounds);
            Assert.Equal(baseline.Carets.Length, scaled.Carets.Length);
            for (int i = 0; i < baseline.Carets.Length; i++)
            {
                AssertRectClose(baseline.Carets[i], scaled.Carets[i], $"caret {i} at scale {scale}");
            }

            Assert.Equal(baseline.AtomSelectionRects.Length, scaled.AtomSelectionRects.Length);
            for (int i = 0; i < baseline.AtomSelectionRects.Length; i++)
            {
                AssertRectClose(
                    baseline.AtomSelectionRects[i],
                    scaled.AtomSelectionRects[i],
                    $"atom selection {i} at scale {scale}");
            }

            AssertRectClose(baseline.AtomBounds, scaled.AtomBounds, $"atom bounds at scale {scale}");
            AssertRectClose(baseline.SentenceBounds, scaled.SentenceBounds, $"sentence bounds at scale {scale}");
            Assert.Equal(atomIndex, scaled.HitLeft);
            Assert.Equal(atomIndex + 1, scaled.HitRight);
        }
    }

    [AvaloniaFact]
    public void MalformedInlineMathFallbackRendersAtFractionalRenderScaling()
    {
        using var cache = new InlineMathCache();
        var typeface = new Typeface(
            FontFamily.Default,
            FontStyle.Normal,
            FontWeight.Normal,
            FontStretch.Normal);
        const double scale = 2.625;
        foreach (var latex in new[] { "\\bad{", string.Empty, "   " })
        {
            var metrics = cache.GetMetrics(
                latex,
                20d,
                InlineMathCache.PackColor(Colors.Black),
                typeface);
            Assert.True(metrics.IsFallback, $"latex '{latex}'");
            Assert.True(metrics.Width > 0d, $"latex '{latex}'");
            Assert.True(metrics.Height > 0d, $"latex '{latex}'");

            var window = new Window
            {
                Width = 320,
                Height = 120,
                Background = Brushes.White,
            };
            var line = new RichTextLine
            {
                Content = Content(Atom(latex)),
                FontSize = 20,
                Foreground = Brushes.Black,
                TextWrapping = TextWrapping.NoWrap,
            };
            window.Content = line;
            window.Show();
            try
            {
                window.SetRenderScaling(scale);
                window.UpdateLayout();
                var pixels = CapturePixels(window, out int pixelWidth, out int pixelHeight);
                Assert.InRange(
                    pixelWidth,
                    (int)Math.Round(320d * scale) - 1,
                    (int)Math.Round(320d * scale) + 1);
                Assert.InRange(
                    pixelHeight,
                    (int)Math.Round(120d * scale) - 1,
                    (int)Math.Round(120d * scale) + 1);
                var ink = FindInkBounds(pixels, pixelWidth, pixelHeight);
                Assert.NotNull(ink);
                Assert.True(
                    CountNonWhitePixels(pixels) > 20,
                    $"fallback ink for latex '{latex}'");
            }
            finally
            {
                window.Close();
            }
        }
    }
}
