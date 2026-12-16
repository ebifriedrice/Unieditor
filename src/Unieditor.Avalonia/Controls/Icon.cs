using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Lightweight semantic icon surface. <see cref="IconKey"/> accepts the same normalized
/// keys used by menu catalogs ("plus", "heading1", "drag-handle") and resolves either a
/// vector geometry from the icon resource dictionary or a resource-driven glyph fallback.
/// The control renders with the inherited <see cref="Foreground"/> brush, scales crisply to
/// <see cref="Size"/>, and re-resolves whenever resources or the key change so consumers can
/// override individual icons at runtime without touching views.
/// </summary>
public class Icon : Control
{
    /// <summary>Prefix for geometry resources, e.g. "plus" -> UnieditorIconPlus.</summary>
    public const string GeometryResourcePrefix = "UnieditorIcon";

    /// <summary>Prefix for glyph fallback string resources, e.g. "bold" -> UnieditorIconGlyphBold.</summary>
    public const string GlyphResourcePrefix = "UnieditorIconGlyph";

    /// <summary>Legacy short prefix accepted during resource lookup for compatibility.</summary>
    internal const string ShortGeometryResourcePrefix = "UnedIcon";

    /// <summary>Legacy short glyph prefix accepted during resource lookup for compatibility.</summary>
    internal const string ShortGlyphResourcePrefix = "UnedIconGlyph";

    /// <summary>Design box all vector geometries are authored in.</summary>
    public const double ViewBoxSize = 24d;

    /// <summary>Stroke thickness in view-box units; scaled together with the geometry.</summary>
    public const double StrokeThickness = 2d;

    public static readonly StyledProperty<string?> IconKeyProperty =
        AvaloniaProperty.Register<Icon, string?>(nameof(IconKey));

    public static readonly StyledProperty<double> SizeProperty =
        AvaloniaProperty.Register<Icon, double>(nameof(Size), 18d);

    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TemplatedControl.ForegroundProperty.AddOwner<Icon>();

    private Geometry? _resolvedGeometry;
    private string? _resolvedGlyph;
    private string? _normalizedKey;

    public Icon()
    {
        AttachedToVisualTree += (_, _) => RefreshResolution();
        ResourcesChanged += (_, _) =>
        {
            RefreshResolution();
            InvalidateVisual();
        };
        DataContextChanged += (_, _) => RefreshResolution();
    }

    public string? IconKey
    {
        get => GetValue(IconKeyProperty);
        set => SetValue(IconKeyProperty, value);
    }

    /// <summary>Preferred square icon size in device-independent pixels. Default 18.</summary>
    public double Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>The vector geometry resolved for the current key, if any.</summary>
    public Geometry? ResolvedGeometry => _resolvedGeometry;

    /// <summary>The glyph fallback resolved for the current key, if any.</summary>
    public string? ResolvedGlyph => _resolvedGlyph;

    /// <summary>Normalized PascalCase key used for resource lookup.</summary>
    public string? NormalizedIconKey => _normalizedKey;

