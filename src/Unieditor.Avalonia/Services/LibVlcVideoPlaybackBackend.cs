using System.Runtime.InteropServices;
using System.Text;
using LibVLCSharp.Shared;

namespace Unieditor.Avalonia.Services;

/// <summary>
/// Native video playback backed by LibVLCSharp. Decoded frames are rendered through LibVLC's
/// video callbacks into a native RV32 buffer; the display callback copies each frame into a
/// managed BGRA buffer and raises <see cref="FrameAvailable"/> so the view can upload it to an
/// Avalonia bitmap on the UI thread. This avoids platform-specific video windows and works
/// with the same code path on desktop and Android when native libvlc is present.
/// </summary>
/// <remarks>
/// Native initialization is guarded process-wide: a missing libvlc (for example on a Linux
/// development machine that has not installed VLC) leaves the backend unavailable with a
/// stable reason instead of throwing out of block views. All LibVLC state is synchronized and
/// callbacks are wrapped so exceptions never cross into native code. Disposal stops playback,
/// detaches events and disposes the media player, media and LibVLC instance.
/// </remarks>
public sealed class LibVlcVideoPlaybackBackend : IVideoPlaybackBackend
{
    private const int MaxVideoDimension = 8192;

    private static readonly object NativeInitLock = new();
    private static bool _nativeInitialized;
    private static string? _nativeInitError;

    private readonly object _stateLock = new();
    private readonly object _frameLock = new();
    private LibVLC? _libVlc;
    private MediaPlayer? _mediaPlayer;
    private Media? _media;
    private bool _disposed;
    private bool _isLoaded;
    private bool _isPlaying;
    private bool _hasStarted;
    private bool _ended;
    private TimeSpan _position;
    private TimeSpan _duration;
    private bool _isMuted;
    private double _volume = 1d;
    private string? _errorMessage;
    private IntPtr _frameBuffer;
    private int _frameWidth;
    private int _frameHeight;
    private int _frameSize;

    private readonly MediaPlayer.LibVLCVideoFormatCb _videoFormatCallback;
    private readonly MediaPlayer.LibVLCVideoCleanupCb _videoCleanupCallback;
    private readonly MediaPlayer.LibVLCVideoLockCb _videoLockCallback;
    private readonly MediaPlayer.LibVLCVideoUnlockCb _videoUnlockCallback;
    private readonly MediaPlayer.LibVLCVideoDisplayCb _videoDisplayCallback;

    public LibVlcVideoPlaybackBackend()
    {
        _videoFormatCallback = OnVideoFormat;
        _videoCleanupCallback = OnVideoCleanup;
        _videoLockCallback = OnVideoLock;
        _videoUnlockCallback = OnVideoUnlock;
        _videoDisplayCallback = OnVideoDisplay;

        if (!TryInitializeNative(out var error))
        {
            UnavailableReason = UnavailableVideoPlaybackBackend.DefaultReason;
            _errorMessage = error;
            return;
        }

        try
        {
            _libVlc = new LibVLC("--no-video-title-show", "--quiet");
            IsAvailable = true;
        }
        catch (Exception ex)
        {
            UnavailableReason = UnavailableVideoPlaybackBackend.DefaultReason;
            _errorMessage = ex.Message;
            DisposeNativeResourcesQuietly();
        }
    }

    public bool IsAvailable { get; private set; }

    public string? UnavailableReason { get; private set; }

    public bool IsLoaded
    {
        get
        {
            lock (_stateLock)
            {
                return _isLoaded;
            }
        }
    }

    public bool IsPlaying
    {
        get
        {
            lock (_stateLock)
            {
                return _isPlaying;
            }
        }
    }

    public TimeSpan Position
    {
        get
        {
            lock (_stateLock)
            {
                return _position;
            }
        }
    }

    public TimeSpan Duration
    {
        get
        {
            lock (_stateLock)
            {
                return _duration;
            }
        }
    }

    public bool IsMuted
    {
        get
        {
            lock (_stateLock)
            {
                return _isMuted;
            }
        }
    }

    public double Volume
    {
        get
        {
            lock (_stateLock)
            {
                return _volume;
            }
        }
    }

    public string? ErrorMessage
    {
        get
        {
            lock (_stateLock)
            {
                return _errorMessage ?? UnavailableReason;
            }
        }
    }

    public event EventHandler? StateChanged;

    public event EventHandler? TimeChanged;

    public event EventHandler<VideoFrameEventArgs>? FrameAvailable;

