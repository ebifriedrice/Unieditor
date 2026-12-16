using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Unieditor.Avalonia.Controls;

/// <summary>Semantic cursor states exposed by the editor surface and view for tests and hosts.</summary>
public enum EditorCursorKind
{
    Arrow,
    IBeam,
    Grab,
    Grabbing,
}

/// <summary>
/// Cached cursor instances for editor interactions. Text and platform cursors use Avalonia's
/// standard cursor factory, while the grab and grabbing hands are rendered from simple vector
/// rectangles into 32px bitmaps with a dark outline and white fill so the same shape stays
/// visible over light and dark page backgrounds. Bitmap cursor creation can be unavailable on
/// some platforms or before the platform is initialized, so every path falls back to a cached
/// standard cursor (Hand or SizeAll) and never throws from property access.
/// </summary>
public static class EditorCursors
{
    private const int CursorBitmapSize = 32;
    private const double OutlineWidth = 3d;

    private static readonly Lazy<Cursor?> ArrowLazy = new(() => CreateStandardCursor(StandardCursorType.Arrow));
    private static readonly Lazy<Cursor?> IBeamLazy = new(() => CreateStandardCursor(StandardCursorType.Ibeam));
    private static readonly Lazy<Cursor?> HandLazy = new(() => CreateStandardCursor(StandardCursorType.Hand));
    private static readonly Lazy<(Cursor? Cursor, bool IsCustom)> GrabLazy =
        new(() => CreateCustomOrFallbackValue(() => RenderHandCursor(grabbing: false), GrabHotspot, StandardCursorType.Hand));
    private static readonly Lazy<(Cursor? Cursor, bool IsCustom)> GrabbingLazy =
        new(() => CreateCustomOrFallbackValue(() => RenderHandCursor(grabbing: true), GrabbingHotspot, StandardCursorType.SizeAll));

    private static readonly List<RenderTargetBitmap> KeptBitmaps = new();

    /// <summary>Hotspot for the open-hand grab cursor, near the index fingertip.</summary>
    public static PixelPoint GrabHotspot { get; } = new(13, 5);

    /// <summary>Hotspot for the closed-hand grabbing cursor, at the palm center.</summary>
    public static PixelPoint GrabbingHotspot { get; } = new(16, 15);

    public static Cursor? Arrow => ArrowLazy.Value;

    public static Cursor? IBeam => IBeamLazy.Value;

    public static Cursor? Hand => HandLazy.Value;

    public static Cursor? Grab => GrabLazy.Value.Cursor;

    public static Cursor? Grabbing => GrabbingLazy.Value.Cursor;

    /// <summary>True when the grab cursor was created from the rendered bitmap rather than fallback.</summary>
    public static bool GrabUsesCustomBitmap => GrabLazy.Value.IsCustom;

    /// <summary>True when the grabbing cursor was created from the rendered bitmap rather than fallback.</summary>
    public static bool GrabbingUsesCustomBitmap => GrabbingLazy.Value.IsCustom;

    /// <summary>
    /// Attempts to create a bitmap cursor and falls back to a standard cursor of
    /// <paramref name="fallbackType"/> when rendering or platform cursor creation fails.
    /// Exposed internally so tests can verify the guarded fallback path directly.
    /// </summary>
    internal static (Cursor? Cursor, bool IsCustom) CreateCustomOrFallbackValue(
        Func<RenderTargetBitmap> bitmapFactory,
        PixelPoint hotspot,
        StandardCursorType fallbackType)
    {
        try
        {
            var bitmap = bitmapFactory();
            return (new Cursor(bitmap, hotspot), true);
        }
        catch
        {
            return (CreateStandardCursor(fallbackType), false);
        }
    }

    internal static Cursor? CreateStandardCursor(StandardCursorType type)
    {
        try
        {
            return new Cursor(type);
        }
        catch
        {
            return null;
        }
    }

    private static RenderTargetBitmap RenderHandCursor(bool grabbing)
    {
        var bitmap = new RenderTargetBitmap(
            new PixelSize(CursorBitmapSize, CursorBitmapSize),
            new Vector(96d, 96d));
        var shapes = grabbing ? CreateGrabbingShapes() : CreateGrabShapes();
        var outlinePen = new Pen(Brushes.Black, OutlineWidth);
        using (var context = bitmap.CreateDrawingContext())
        {
            // Stroke every shape first, then fill all shapes. Filling covers the internal
            // halves of the strokes and any seams between overlapping fingers and palm,
            // leaving a clean dark outline around the combined white silhouette.
            foreach (var shape in shapes)
            {
                context.DrawRectangle(
                    null,
                    outlinePen,
                    shape.Bounds,
                    shape.Radius,
                    shape.Radius,
                    default);
            }

            foreach (var shape in shapes)
            {
                context.DrawRectangle(
                    Brushes.White,
                    null,
                    shape.Bounds,
                    shape.Radius,
                    shape.Radius,
                    default);
            }
        }

        // Keep rendered bitmaps rooted for the lifetime of the process because platform
        // cursor implementations may keep a native reference without owning the managed
        // bitmap, and these cached cursors are process-wide.
        KeptBitmaps.Add(bitmap);
        return bitmap;
    }

    private readonly record struct Shape(Rect Bounds, double Radius);

    private static Shape[] CreateGrabShapes()
    {
        // Open hand: palm, four upright fingers and a thumb extending to the left.
        return
        [
            new Shape(new Rect(8.5d, 14d, 15.5d, 13.5d), 5.5d),
            new Shape(new Rect(8.5d, 5.5d, 3.6d, 13d), 1.8d),
            new Shape(new Rect(12.4d, 3.8d, 3.6d, 14.5d), 1.8d),
            new Shape(new Rect(16.3d, 4.6d, 3.6d, 14d), 1.8d),
            new Shape(new Rect(20.2d, 7d, 3.4d, 12d), 1.7d),
            new Shape(new Rect(4.2d, 14.5d, 7.5d, 4.4d), 2.2d),
        ];
    }

    private static Shape[] CreateGrabbingShapes()
    {
        // Closed fist: compact palm, four folded knuckles along the top and a thumb
        // crossing the front left edge.
        return
        [
            new Shape(new Rect(8.2d, 11.5d, 16.5d, 14.5d), 5.5d),
            new Shape(new Rect(8.5d, 8.2d, 4d, 7.5d), 2d),
            new Shape(new Rect(12.8d, 7.2d, 4d, 8d), 2d),
            new Shape(new Rect(17.1d, 8d, 4d, 7.5d), 2d),
            new Shape(new Rect(21.4d, 10d, 3.4d, 6.5d), 1.7d),
            new Shape(new Rect(5.2d, 14.8d, 8d, 4.6d), 2.3d),
        ];
    }
}
