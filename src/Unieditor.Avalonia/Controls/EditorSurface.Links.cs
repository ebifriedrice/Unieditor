using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Unieditor.Avalonia.Services;

namespace Unieditor.Avalonia.Controls;

public partial class EditorSurface
{
    private const double LinkClickSlop = 4d;

    private IPointer? _linkPressPointer;
    private Point _linkPressPoint;
    private Uri? _linkPressUri;
    private bool _linkPressMoved;
    private bool _linkPressReadOnly;

    /// <summary>
    /// Optional launcher override used by tests to observe inline link activation without
    /// opening an external application. Production code leaves this null and uses the
    /// TopLevel launcher asynchronously.
    /// </summary>
    internal Func<Uri, Task<bool>>? LaunchUriAsyncOverride { get; set; }

    /// <summary>
    /// Returns the raw inline link href whose character cell covers
    /// <paramref name="pointInSurface"/>, or false when the point is not over link text in a
    /// realized text line. Used by both hover cursor resolution and click activation.
    /// </summary>
    public bool TryGetLinkAt(Point pointInSurface, [NotNullWhen(true)] out string? href)
    {
        EnsureLayoutPass();
        if (TryGetTextLineAtPoint(pointInSurface, out var line, out _, out var localPoint))
        {
            return line.TryGetLinkAt(localPoint, out href);
        }

        href = null;
        return false;
    }

    internal bool TryGetLaunchUriAt(Point pointInSurface, [NotNullWhen(true)] out Uri? uri)
    {
        uri = null;
        return TryGetLinkAt(pointInSurface, out var href) &&
            LinkUriHelper.TryCreateLaunchUri(href, allowMailto: true, out uri);
    }

    /// <summary>
    /// Validates and opens an inline link target. Test overrides and platform launcher
    /// failures are caught and reported as false so activation can never crash the editor.
    /// </summary>
    internal async Task<bool> OpenLinkAsync(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        try
        {
            if (LaunchUriAsyncOverride is not null)
            {
                return await LaunchUriAsyncOverride(uri);
            }

            var launcher = TopLevel.GetTopLevel(this)?.Launcher;
            if (launcher is null)
            {
                return false;
            }

            return await launcher.LaunchUriAsync(uri);
        }
        catch
        {
            return false;
        }
    }

    internal async Task<bool> TryOpenLinkAtAsync(Point pointInSurface)
    {
        if (!TryGetLaunchUriAt(pointInSurface, out var uri))
        {
            return false;
        }

        return await OpenLinkAsync(uri);
    }

    private void TrackLinkPress(IPointer pointer, Point point, int clickCount, KeyModifiers modifiers)
    {
        ClearLinkPress();
        if (clickCount != 1 ||
            (modifiers & (KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt)) != 0)
        {
            return;
        }

        if (!TryGetLaunchUriAt(point, out var uri))
        {
            return;
        }

        _linkPressPointer = pointer;
        _linkPressPoint = point;
        _linkPressUri = uri;
    }

    private void MarkLinkPressMovedIfNeeded(IPointer pointer, Point point)
    {
        if (_linkPressPointer is null || !ReferenceEquals(pointer, _linkPressPointer))
        {
            return;
        }

        if (Distance(point, _linkPressPoint) > LinkClickSlop)
        {
            _linkPressMoved = true;
        }
    }

    private bool TryConsumeLinkClick(IPointer pointer, Point releasePoint)
    {
        if (_linkPressPointer is null || !ReferenceEquals(pointer, _linkPressPointer))
        {
            ClearLinkPress();
            return false;
        }

        var uri = _linkPressUri;
        bool shouldOpen = !_linkPressMoved &&
            uri is not null &&
            Distance(releasePoint, _linkPressPoint) <= LinkClickSlop;
        ClearLinkPress();
        if (shouldOpen)
        {
            _ = OpenLinkAsync(uri!);
        }

        return shouldOpen;
    }

    private void ClearLinkPress()
    {
        _linkPressPointer = null;
        _linkPressUri = null;
        _linkPressMoved = false;
        _linkPressReadOnly = false;
    }
}
