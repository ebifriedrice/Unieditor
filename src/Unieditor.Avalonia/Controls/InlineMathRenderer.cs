using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using CSharpMath;
using CSharpMath.Atom;
using CSharpMath.Avalonia;
using CSharpMath.Rendering.FrontEnd;
using MathLineStyle = CSharpMath.Atom.LineStyle;
using MathPaintStyle = CSharpMath.Rendering.FrontEnd.PaintStyle;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Cache key for one inline math style. The LaTeX source is always the raw source string,
/// since CSharpMath normalizes parsed input and reading it back cannot reproduce it.
/// </summary>
internal readonly record struct InlineMathKey(
    string Latex,
    double FontSize,
    uint ColorArgb,
    string TypefaceKey);

/// <summary>
/// Measured inline math box relative to the text baseline. <see cref="Ascent"/> is the
/// distance from the top of the box down to the baseline and <see cref="Height"/> includes
/// both ascent and descent. Fallback metrics describe a colored source placeholder.
/// </summary>
internal readonly record struct InlineMathMetrics(
    bool IsFallback,
    double Width,
    double Height,
    double Ascent);

/// <summary>
/// Measures inline math with CSharpMath's <see cref="MathPainter"/> and caches rendered
/// <see cref="RenderTargetBitmap"/> images keyed by LaTeX, size, color, typeface and render
/// scale. Invalid or empty LaTeX falls back to a colored source placeholder instead of
/// propagating a parse error into layout or rendering. The cache is owned by a single
/// <see cref="RichTextLine"/> and cleared when its styling or content properties change.
/// </summary>
internal sealed class InlineMathCache : IDisposable
{
    private const int MaxMetricEntries = 128;
    private const int MaxImageEntries = 64;
    private const int MaxPainterEntries = 64;

    private readonly Dictionary<InlineMathKey, InlineMathMetrics> _metrics = new();
    private readonly Queue<InlineMathKey> _metricOrder = new();
    private readonly Dictionary<InlineMathImageKey, RenderTargetBitmap> _images = new();
    private readonly Queue<InlineMathImageKey> _imageOrder = new();
    private readonly Dictionary<InlineMathKey, MathPainter> _painters = new();
    private readonly Queue<InlineMathKey> _painterOrder = new();

    private readonly record struct InlineMathImageKey(InlineMathKey Math, double Scale);

