using Avalonia;
using Avalonia.Input;
using Avalonia.Media.Imaging;

namespace Unieditor.Avalonia.Controls;

/// <summary>Semantic cursor states exposed by the editor surface and view for tests and hosts.</summary>
public enum EditorCursorKind
{
    Arrow,
    IBeam,
    Grab,
    Grabbing,
    Pointer,
    ResizeHorizontal,
}

/// <summary>
/// Cached cursor instances for editor interactions. By default every shape resolves to the
/// platform standard cursor the host operating system provides (Arrow, Ibeam, Hand and
/// SizeWestEast), so Unieditor looks native out of the box and matches system cursor themes.
/// Setting <see cref="UseCustomCursors"/> to true opts the host into the bespoke Lucide
/// cursor artwork instead: mouse-pointer-2 for the default arrow, text-cursor for the
/// I-beam, pointer for interactive hand targets, hand-grab and hand-fist for gutter drag
/// states and move-horizontal for column splitters. Custom cursors are rendered once into
/// cached 24px anti-aliased bitmaps, and bitmap cursor creation can be unavailable on some
/// platforms or before the platform is initialized, so every path falls back to a cached
/// standard cursor and never throws from property access.
/// </summary>
public static class EditorCursors
{
    private static volatile bool _useCustomCursors;
    private static readonly List<RenderTargetBitmap> KeptBitmaps = new();
    private static readonly object KeptBitmapsGate = new();

    private static readonly Lazy<Cursor?> SystemArrowLazy =
        new(() => CreateStandardCursor(StandardCursorType.Arrow));
    private static readonly Lazy<Cursor?> SystemIBeamLazy =
        new(() => CreateStandardCursor(StandardCursorType.Ibeam));
    private static readonly Lazy<Cursor?> SystemHandLazy =
        new(() => CreateStandardCursor(StandardCursorType.Hand));
    private static readonly Lazy<Cursor?> SystemResizeHorizontalLazy =
        new(() => CreateStandardCursor(StandardCursorType.SizeWestEast));

    private static readonly Lazy<(Cursor? Cursor, bool IsCustom)> CustomArrowLazy =
        new(() => CreateCustomCursor(EditorCursorKind.Arrow, ArrowHotspot, StandardCursorType.Arrow));
    private static readonly Lazy<(Cursor? Cursor, bool IsCustom)> CustomIBeamLazy =
        new(() => CreateCustomCursor(EditorCursorKind.IBeam, IBeamHotspot, StandardCursorType.Ibeam));
    private static readonly Lazy<(Cursor? Cursor, bool IsCustom)> CustomPointerLazy =
        new(() => CreateCustomCursor(EditorCursorKind.Pointer, PointerHotspot, StandardCursorType.Hand));
    private static readonly Lazy<(Cursor? Cursor, bool IsCustom)> CustomGrabLazy =
        new(() => CreateCustomCursor(EditorCursorKind.Grab, GrabHotspot, StandardCursorType.Hand));
    private static readonly Lazy<(Cursor? Cursor, bool IsCustom)> CustomGrabbingLazy =
        new(() => CreateCustomCursor(EditorCursorKind.Grabbing, GrabbingHotspot, StandardCursorType.Hand));
    private static readonly Lazy<(Cursor? Cursor, bool IsCustom)> CustomResizeHorizontalLazy =
        new(() => CreateCustomCursor(
            EditorCursorKind.ResizeHorizontal,
            ResizeHorizontalHotspot,
            StandardCursorType.SizeWestEast));

    /// <summary>
    /// Opt-in switch for the bespoke Lucide cursor artwork. Defaults to false, which keeps
    /// the platform standard cursors everywhere in the editor chrome. Set this before
    /// loading Unieditor's style sheets or constructing editor controls so style-resolved
    /// cursors pick up the chosen mode; controls that resolve cursors dynamically and are
    /// already alive are refreshed through <see cref="UseCustomCursorsChanged"/>.
    /// </summary>
    public static bool UseCustomCursors
    {
        get => _useCustomCursors;
        set
        {
            if (_useCustomCursors == value)
            {
                return;
            }

            _useCustomCursors = value;
            UseCustomCursorsChanged?.Invoke(null, EventArgs.Empty);
        }
    }

    /// <summary>Raised after <see cref="UseCustomCursors"/> changes so live controls can refresh.</summary>
    public static event EventHandler? UseCustomCursorsChanged;

    /// <summary>Hotspot for the default arrow cursor, at the arrow tip.</summary>
    public static PixelPoint ArrowHotspot { get; } = EditorCursorArt.MapHotspot(2.9d, 2.9d);

