using System;

namespace Unieditor.Avalonia.Input;

/// <summary>
/// Host-facing entry point for platform Back presses (Android's system back gesture or
/// button). Attached editor views register a handler while they are in the visual tree so the
/// host can dismiss in-app overlays and touch editing sessions before navigating away or
/// finishing the activity. Hosts that do not call <see cref="HandleBack"/> leave this inert,
/// which keeps desktop and other platforms unaffected.
/// </summary>
public static class PlatformBackDispatcher
{
    private static readonly object Gate = new();
    private static readonly List<Func<bool>> Handlers = [];

    /// <summary>
    /// Registers a back handler. Handlers are asked most-recently-registered first, so the
    /// active editor wins when more than one view is attached at the same time. Registering
    /// the same delegate twice is a no-op.
    /// </summary>
    public static void Register(Func<bool> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        lock (Gate)
        {
            if (!Handlers.Contains(handler))
            {
                Handlers.Add(handler);
            }
        }
    }

    /// <summary>Removes a previously registered back handler. Unregistering an unknown handler is a no-op.</summary>
    public static void Unregister(Func<bool> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        lock (Gate)
        {
            Handlers.Remove(handler);
        }
    }

    /// <summary>
    /// Asks registered handlers to consume a back request. Returns true when a handler
    /// dismissed an overlay or ended the touch editing session and the host must not perform
    /// its default back navigation; returns false when the host is free to exit.
    /// </summary>
    public static bool HandleBack()
    {
        Func<bool>[] snapshot;
        lock (Gate)
        {
            snapshot = Handlers.ToArray();
        }

        // Call outside the lock so a handler can touch editor state that indirectly
        // registers or unregisters another view without deadlocking.
        for (var i = snapshot.Length - 1; i >= 0; i--)
        {
            if (snapshot[i]())
            {
                return true;
            }
        }

        return false;
    }
}