    public InlineMathMetrics GetMetrics(
        string latex,
        double fontSize,
        uint colorArgb,
        Typeface typeface)
    {
        var key = new InlineMathKey(latex, fontSize, colorArgb, GetTypefaceKey(typeface));
        if (_metrics.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var metrics = MeasureCore(latex, fontSize, colorArgb, typeface);
        if (_metrics.Count >= MaxMetricEntries)
        {
            EvictMetric();
        }

        _metrics[key] = metrics;
        _metricOrder.Enqueue(key);
        return metrics;
    }

    public RenderTargetBitmap? GetImage(
        InlineMathKey key,
        InlineMathMetrics metrics,
        Typeface typeface,
        double scale)
    {
        double safeScale = NormalizeScale(scale);
        var imageKey = new InlineMathImageKey(key, safeScale);
        if (_images.TryGetValue(imageKey, out var cached))
        {
            return cached;
        }

        RenderTargetBitmap? bitmap;
        try
        {
            bitmap = RenderImage(key, metrics, typeface, safeScale);
        }
        catch
        {
            // A rendering backend failure should never tear down the editor frame.
            return null;
        }

        if (bitmap is null)
        {
            return null;
        }

        if (_images.Count >= MaxImageEntries)
        {
            EvictImage();
        }

        _images[imageKey] = bitmap;
        _imageOrder.Enqueue(imageKey);
        return bitmap;
    }

    public void ClearImages()
    {
        foreach (var bitmap in _images.Values)
        {
            bitmap.Dispose();
        }

        _images.Clear();
        _imageOrder.Clear();
    }

    public void Draw(
        DrawingContext context,
        InlineMathKey key,
        InlineMathMetrics metrics,
        Typeface typeface,
        Rect bounds)
    {
        if (!double.IsFinite(bounds.X) || !double.IsFinite(bounds.Y) ||
            !double.IsFinite(bounds.Width) || !double.IsFinite(bounds.Height) ||
            bounds.Width <= 0d || bounds.Height <= 0d)
        {
            return;
        }

        try
        {
            using (context.PushClip(bounds))
            using (context.PushTransform(Matrix.CreateTranslation(bounds.X, bounds.Y)))
            {
                if (metrics.IsFallback)
                {
                    DrawFallback(context, key, typeface);
                    return;
                }

                var painter = GetPainter(key);
                if (painter is null)
                {
                    return;
                }

                var canvas = new AvaloniaCanvas(context, bounds.Size);
                painter.Draw(canvas, 0f, (float)metrics.Ascent);
            }
        }
        catch
        {
            // A rendering backend failure should never tear down the editor frame.
        }
    }

    public void Clear()
    {
        ClearImages();
        _painters.Clear();
        _painterOrder.Clear();
        _metrics.Clear();
        _metricOrder.Clear();
    }

    public void Dispose()
    {
        Clear();
    }

    public static string GetTypefaceKey(Typeface typeface)
    {
        return typeface.FontFamily.Name + "|" + typeface.Style + "|" + typeface.Weight;
    }

    public static uint PackColor(Color color)
    {
        return ((uint)color.A << 24)
            | ((uint)color.R << 16)
            | ((uint)color.G << 8)
            | color.B;
    }

    private static Color UnpackColor(uint value)
    {
        return Color.FromArgb(
            (byte)(value >> 24),
            (byte)(value >> 16),
            (byte)(value >> 8),
            (byte)value);
    }

    private static double NormalizeScale(double scale)
    {
        return double.IsFinite(scale) && scale > 0d ? scale : 1d;
    }

    private static InlineMathMetrics MeasureCore(
        string latex,
        double fontSize,
        uint colorArgb,
        Typeface typeface)
    {
        double safeSize = double.IsFinite(fontSize) && fontSize > 0d ? fontSize : 16d;
        if (string.IsNullOrWhiteSpace(latex))
        {
            return MeasureFallback(latex, safeSize, typeface);
        }

        try
        {
            var painter = CreatePainter(latex, safeSize, UnpackColor(colorArgb));
            if (!string.IsNullOrEmpty(painter.ErrorMessage))
            {
                return MeasureFallback(latex, safeSize, typeface);
            }

            var measured = painter.Measure((float)safeSize);
            if (!float.IsFinite(measured.Width)
                || !float.IsFinite(measured.Height)
                || !float.IsFinite(measured.Y)
                || measured.Width <= 0f
                || measured.Height <= 0f)
            {
                return MeasureFallback(latex, safeSize, typeface);
            }

            double ascent = Math.Max(0d, -measured.Y);
            double descent = Math.Max(0d, measured.Y + measured.Height);
            double height = Math.Max(measured.Height, ascent + descent);
            if (!double.IsFinite(height) || height <= 0d)
            {
                height = safeSize;
            }

            return new InlineMathMetrics(
                IsFallback: false,
                Width: Math.Max(0d, measured.Width),
                Height: height,
                Ascent: Math.Min(ascent, height));
        }
        catch
        {
            return MeasureFallback(latex, safeSize, typeface);
        }
    }

    private static InlineMathMetrics MeasureFallback(string latex, double fontSize, Typeface typeface)
    {
        double safeSize = double.IsFinite(fontSize) && fontSize > 0d ? fontSize : 16d;
        try
        {
            string source = "$" + latex + "$";
            var formatted = CreateFormattedText(source, safeSize, typeface, Brushes.Black);
            double width = formatted.WidthIncludingTrailingWhitespace;
            if (!double.IsFinite(width) || width <= 0d)
            {
                width = formatted.Width;
            }

            if (!double.IsFinite(width) || width <= 0d)
            {
                width = Math.Max(1d, safeSize * 0.5d);
            }

            double height = formatted.Height;
            if (!double.IsFinite(height) || height <= 0d)
            {
                height = Math.Max(1d, safeSize * 1.2d);
            }

            double ascent = formatted.Baseline;
            if (!double.IsFinite(ascent) || ascent <= 0d || ascent > height * 1.5d)
            {
                ascent = height * 0.8d;
            }

            return new InlineMathMetrics(true, width, height, ascent);
        }
        catch
        {
            double height = Math.Max(1d, safeSize * 1.2d);
            return new InlineMathMetrics(
                true,
                Math.Max(1d, safeSize * 0.5d),
                height,
                height * 0.8d);
        }
    }

    private static FormattedText CreateFormattedText(
        string source,
        double fontSize,
        Typeface typeface,
        IBrush foreground)
    {
        return new FormattedText(
            source,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            typeface,
            Math.Max(1d, fontSize),
            foreground);
    }

    private static MathPainter CreatePainter(string latex, double fontSize, Color color)
    {
        var painter = new MathPainter
        {
            FontSize = (float)fontSize,
            LineStyle = MathLineStyle.Text,
            PaintStyle = MathPaintStyle.Fill,
            TextColor = color,
            ErrorColor = color,
            DisplayErrorInline = true,
            ErrorFontSize = (float)fontSize,
            Magnification = 1f,
        };
        painter.LaTeX = latex;
        return painter;
    }

    private static void DrawFallback(DrawingContext context, InlineMathKey key, Typeface typeface)
    {
        var formatted = CreateFormattedText(
            "$" + key.Latex + "$",
            key.FontSize,
            typeface,
            new ImmutableSolidColorBrush(UnpackColor(key.ColorArgb)));
        context.DrawText(formatted, default);
    }

    private MathPainter? GetPainter(InlineMathKey key)
    {
        if (_painters.TryGetValue(key, out var cached))
        {
            return cached;
        }

        MathPainter painter;
        try
        {
            painter = CreatePainter(key.Latex, key.FontSize, UnpackColor(key.ColorArgb));
        }
        catch
        {
            return null;
        }

        if (!string.IsNullOrEmpty(painter.ErrorMessage))
        {
            return null;
        }

        if (_painters.Count >= MaxPainterEntries)
        {
            EvictPainter();
        }

        _painters[key] = painter;
        _painterOrder.Enqueue(key);
        return painter;
    }

    private static RenderTargetBitmap? RenderImage(
        InlineMathKey key,
        InlineMathMetrics metrics,
        Typeface typeface,
        double scale)
    {
        double width = metrics.Width;
        double height = metrics.Height;
        if (!double.IsFinite(width) || width < 0d)
        {
            width = 0d;
        }

        if (!double.IsFinite(height) || height < 0d)
        {
            height = 0d;
        }

        int pixelWidth = Math.Max(1, (int)Math.Ceiling(width * scale));
        int pixelHeight = Math.Max(1, (int)Math.Ceiling(height * scale));
        var bitmap = new RenderTargetBitmap(
            new PixelSize(pixelWidth, pixelHeight),
            new Vector(96d * scale, 96d * scale));
        try
        {
            using (var context = bitmap.CreateDrawingContext())
            {
                var color = UnpackColor(key.ColorArgb);
                if (metrics.IsFallback)
                {
                    var formatted = CreateFormattedText(
                        "$" + key.Latex + "$",
                        key.FontSize,
                        typeface,
                        new ImmutableSolidColorBrush(color));
                    context.DrawText(formatted, default);
                }
                else
                {
                    var painter = CreatePainter(key.Latex, key.FontSize, color);
                    var canvas = new AvaloniaCanvas(
                        context,
                        new Size(pixelWidth / scale, pixelHeight / scale));
                    painter.Draw(canvas, 0f, (float)metrics.Ascent);
                }
            }

            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private void EvictMetric()
    {
        while (_metricOrder.Count > 0)
        {
            var oldest = _metricOrder.Dequeue();
            if (_metrics.Remove(oldest))
            {
                return;
            }
        }
    }

    private void EvictImage()
    {
        while (_imageOrder.Count > 0)
        {
            var oldest = _imageOrder.Dequeue();
            if (_images.Remove(oldest, out var bitmap))
            {
                bitmap.Dispose();
                return;
            }
        }
    }

    private void EvictPainter()
    {
        while (_painterOrder.Count > 0)
        {
            var oldest = _painterOrder.Dequeue();
            if (_painters.Remove(oldest))
            {
                return;
            }
        }
    }
}