    public Task LoadAsync(VideoSource source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!IsAvailable)
        {
            return Task.CompletedTask;
        }

        return Task.Run(() => LoadCore(source, cancellationToken), cancellationToken);
    }

    public void Play()
    {
        if (!IsAvailable)
        {
            return;
        }

        MediaPlayer? player;
        Media? media;
        bool restart;
        lock (_stateLock)
        {
            if (_disposed || _mediaPlayer is null || _media is null)
            {
                return;
            }

            player = _mediaPlayer;
            media = _media;
            restart = _ended;
            _ended = false;
            _errorMessage = null;
            _isPlaying = true;
        }

        try
        {
            if (restart)
            {
                var targetPlayer = player;
                var targetMedia = media;
                Task.Run(() =>
                {
                    try
                    {
                        targetPlayer.Stop();
                        targetPlayer.Play(targetMedia);
                    }
                    catch
                    {
                        // Playback failures are surfaced through the EncounteredError event.
                    }
                });
            }
            else if (!_hasStarted)
            {
                _hasStarted = true;
                player.Play(media);
            }
            else
            {
                player.Play();
            }

            RaiseStateChanged();
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
    }

    public void Pause()
    {
        if (!IsAvailable)
        {
            return;
        }

        MediaPlayer? player;
        lock (_stateLock)
        {
            if (_disposed || _mediaPlayer is null)
            {
                return;
            }

            player = _mediaPlayer;
            _isPlaying = false;
        }

        try
        {
            player.SetPause(true);
            RaiseStateChanged();
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
    }

    public void TogglePlayPause()
    {
        if (IsPlaying)
        {
            Pause();
        }
        else
        {
            Play();
        }
    }

    public void Seek(TimeSpan position)
    {
        if (!IsAvailable)
        {
            return;
        }

        MediaPlayer? player;
        TimeSpan clamped;
        lock (_stateLock)
        {
            if (_disposed || _mediaPlayer is null)
            {
                return;
            }

            player = _mediaPlayer;
            var maximum = _duration > TimeSpan.Zero ? _duration : position;
            var minimum = TimeSpan.Zero;
            if (position < minimum)
            {
                position = minimum;
            }

            if (maximum > TimeSpan.Zero && position > maximum)
            {
                position = maximum;
            }

            clamped = position;
            _position = clamped;
            if (_ended && clamped < _duration)
            {
                _ended = false;
            }
        }

        try
        {
            player.Time = (long)Math.Max(0d, clamped.TotalMilliseconds);
        }
        catch
        {
            // Seeking is best effort; the next TimeChanged event restores the displayed position.
        }

        RaiseTimeChanged();
    }

    public void SetMuted(bool muted)
    {
        if (!IsAvailable)
        {
            return;
        }

        MediaPlayer? player;
        lock (_stateLock)
        {
            if (_disposed || _mediaPlayer is null)
            {
                return;
            }

            player = _mediaPlayer;
            _isMuted = muted;
        }

        try
        {
            player.Mute = muted;
            RaiseStateChanged();
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
    }

    public void SetVolume(double volume)
    {
        if (!IsAvailable)
        {
            return;
        }

        MediaPlayer? player;
        var clamped = double.IsFinite(volume) ? Math.Clamp(volume, 0d, 1d) : 0d;
        lock (_stateLock)
        {
            if (_disposed || _mediaPlayer is null)
            {
                return;
            }

            player = _mediaPlayer;
            _volume = clamped;
        }

        try
        {
            player.Volume = (int)Math.Round(clamped * 100d);
            RaiseStateChanged();
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
    }

    public void Dispose()
    {
        MediaPlayer? player;
        Media? media;
        LibVLC? libVlc;
        lock (_stateLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _isPlaying = false;
            _isLoaded = false;
            player = _mediaPlayer;
            media = _media;
            libVlc = _libVlc;
            _mediaPlayer = null;
            _media = null;
            _libVlc = null;
        }

        if (player is not null)
        {
            DetachEvents(player);
            try
            {
                player.Stop();
            }
            catch
            {
            }

            try
            {
                player.Dispose();
            }
            catch
            {
            }
        }

        try
        {
            media?.Dispose();
        }
        catch
        {
        }

        try
        {
            libVlc?.Dispose();
        }
        catch
        {
        }

        lock (_frameLock)
        {
            FreeFrameBufferLocked();
        }
    }

    private void LoadCore(VideoSource source, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            lock (_stateLock)
            {
                if (_disposed || _libVlc is null)
                {
                    return;
                }

                ResetPlayerLocked();
                var player = new MediaPlayer(_libVlc);
                try
                {
                    player.SetVideoFormatCallbacks(_videoFormatCallback, _videoCleanupCallback);
                    player.SetVideoCallbacks(_videoLockCallback, _videoUnlockCallback, _videoDisplayCallback);
                    AttachEvents(player);
                    Media media;
                    if (!string.IsNullOrWhiteSpace(source.LocalPath))
                    {
                        media = new Media(_libVlc, source.LocalPath, FromType.FromPath);
                    }
                    else
                    {
                        media = new Media(_libVlc, new Uri(source.Url));
                    }

                    _mediaPlayer = player;
                    _media = media;
                    _isLoaded = true;
                    _isPlaying = false;
                    _hasStarted = false;
                    _ended = false;
                    _position = TimeSpan.Zero;
                    _duration = TimeSpan.Zero;
                    _isMuted = false;
                    _volume = 1d;
                    _errorMessage = null;
                }
                catch
                {
                    DetachEvents(player);
                    try
                    {
                        player.Dispose();
                    }
                    catch
                    {
                    }

                    throw;
                }
            }

            RaiseStateChanged();
            RaiseTimeChanged();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
    }

    private void ResetPlayerLocked()
    {
        var player = _mediaPlayer;
        var media = _media;
        _mediaPlayer = null;
        _media = null;
        _isLoaded = false;
        _isPlaying = false;
        _hasStarted = false;
        _ended = false;
        if (player is not null)
        {
            DetachEvents(player);
            try
            {
                player.Stop();
            }
            catch
            {
            }

            try
            {
                player.Dispose();
            }
            catch
            {
            }
        }

        try
        {
            media?.Dispose();
        }
        catch
        {
        }
    }

    private void AttachEvents(MediaPlayer player)
    {
        player.Playing += OnPlaying;
        player.Paused += OnPaused;
        player.Stopped += OnStopped;
        player.EndReached += OnEndReached;
        player.EncounteredError += OnEncounteredError;
        player.TimeChanged += OnTimeChanged;
        player.LengthChanged += OnLengthChanged;
    }

    private void DetachEvents(MediaPlayer player)
    {
        player.Playing -= OnPlaying;
        player.Paused -= OnPaused;
        player.Stopped -= OnStopped;
        player.EndReached -= OnEndReached;
        player.EncounteredError -= OnEncounteredError;
        player.TimeChanged -= OnTimeChanged;
        player.LengthChanged -= OnLengthChanged;
    }

    private void OnPlaying(object? sender, EventArgs e)
    {
        lock (_stateLock)
        {
            if (_disposed)
            {
                return;
            }

            _isPlaying = true;
            _ended = false;
        }

        RaiseStateChanged();
    }

    private void OnPaused(object? sender, EventArgs e)
    {
        lock (_stateLock)
        {
            if (_disposed)
            {
                return;
            }

            _isPlaying = false;
        }

        RaiseStateChanged();
    }

    private void OnStopped(object? sender, EventArgs e)
    {
        lock (_stateLock)
        {
            if (_disposed)
            {
                return;
            }

            _isPlaying = false;
        }

        RaiseStateChanged();
    }

    private void OnEndReached(object? sender, EventArgs e)
    {
        lock (_stateLock)
        {
            if (_disposed)
            {
                return;
            }

            _isPlaying = false;
            _ended = true;
            if (_duration > TimeSpan.Zero)
            {
                _position = _duration;
            }
        }

        RaiseTimeChanged();
        RaiseStateChanged();
    }

    private void OnEncounteredError(object? sender, EventArgs e)
    {
        lock (_stateLock)
        {
            if (_disposed)
            {
                return;
            }

            _isPlaying = false;
            _errorMessage = "Video playback failed.";
        }

        RaiseStateChanged();
    }

    private void OnTimeChanged(object? sender, MediaPlayerTimeChangedEventArgs e)
    {
        lock (_stateLock)
        {
            if (_disposed)
            {
                return;
            }

            _position = TimeSpan.FromMilliseconds(Math.Max(0, e.Time));
        }

        RaiseTimeChanged();
    }

    private void OnLengthChanged(object? sender, MediaPlayerLengthChangedEventArgs e)
    {
        lock (_stateLock)
        {
            if (_disposed)
            {
                return;
            }

            _duration = TimeSpan.FromMilliseconds(Math.Max(0, e.Length));
        }

        RaiseStateChanged();
        RaiseTimeChanged();
    }

    private uint OnVideoFormat(
        ref IntPtr opaque,
        IntPtr chroma,
        ref uint width,
        ref uint height,
        ref uint pitches,
        ref uint lines)
    {
        try
        {
            if (_disposed || width == 0 || height == 0 || width > MaxVideoDimension || height > MaxVideoDimension)
            {
                return 0;
            }

            var fourcc = Encoding.ASCII.GetBytes("RV32");
            Marshal.Copy(fourcc, 0, chroma, fourcc.Length);
            var stride = (long)width * 4L;
            var size = stride * height;
            if (size <= 0 || size > int.MaxValue)
            {
                return 0;
            }

            lock (_frameLock)
            {
                FreeFrameBufferLocked();
                _frameBuffer = Marshal.AllocHGlobal((int)size);
                _frameWidth = (int)width;
                _frameHeight = (int)height;
                _frameSize = (int)size;
            }

            pitches = (uint)stride;
            lines = height;
            return 1;
        }
        catch
        {
            return 0;
        }
    }

    private void OnVideoCleanup(ref IntPtr opaque)
    {
        lock (_frameLock)
        {
            FreeFrameBufferLocked();
        }
    }

    private IntPtr OnVideoLock(IntPtr opaque, IntPtr planes)
    {
        lock (_frameLock)
        {
            if (_disposed || _frameBuffer == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }

            Marshal.WriteIntPtr(planes, 0, _frameBuffer);
            for (var plane = 1; plane < 4; plane++)
            {
                Marshal.WriteIntPtr(planes, plane * IntPtr.Size, IntPtr.Zero);
            }

            return _frameBuffer;
        }
    }

    private void OnVideoUnlock(IntPtr opaque, IntPtr picture, IntPtr planes)
    {
    }

    private void OnVideoDisplay(IntPtr opaque, IntPtr picture)
    {
        if (_disposed)
        {
            return;
        }

        int width;
        int height;
        byte[] copy;
        lock (_frameLock)
        {
            if (_disposed ||
                _frameBuffer == IntPtr.Zero ||
                picture != _frameBuffer ||
                _frameSize <= 0)
            {
                return;
            }

            width = _frameWidth;
            height = _frameHeight;
            copy = new byte[_frameSize];
            Marshal.Copy(_frameBuffer, copy, 0, _frameSize);
        }

        for (var alphaIndex = 3; alphaIndex < copy.Length; alphaIndex += 4)
        {
            copy[alphaIndex] = 255;
        }

        try
        {
            FrameAvailable?.Invoke(this, new VideoFrameEventArgs(width, height, copy));
        }
        catch
        {
            // Never let a frame consumer exception cross back into libvlc's native thread.
        }
    }

    private void FreeFrameBufferLocked()
    {
        if (_frameBuffer != IntPtr.Zero)
        {
            try
            {
                Marshal.FreeHGlobal(_frameBuffer);
            }
            catch
            {
            }

            _frameBuffer = IntPtr.Zero;
        }

        _frameWidth = 0;
        _frameHeight = 0;
        _frameSize = 0;
    }

    private void SetError(string? message)
    {
        lock (_stateLock)
        {
            if (_disposed)
            {
                return;
            }

            _isPlaying = false;
            _errorMessage = string.IsNullOrWhiteSpace(message) ? "Video playback failed." : message;
        }

        RaiseStateChanged();
    }

    private void RaiseStateChanged()
    {
        try
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
        }
    }

    private void RaiseTimeChanged()
    {
        try
        {
            TimeChanged?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
        }
    }

    private static bool TryInitializeNative(out string? error)
    {
        lock (NativeInitLock)
        {
            if (_nativeInitialized)
            {
                error = null;
                return true;
            }

            if (_nativeInitError is not null)
            {
                error = _nativeInitError;
                return false;
            }

            try
            {
                LibVLCSharp.Shared.Core.Initialize();
                _nativeInitialized = true;
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                _nativeInitError = ex.Message;
                error = _nativeInitError;
                return false;
            }
        }
    }

    private void DisposeNativeResourcesQuietly()
    {
        var player = _mediaPlayer;
        var media = _media;
        var libVlc = _libVlc;
        _mediaPlayer = null;
        _media = null;
        _libVlc = null;
        if (player is not null)
        {
            DetachEvents(player);
            try
            {
                player.Dispose();
            }
            catch
            {
            }
        }

        try
        {
            media?.Dispose();
        }
        catch
        {
        }

        try
        {
            libVlc?.Dispose();
        }
        catch
        {
        }

        lock (_frameLock)
        {
            FreeFrameBufferLocked();
        }
    }
}
