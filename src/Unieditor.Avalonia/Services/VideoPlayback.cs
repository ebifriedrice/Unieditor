namespace Unieditor.Avalonia.Services;

/// <summary>
/// Identifies the media to play: the document URL for bookkeeping and error messages, plus a
/// resolved local path when the file lives inside the attachment store. Remote attachments
/// have a null local path and are handed to the backend as an absolute http(s) URI.
/// </summary>
public sealed record VideoSource(string Url, string? LocalPath);

public sealed class VideoFrameEventArgs : EventArgs
{
    public VideoFrameEventArgs(int width, int height, byte[] pixels)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (pixels.Length < width * height * 4)
        {
            throw new ArgumentException("Video frame pixel buffer is smaller than width * height * 4.", nameof(pixels));
        }

        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Tightly packed BGRA8888 pixels with normalized opaque alpha.</summary>
    public byte[] Pixels { get; }
}

/// <summary>
/// Playback seam for inline video previews. The production implementation decodes through
/// LibVLCSharp callbacks into managed frames; tests inject a fake backend to exercise the
/// player UI without native libraries. A WASM host could provide a browser &lt;video&gt; backed
/// implementation of the same interface later.
/// </summary>
public interface IVideoPlaybackBackend : IDisposable
{
    bool IsAvailable { get; }

    /// <summary>User-facing reason shown when <see cref="IsAvailable"/> is false.</summary>
    string? UnavailableReason { get; }

    bool IsLoaded { get; }

    bool IsPlaying { get; }

    TimeSpan Position { get; }

    TimeSpan Duration { get; }

    bool IsMuted { get; }

    double Volume { get; }

    string? ErrorMessage { get; }

    event EventHandler? StateChanged;

    event EventHandler? TimeChanged;

    event EventHandler<VideoFrameEventArgs>? FrameAvailable;

    Task LoadAsync(VideoSource source, CancellationToken cancellationToken = default);

    void Play();

    void Pause();

    void TogglePlayPause();

    void Seek(TimeSpan position);

    void SetMuted(bool muted);

    void SetVolume(double volume);
}

/// <summary>
/// Fallback backend used when the native player cannot be loaded or a factory throws. It
/// reports the player as unavailable with a stable message so the view can show the file card
/// with an external-open action, and accepts every lifecycle call as a safe no-op.
/// </summary>
public sealed class UnavailableVideoPlaybackBackend : IVideoPlaybackBackend
{
    public const string DefaultReason = "Inline player unavailable.";

    public UnavailableVideoPlaybackBackend(string? reason = null)
    {
        UnavailableReason = string.IsNullOrWhiteSpace(reason) ? DefaultReason : reason.Trim();
    }

    public bool IsAvailable => false;

    public string? UnavailableReason { get; }

    public bool IsLoaded => false;

    public bool IsPlaying => false;

    public TimeSpan Position => TimeSpan.Zero;

    public TimeSpan Duration => TimeSpan.Zero;

    public bool IsMuted => false;

    public double Volume => 0d;

    public string? ErrorMessage => UnavailableReason;

    public event EventHandler? StateChanged
    {
        add { }
        remove { }
    }

    public event EventHandler? TimeChanged
    {
        add { }
        remove { }
    }

    public event EventHandler<VideoFrameEventArgs>? FrameAvailable
    {
        add { }
        remove { }
    }

    public Task LoadAsync(VideoSource source, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    public void Play()
    {
    }

    public void Pause()
    {
    }

    public void TogglePlayPause()
    {
    }

    public void Seek(TimeSpan position)
    {
    }

    public void SetMuted(bool muted)
    {
    }

    public void SetVolume(double volume)
    {
    }

    public void Dispose()
    {
    }
}

/// <summary>
/// Creates video playback backends. Production calls construct a guarded LibVLC backend;
/// tests replace <see cref="Override"/> with a fake factory. Any exception thrown while
/// constructing a backend becomes an unavailable backend instead of crashing the block view.
/// </summary>
public static class VideoPlaybackBackendFactory
{
    internal static Func<IVideoPlaybackBackend>? Override { get; set; }

    public static IVideoPlaybackBackend Create()
    {
        try
        {
            var factory = Override ?? (() => new LibVlcVideoPlaybackBackend());
            return factory() ?? new UnavailableVideoPlaybackBackend();
        }
        catch
        {
            return new UnavailableVideoPlaybackBackend();
        }
    }
}
