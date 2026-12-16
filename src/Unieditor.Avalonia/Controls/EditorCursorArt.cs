using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Vector cursor artwork rendered from the official 24x24 Lucide icon paths vendored under
/// Assets/Lucide. Each icon is drawn into a small anti-aliased bitmap with round caps and
/// joins, a light fill and dark ink stroke plus a contrasting white halo so the silhouette
/// stays legible over both light and dark surfaces. The path data is copied verbatim from
/// lucide-icons/lucide (ISC, Lucide Contributors; see THIRD-PARTY-NOTICES.md).
/// </summary>
internal static class EditorCursorArt
{
    internal const int BitmapSize = 24;
    internal const double ViewBoxSize = 24d;
    internal const double IconScale = 0.85d;
    private const double StrokeWidth = 2d;
    private const double HaloStrokeWidth = 4.1d;

    private static readonly IBrush HaloBrush = Brushes.White;
    private static readonly IBrush InkBrush = new SolidColorBrush(Color.Parse("#FF1F1F1F"));
    private static readonly IBrush FillBrush = new SolidColorBrush(Color.Parse("#FFFAFAFA"));

    private static readonly Dictionary<EditorCursorKind, string[]> LucidePaths = new()
    {
        // mouse-pointer-2.svg
        [EditorCursorKind.Arrow] =
        [
            "M13.97 15.76a3 3 0 0 1 1.8-1.8l5.71-2.08a1 1 0 0 0-.1-1.8l-17-7a1 1 0 0 0-1.3 1.3l7 17a1 1 0 0 0 1.86-.04z",
        ],
        // text-cursor.svg (three paths)
        [EditorCursorKind.IBeam] =
        [
            "M17 22h-1a4 4 0 0 1-4-4V6a4 4 0 0 1 4-4h1",
            "M7 22h1a4 4 0 0 0 4-4",
            "M7 2h1a4 4 0 0 1 4 4",
        ],
        // pointer.svg (five paths)
        [EditorCursorKind.Pointer] =
        [
            "M22 14a8 8 0 0 1-8 8",
            "M18 11v-1a2 2 0 0 0-2-2 2 2 0 0 0-2 2",
            "M14 10V9a2 2 0 0 0-2-2 2 2 0 0 0-2 2v1",
            "M10 9.5V4a2 2 0 0 0-2-2 2 2 0 0 0-2 2v10",
            "M18 11a2 2 0 1 1 4 0v3a8 8 0 0 1-8 8h-2c-2.8 0-4.5-.86-5.99-2.34l-3.6-3.6a2 2 0 0 1 2.83-2.82L7 15",
        ],
        // hand-grab.svg (five paths)
        [EditorCursorKind.Grab] =
        [
            "M18 11.5V9a2 2 0 0 0-2-2 2 2 0 0 0-2 2v1.4",
            "M14 10V8a2 2 0 0 0-2-2 2 2 0 0 0-2 2v2",
            "M10 9.9V9a2 2 0 0 0-2-2 2 2 0 0 0-2 2v5",
            "M6 14a2 2 0 0 0-2-2 2 2 0 0 0-2 2",
            "M18 11a2 2 0 1 1 4 0v3a8 8 0 0 1-8 8h-4a8 8 0 0 1-8-8 2 2 0 1 1 4 0",
        ],
        // hand-fist.svg (four paths)
        [EditorCursorKind.Grabbing] =
        [
            "M12.035 17.012a3 3 0 0 0-3-3l-.311-.002a.72.72 0 0 1-.505-1.229l1.195-1.195A2 2 0 0 1 10.828 11H12a2 2 0 0 0 0-4H9.243a3 3 0 0 0-2.122.879l-2.707 2.707A4.83 4.83 0 0 0 3 14a8 8 0 0 0 8 8h2a8 8 0 0 0 8-8V7a2 2 0 1 0-4 0v2a2 2 0 1 0 4 0",
            "M13.888 9.662A2 2 0 0 0 17 8V5a2 2 0 1 0-4 0",
            "M9 5a2 2 0 1 0-4 0v5",
            "M9 7V4a2 2 0 1 1 4 0v3.268",
        ],
        // move-horizontal.svg (three paths)
        [EditorCursorKind.ResizeHorizontal] =
        [
            "m18 8 4 4-4 4",
            "M2 12h20",
            "m6 8-4 4 4 4",
        ],
    };

