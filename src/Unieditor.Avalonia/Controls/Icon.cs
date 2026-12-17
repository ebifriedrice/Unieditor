using System.Collections.Frozen;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Lightweight semantic icon surface. <see cref="IconKey"/> accepts the same normalized
/// keys used by menu catalogs ("plus", "heading1", "drag-handle") and resolves them through
/// one central mapping onto official Lucide 24px outline geometry resources
/// (lucide-icons/lucide, ISC; see THIRD-PARTY-NOTICES.md). The control renders with the
/// inherited <see cref="Foreground"/> brush, scales the 24-unit view box and its 2-unit
/// round stroke crisply to <see cref="Size"/>, and re-resolves whenever resources or the key
/// change so consumers can override individual icons at runtime without touching views.
/// </summary>
public class Icon : Control
{
    /// <summary>Prefix for geometry resources, e.g. "plus" -> UneditorIconPlus.</summary>
    public const string GeometryResourcePrefix = "UnieditorIcon";

    /// <summary>Legacy short prefix accepted during resource lookup for compatibility.</summary>
    internal const string ShortGeometryResourcePrefix = "UnedIcon";

    /// <summary>Design box all Lucide outline geometries are authored in.</summary>
    public const double ViewBoxSize = 24d;

    /// <summary>Lucide 24px outline stroke thickness in view-box units.</summary>
    public const double StrokeThickness = 2d;

    public static readonly StyledProperty<string?> IconKeyProperty =
        AvaloniaProperty.Register<Icon, string?>(nameof(IconKey));

    public static readonly StyledProperty<double> SizeProperty =
        AvaloniaProperty.Register<Icon, double>(nameof(Size), 18d);

    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TemplatedControl.ForegroundProperty.AddOwner<Icon>();

    private static readonly FrozenDictionary<string, string> SemanticLucideIcons = CreateSemanticLucideIcons();

    private Geometry? _resolvedGeometry;
    private string? _normalizedKey;
    private string? _resolvedLucideIconName;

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

    /// <summary>The official Lucide name mapped for the current key, if any.</summary>
    public string? ResolvedLucideIconName => _resolvedLucideIconName;

    /// <summary>Normalized PascalCase key used for lookup.</summary>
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

    /// <summary>
    /// Looks up the official Lucide name for a semantic key from the central mapping.
    /// Returns false for unknown keys.
    /// </summary>
    public static bool TryGetLucideIconName(string? iconKey, out string lucideIconName)
    {
        lucideIconName = string.Empty;
        var normalized = NormalizeKey(iconKey);
        return normalized is not null && SemanticLucideIcons.TryGetValue(normalized, out lucideIconName!);
    }

    public static string GeometryResourceKey(string iconKey)
    {
        var normalized = NormalizeKey(iconKey)
            ?? throw new ArgumentException("Icon key must contain at least one letter or digit.", nameof(iconKey));
        return GeometryResourcePrefix + normalized;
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

    private static FrozenDictionary<string, string> CreateSemanticLucideIcons()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Block insert catalog.
            ["Text"] = "text-align-start",
            ["Heading1"] = "heading-1",
            ["Heading2"] = "heading-2",
            ["Heading3"] = "heading-3",
            ["Bulleted"] = "list",
            ["Numbered"] = "list-ordered",
            ["Todo"] = "circle-check",
            ["Quote"] = "quote",
            ["Divider"] = "minus",
            ["Callout"] = "lightbulb",
            ["Code"] = "square-code",
            ["Math"] = "sigma",
            ["Columns2"] = "columns-2",
            ["Columns3"] = "columns-3",
            ["Table"] = "table",
            ["TableHeaderRow"] = "panel-top",
            ["TableHeaderColumn"] = "panel-left",
            ["ArrowLeft"] = "arrow-left",
            ["ArrowRight"] = "arrow-right",
            ["CircleX"] = "circle-x",
            ["FitToWidth"] = "move-horizontal",

            // Actions and chrome.
            ["Plus"] = "plus",
            ["DragHandle"] = "grip-vertical",
            ["MoreHorizontal"] = "ellipsis",
            ["ChevronDown"] = "chevron-down",
            ["ChevronRight"] = "chevron-right",
            ["Close"] = "x",
            ["Search"] = "search",
            ["Bold"] = "letter-b",
            ["Italic"] = "italic",
            ["Underline"] = "underline",
            ["Strikethrough"] = "strikethrough",
            ["CodeInline"] = "code",
            ["Link"] = "link",
            ["TurnInto"] = "corner-right-down",
            ["Duplicate"] = "copy",
            ["Trash"] = "trash",
            ["MoveUp"] = "arrow-up",
            ["MoveDown"] = "arrow-down",
            ["Move"] = "arrow-up-down",
            ["Pencil"] = "pencil",
            ["PencilOff"] = "pencil-off",
            ["Copy"] = "clipboard",
            ["InsertAbove"] = "arrow-up-from-line",
            ["InsertBelow"] = "arrow-down-to-line",
            ["Color"] = "swatch-book",
            ["Check"] = "check",
            ["Reset"] = "rotate-ccw",
            ["Maximize"] = "maximize",
            ["Minimize"] = "minimize",
            ["Image"] = "image",
            ["File"] = "file",
            ["FileText"] = "file-text",
            ["Upload"] = "upload",
            ["ExternalLink"] = "external-link",
            ["Play"] = "play",
            ["Pause"] = "pause",
            ["Volume"] = "volume-2",
            ["VolumeX"] = "volume-x",
            ["Emoji"] = "smile",

            // Formatting extensions.
            ["Highlight"] = "highlighter",
            ["TextColor"] = "baseline",
            ["AlignLeft"] = "text-align-start",
            ["AlignCenter"] = "text-align-center",
            ["AlignRight"] = "text-align-end",
            ["Palette"] = "palette",
            ["Palette"] = "palette",

            // Mobile editing toolbar.
            ["IndentIncrease"] = "list-indent-increase",
            ["IndentDecrease"] = "list-indent-decrease",
            ["Undo"] = "undo-2",
            ["Redo"] = "redo-2",
            ["Keyboard"] = "keyboard",
        };

        return map.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private void RefreshResolution()
    {
        var normalized = NormalizeKey(IconKey);
        Geometry? geometry = null;
        string? lucideIconName = null;

        if (normalized is not null)
        {
            if (SemanticLucideIcons.TryGetValue(normalized, out var mappedName))
            {
                lucideIconName = mappedName;
            }

            if (TryFindGeometryResource(normalized, out var geometryResource))
            {
                geometry = geometryResource;
            }
        }

        if (ReferenceEquals(_resolvedGeometry, geometry) &&
            string.Equals(_resolvedLucideIconName, lucideIconName, StringComparison.Ordinal) &&
            string.Equals(_normalizedKey, normalized, StringComparison.Ordinal))
        {
            return;
        }

        _resolvedGeometry = geometry;
        _resolvedLucideIconName = lucideIconName;
        _normalizedKey = normalized;
        InvalidateMeasure();
        InvalidateVisual();
    }

    private bool TryFindGeometryResource(string normalized, out Geometry? geometry)
    {
        if (TryFindIconResource(ShortGeometryResourcePrefix + normalized, out var resource) ||
            TryFindIconResource(GeometryResourcePrefix + normalized, out resource))
        {
            if (resource is Geometry value)
            {
                geometry = value;
                return true;
            }
        }

        geometry = null;
        return false;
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

    private static double SanitizeSize(double size)
    {
        return double.IsFinite(size) ? Math.Max(0d, size) : 0d;
    }
}