    /// <summary>
    /// Converts any semantic key spelling into the PascalCase suffix used by icon resource
    /// keys: "drag-handle", "drag_handle", and "DragHandle" all become "DragHandle".
    /// </summary>
    public static string? NormalizeKey(string? iconKey)
    {
        if (string.IsNullOrWhiteSpace(iconKey))
        {
            return null;
        }

        var builder = new StringBuilder(iconKey.Length);
        var capitalizeNext = true;
        foreach (var character in iconKey.Trim())
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(capitalizeNext ? char.ToUpperInvariant(character) : character);
                capitalizeNext = false;
            }
            else
            {
                capitalizeNext = true;
            }
        }

        return builder.Length == 0 ? null : builder.ToString();
    }

    public static string GeometryResourceKey(string iconKey)
    {
        var normalized = NormalizeKey(iconKey)
            ?? throw new ArgumentException("Icon key must contain at least one letter or digit.", nameof(iconKey));
        return GeometryResourcePrefix + normalized;
    }

    public static string GlyphResourceKey(string iconKey)
    {
        var normalized = NormalizeKey(iconKey)
            ?? throw new ArgumentException("Icon key must contain at least one letter or digit.", nameof(iconKey));
        return GlyphResourcePrefix + normalized;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsNaN(Width) ? SanitizeSize(Size) : Math.Max(0d, Width);
        var height = double.IsNaN(Height) ? SanitizeSize(Size) : Math.Max(0d, Height);
        return new Size(width, height);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var bounds = new Rect(Bounds.Size);
        if (bounds.Width <= 0d || bounds.Height <= 0d)
        {
            return;
        }

        var brush = Foreground;
        if (brush is null)
        {
            return;
        }

        var boxWidth = double.IsNaN(Width) ? SanitizeSize(Size) : Math.Max(0d, Width);
        var boxHeight = double.IsNaN(Height) ? SanitizeSize(Size) : Math.Max(0d, Height);
        var renderWidth = Math.Min(boxWidth, bounds.Width);
        var renderHeight = Math.Min(boxHeight, bounds.Height);
        if (renderWidth <= 0d || renderHeight <= 0d)
        {
            return;
        }

        var offsetX = (bounds.Width - renderWidth) / 2d;
        var offsetY = (bounds.Height - renderHeight) / 2d;

        if (_resolvedGeometry is { } geometry)
        {
            DrawGeometry(context, geometry, brush, new Rect(offsetX, offsetY, renderWidth, renderHeight));
        }
        else if (!string.IsNullOrEmpty(_resolvedGlyph))
        {
            DrawGlyph(context, _resolvedGlyph, brush, new Rect(offsetX, offsetY, renderWidth, renderHeight));
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IconKeyProperty)
        {
            RefreshResolution();
            InvalidateMeasure();
            InvalidateVisual();
        }
        else if (change.Property == SizeProperty)
        {
            InvalidateMeasure();
            InvalidateVisual();
        }
        else if (change.Property == ForegroundProperty)
        {
            InvalidateVisual();
        }
    }

    private void RefreshResolution()
    {
        var normalized = NormalizeKey(IconKey);
        Geometry? geometry = null;
        string? glyph = null;

        if (normalized is not null)
        {
            if (TryFindIconResource(ShortGeometryResourcePrefix + normalized, out var geometryResource) ||
                TryFindIconResource(GeometryResourcePrefix + normalized, out geometryResource))
            {
                geometry = geometryResource as Geometry;
            }

            if (geometry is null &&
                (TryFindIconResource(ShortGlyphResourcePrefix + normalized, out var glyphResource) ||
                 TryFindIconResource(GlyphResourcePrefix + normalized, out glyphResource)))
            {
                if (glyphResource is string text && !string.IsNullOrWhiteSpace(text))
                {
                    glyph = text;
                }
            }
        }

        if (ReferenceEquals(_resolvedGeometry, geometry) &&
            string.Equals(_resolvedGlyph, glyph, StringComparison.Ordinal) &&
            string.Equals(_normalizedKey, normalized, StringComparison.Ordinal))
        {
            return;
        }

        _resolvedGeometry = geometry;
        _resolvedGlyph = glyph;
        _normalizedKey = normalized;
        InvalidateMeasure();
        InvalidateVisual();
    }

    private bool TryFindIconResource(string key, out object? value)
    {
        if (this.TryFindResource(key, out value) && value is not null)
        {
            return true;
        }

        value = null;
        return false;
    }

    private void DrawGeometry(DrawingContext context, Geometry geometry, IBrush brush, Rect box)
    {
        var scale = Math.Min(box.Width, box.Height) / ViewBoxSize;
        if (scale <= 0d)
        {
            return;
        }

        var offsetX = box.X + (box.Width - ViewBoxSize * scale) / 2d;
        var offsetY = box.Y + (box.Height - ViewBoxSize * scale) / 2d;
        var pen = new Pen(
            brush,
            StrokeThickness,
            lineCap: PenLineCap.Round,
            lineJoin: PenLineJoin.Round);
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(offsetX, offsetY)))
        {
            context.DrawGeometry(null, pen, geometry);
        }
    }

    private void DrawGlyph(DrawingContext context, string glyph, IBrush brush, Rect box)
    {
        var family = ResolveGlyphFontFamily();
        var fontSize = Math.Max(1d, box.Height * 0.75d);
        var typeface = new Typeface(family, FontStyle.Normal, FontWeight.SemiBold);
        var probe = new FormattedText(
            glyph,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            typeface,
            fontSize,
            brush);

        var widthLimit = box.Width * 0.92d;
        if (probe.Width > widthLimit && probe.Width > 0d)
        {
            fontSize *= widthLimit / probe.Width;
            probe = new FormattedText(
                glyph,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                typeface,
                fontSize,
                brush);
        }

        var x = box.X + (box.Width - probe.Width) / 2d;
        var y = box.Y + (box.Height - probe.Height) / 2d;
        context.DrawText(probe, new Point(x, y));
    }

    private FontFamily ResolveGlyphFontFamily()
    {
        if (this.TryFindResource("UnieditorFontFamily", out var resource) &&
            resource is FontFamily family)
        {
            return family;
        }

        return FontFamily.Default;
    }

    private static double SanitizeSize(double size)
    {
        return double.IsFinite(size) ? Math.Max(0d, size) : 0d;
    }
}