    /// <summary>Hotspot for the text I-beam cursor, at its center.</summary>
    public static PixelPoint IBeamHotspot { get; } = EditorCursorArt.MapHotspot(12d, 12d);

    /// <summary>Hotspot for the pointer hand cursor, at the index fingertip.</summary>
    public static PixelPoint PointerHotspot { get; } = EditorCursorArt.MapHotspot(8d, 2d);

    /// <summary>Alias for <see cref="PointerHotspot"/> matching the public Hand cursor property.</summary>
    public static PixelPoint HandHotspot => PointerHotspot;

    /// <summary>Hotspot for the open-hand grab cursor, near the middle fingertip.</summary>
    public static PixelPoint GrabHotspot { get; } = EditorCursorArt.MapHotspot(12d, 6d);

    /// <summary>Hotspot for the closed-hand grabbing cursor, at the palm center.</summary>
    public static PixelPoint GrabbingHotspot { get; } = EditorCursorArt.MapHotspot(12d, 12d);

    /// <summary>Hotspot for the horizontal resize cursor, at its center.</summary>
    public static PixelPoint ResizeHorizontalHotspot { get; } = EditorCursorArt.MapHotspot(12d, 12d);

    public static Cursor? Arrow => UseCustomCursors ? CustomArrowLazy.Value.Cursor : SystemArrowLazy.Value;

    public static Cursor? IBeam => UseCustomCursors ? CustomIBeamLazy.Value.Cursor : SystemIBeamLazy.Value;

    /// <summary>Interactive hand pointer used by links and chrome buttons.</summary>
    public static Cursor? Hand => UseCustomCursors ? CustomPointerLazy.Value.Cursor : SystemHandLazy.Value;

    /// <summary>Semantic alias for <see cref="Hand"/> used by link hover states.</summary>
    public static Cursor? Pointer => Hand;

    /// <summary>Open hand used while hovering the gutter drag handle.</summary>
    public static Cursor? Grab => UseCustomCursors ? CustomGrabLazy.Value.Cursor : SystemHandLazy.Value;

    /// <summary>Closed hand used while dragging a block.</summary>
    public static Cursor? Grabbing => UseCustomCursors ? CustomGrabbingLazy.Value.Cursor : SystemHandLazy.Value;

    /// <summary>Left-right resize cursor used on column splitters.</summary>
    public static Cursor? ResizeHorizontal =>
        UseCustomCursors ? CustomResizeHorizontalLazy.Value.Cursor : SystemResizeHorizontalLazy.Value;

    /// <summary>True when the arrow cursor was created from the rendered bitmap rather than fallback.</summary>
    public static bool ArrowUsesCustomBitmap => UseCustomCursors && CustomArrowLazy.Value.IsCustom;

    /// <summary>True when the I-beam cursor was created from the rendered bitmap rather than fallback.</summary>
    public static bool IBeamUsesCustomBitmap => UseCustomCursors && CustomIBeamLazy.Value.IsCustom;

    /// <summary>True when the hand pointer cursor was created from the rendered bitmap rather than fallback.</summary>
    public static bool HandUsesCustomBitmap => UseCustomCursors && CustomPointerLazy.Value.IsCustom;

    /// <summary>True when the pointer cursor was created from the rendered bitmap rather than fallback.</summary>
    public static bool PointerUsesCustomBitmap => HandUsesCustomBitmap;

    /// <summary>True when the grab cursor was created from the rendered bitmap rather than fallback.</summary>
    public static bool GrabUsesCustomBitmap => UseCustomCursors && CustomGrabLazy.Value.IsCustom;

    /// <summary>True when the grabbing cursor was created from the rendered bitmap rather than fallback.</summary>
    public static bool GrabbingUsesCustomBitmap => UseCustomCursors && CustomGrabbingLazy.Value.IsCustom;

    /// <summary>True when the horizontal resize cursor was created from the rendered bitmap rather than fallback.</summary>
    public static bool ResizeHorizontalUsesCustomBitmap =>
        UseCustomCursors && CustomResizeHorizontalLazy.Value.IsCustom;

    private static (Cursor? Cursor, bool IsCustom) CreateCustomCursor(
        EditorCursorKind kind,
        PixelPoint hotspot,
        StandardCursorType fallbackType)
    {
        return CreateCustomOrFallbackValue(
            () => EditorCursorArt.Render(kind),
            hotspot,
            fallbackType);
    }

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
            var cursor = new Cursor(bitmap, hotspot);
            // Keep rendered bitmaps rooted for the lifetime of the process because platform
            // cursor implementations may keep a native reference without owning the managed
            // bitmap, and these cached cursors are process-wide.
            lock (KeptBitmapsGate)
            {
                KeptBitmaps.Add(bitmap);
            }

            return (cursor, true);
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
}
