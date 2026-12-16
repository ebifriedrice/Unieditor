using Avalonia.Controls;
using Avalonia.Input.Platform;
using Unieditor.Core.Commands;
using Unieditor.ViewModels;

namespace Unieditor.Avalonia.Input;

/// <summary>
/// Bridges the editor clipboard contract to the top level's system clipboard. Rich payloads
/// stay in an in-process cache keyed by their plain-text form: copying writes plain text to
/// the OS clipboard while remembering the full payload, and reading returns the cached rich
/// payload when the clipboard text still matches it. Text edited or placed by another
/// application is returned as a plain payload. Missing top levels or clipboard services are
/// treated as an empty clipboard rather than surfacing platform errors to the editor.
/// </summary>
public sealed class AvaloniaEditorClipboard : IEditorClipboard
{
    private readonly Func<Task<string?>> _readTextAsync;
    private readonly Func<string, Task> _writeTextAsync;
    private readonly object _sync = new();
    private ClipboardPayload? _cachedPayload;

    public AvaloniaEditorClipboard(TopLevel? topLevel)
        : this(() => topLevel?.Clipboard)
    {
    }

    public AvaloniaEditorClipboard(Func<IClipboard?> clipboardAccessor)
        : this(
            CreateReader(clipboardAccessor),
            CreateWriter(clipboardAccessor))
    {
    }

    internal AvaloniaEditorClipboard(
        Func<Task<string?>> readTextAsync,
        Func<string, Task> writeTextAsync)
    {
        _readTextAsync = readTextAsync ?? throw new ArgumentNullException(nameof(readTextAsync));
        _writeTextAsync = writeTextAsync ?? throw new ArgumentNullException(nameof(writeTextAsync));
    }

    public async Task SetAsync(ClipboardPayload payload, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(payload);
        ct.ThrowIfCancellationRequested();

        lock (_sync)
        {
            _cachedPayload = payload;
        }

        try
        {
            await _writeTextAsync(payload.PlainText ?? string.Empty);
        }
        catch (Exception)
        {
            // The rich payload remains cached for in-process paste even when the platform
            // clipboard is unavailable or rejects the update.
        }
    }

    public async Task<ClipboardPayload?> GetAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        string? text;
        try
        {
            text = await _readTextAsync();
        }
        catch (Exception)
        {
            return null;
        }

        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        ClipboardPayload? cached;
        lock (_sync)
        {
            cached = _cachedPayload;
        }

        if (cached is not null && string.Equals(cached.PlainText, text, StringComparison.Ordinal))
        {
            return cached;
        }

        return new ClipboardPayload(text, null);
    }

    private static Func<Task<string?>> CreateReader(Func<IClipboard?> clipboardAccessor)
    {
        ArgumentNullException.ThrowIfNull(clipboardAccessor);
        return async () =>
        {
            var clipboard = GetClipboard(clipboardAccessor);
            return clipboard is null ? null : await clipboard.TryGetTextAsync();
        };
    }

    private static Func<string, Task> CreateWriter(Func<IClipboard?> clipboardAccessor)
    {
        ArgumentNullException.ThrowIfNull(clipboardAccessor);
        return async text =>
        {
            var clipboard = GetClipboard(clipboardAccessor);
            if (clipboard is not null)
            {
                await clipboard.SetTextAsync(text);
            }
        };
    }

    private static IClipboard? GetClipboard(Func<IClipboard?> clipboardAccessor)
    {
        try
        {
            return clipboardAccessor();
        }
        catch (Exception)
        {
            return null;
        }
    }
}
