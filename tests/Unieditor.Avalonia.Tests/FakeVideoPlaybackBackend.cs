using Unieditor.Avalonia.Services;

namespace Unieditor.Avalonia.Tests;

internal sealed class FakeVideoPlaybackBackend : IVideoPlaybackBackend
{
    private bool _isLoaded;
    private bool _isPlaying;
    private bool _isMuted;
    private double _volume = 1d;

    public bool IsAvailable { get; set; } = true;

    public string? UnavailableReason { get; set; }

    public bool IsLoaded => _isLoaded;

    public bool IsPlaying => _isPlaying;

    public TimeSpan Position { get; set; }

    public TimeSpan Duration { get; set; } = TimeSpan.FromSeconds(3);

    public bool IsMuted => _isMuted;

    public double Volume => _volume;

    public string? ErrorMessage { get; set; }

    public VideoSource? LoadedSource { get; private set; }

    public TaskCompletionSource<bool>? LoadGate { get; set; }

    public Exception? LoadException { get; set; }

    public int LoadCount { get; private set; }

    public int PlayCount { get; private set; }

    public int PauseCount { get; private set; }

    public int ToggleCount { get; private set; }

    public int SeekCount { get; private set; }

    public int MuteSetCount { get; private set; }

    public int VolumeSetCount { get; private set; }

    public int DisposeCount { get; private set; }

    public List<TimeSpan> SeekPositions { get; } = [];

    public event EventHandler? StateChanged;

    public event EventHandler? TimeChanged;

    public event EventHandler<VideoFrameEventArgs>? FrameAvailable;

    public async Task LoadAsync(VideoSource source, CancellationToken cancellationToken = default)
    {
        LoadCount++;
        LoadedSource = source;
        if (LoadGate is not null)
        {
            await LoadGate.Task;
        }

        if (LoadException is not null)
        {
            ErrorMessage = "Video could not be loaded.";
            throw LoadException;
        }

        _isLoaded = true;
        _isPlaying = false;
        Position = TimeSpan.Zero;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Play()
    {
        PlayCount++;
        if (!IsAvailable || LoadException is not null)
        {
            return;
        }

        _isPlaying = true;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Pause()
    {
        PauseCount++;
        _isPlaying = false;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void TogglePlayPause()
    {
        ToggleCount++;
        if (_isPlaying)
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
        SeekCount++;
        SeekPositions.Add(position);
        var clamped = position < TimeSpan.Zero ? TimeSpan.Zero : position;
        if (Duration > TimeSpan.Zero && clamped > Duration)
        {
            clamped = Duration;
        }

        Position = clamped;
        TimeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetMuted(bool muted)
    {
        MuteSetCount++;
        _isMuted = muted;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetVolume(double volume)
    {
        VolumeSetCount++;
        _volume = Math.Clamp(volume, 0d, 1d);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RaiseTimeChanged()
    {
        TimeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RaiseStateChanged()
    {
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RaiseFrame(int width, int height, byte[] pixels)
    {
        FrameAvailable?.Invoke(this, new VideoFrameEventArgs(width, height, pixels));
    }

    public void RaiseEnded()
    {
        _isPlaying = false;
        if (Duration > TimeSpan.Zero)
        {
            Position = Duration;
        }

        TimeChanged?.Invoke(this, EventArgs.Empty);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        DisposeCount++;
        _isPlaying = false;
    }
}