    private static readonly Dictionary<EditorCursorKind, Lazy<Geometry?>> GeometryCache =
        new()
        {
            [EditorCursorKind.Arrow] = new(() => Parse(EditorCursorKind.Arrow)),
            [EditorCursorKind.IBeam] = new(() => Parse(EditorCursorKind.IBeam)),
            [EditorCursorKind.Pointer] = new(() => Parse(EditorCursorKind.Pointer)),
            [EditorCursorKind.Grab] = new(() => Parse(EditorCursorKind.Grab)),
            [EditorCursorKind.Grabbing] = new(() => Parse(EditorCursorKind.Grabbing)),
            [EditorCursorKind.ResizeHorizontal] = new(() => Parse(EditorCursorKind.ResizeHorizontal)),
        };

    internal static string? LucideIconNameFor(EditorCursorKind kind)
    {
        return kind switch
        {
            EditorCursorKind.Arrow => "mouse-pointer-2",
            EditorCursorKind.IBeam => "text-cursor",
            EditorCursorKind.Pointer => "pointer",
            EditorCursorKind.Grab => "hand-grab",
            EditorCursorKind.Grabbing => "hand-fist",
            EditorCursorKind.ResizeHorizontal => "move-horizontal",
            _ => null,
        };
    }

    internal static PixelPoint MapHotspot(double viewBoxX, double viewBoxY, int bitmapSize = BitmapSize)
    {
        double scale = bitmapSize / ViewBoxSize * IconScale;
        double offset = (bitmapSize - ViewBoxSize * scale) / 2d;
        return new PixelPoint(
            (int)Math.Round(offset + viewBoxX * scale, MidpointRounding.AwayFromZero),
            (int)Math.Round(offset + viewBoxY * scale, MidpointRounding.AwayFromZero));
    }

    internal static RenderTargetBitmap Render(EditorCursorKind kind, int bitmapSize = BitmapSize)
    {
        var bitmap = new RenderTargetBitmap(
            new PixelSize(bitmapSize, bitmapSize),
            new Vector(96d, 96d));
        using (var context = bitmap.CreateDrawingContext())
        {
            Draw(context, kind, bitmapSize);
        }

        return bitmap;
    }

    internal static void Draw(DrawingContext context, EditorCursorKind kind, double bitmapSize)
    {
        var geometry = GeometryCache.TryGetValue(kind, out var lazy) ? lazy.Value : null;
        if (geometry is null || bitmapSize <= 0d)
        {
            return;
        }

        double scale = bitmapSize / ViewBoxSize * IconScale;
        double offset = (bitmapSize - ViewBoxSize * scale) / 2d;
        var haloPen = new Pen(
            HaloBrush,
            HaloStrokeWidth,
            lineCap: PenLineCap.Round,
            lineJoin: PenLineJoin.Round);
        var inkPen = new Pen(
            InkBrush,
            StrokeWidth,
            lineCap: PenLineCap.Round,
            lineJoin: PenLineJoin.Round);

        // Only the solid pointer arrow reads as a filled silhouette; the hand and text icons
        // keep Lucide's outline style. The halo is laid down first so it sits behind the ink.
        IBrush? fill = kind == EditorCursorKind.Arrow ? FillBrush : null;
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(offset, offset)))
        {
            context.DrawGeometry(fill, haloPen, geometry);
            context.DrawGeometry(fill, inkPen, geometry);
        }
    }

    private static Geometry? Parse(EditorCursorKind kind)
    {
        if (!LucidePaths.TryGetValue(kind, out var paths) || paths.Length == 0)
        {
            return null;
        }

        // Parse each official SVG path separately because a lowercase relative moveto at the
        // start of a path is relative to the SVG origin, not to the previous subpath.
        var geometries = new List<Geometry>(paths.Length);
        foreach (var path in paths)
        {
            geometries.Add(StreamGeometry.Parse(path));
        }

        if (geometries.Count == 1)
        {
            return geometries[0];
        }

        var group = new GeometryGroup();
        foreach (var geometry in geometries)
        {
            group.Children.Add(geometry);
        }

        return group;
    }
}
