#pragma warning disable xUnit1051
using Unieditor.Avalonia.Services;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class VideoPlaybackBackendTests
{
    [Fact]
    public async Task UnavailableBackendReportsReasonAndIgnoresLifecycleCalls()
    {
        var backend = new UnavailableVideoPlaybackBackend();
        try
        {
            Assert.False(backend.IsAvailable);
            Assert.Equal(UnavailableVideoPlaybackBackend.DefaultReason, backend.UnavailableReason);
            Assert.False(backend.IsLoaded);
            Assert.False(backend.IsPlaying);
            Assert.Equal(TimeSpan.Zero, backend.Position);
            Assert.Equal(TimeSpan.Zero, backend.Duration);
            Assert.False(backend.IsMuted);
            Assert.Equal(0d, backend.Volume);
            Assert.Equal(UnavailableVideoPlaybackBackend.DefaultReason, backend.ErrorMessage);

            backend.StateChanged += (_, _) => Assert.Fail("unavailable backend raised state");
            backend.TimeChanged += (_, _) => Assert.Fail("unavailable backend raised time");
            backend.FrameAvailable += (_, _) => Assert.Fail("unavailable backend raised frame");

            await backend.LoadAsync(new VideoSource("https://example.com/clip.mp4", null));
            backend.Play();
            backend.Pause();
            backend.TogglePlayPause();
            backend.Seek(TimeSpan.FromSeconds(1));
            backend.SetMuted(true);
            backend.SetVolume(0.5);

            Assert.False(backend.IsAvailable);
            backend.Dispose();
            backend.Dispose();
        }
        finally
        {
            backend.Dispose();
        }

        var custom = new UnavailableVideoPlaybackBackend("No codec pack");
        Assert.Equal("No codec pack", custom.UnavailableReason);
        custom.Dispose();
    }

    [Fact]
    public void FactoryReturnsOverrideFakeAndFallsBackWhenFactoryThrowsOrReturnsNull()
    {
        var fake = new StubBackend();
        try
        {
            VideoPlaybackBackendFactory.Override = () => fake;
            Assert.Same(fake, VideoPlaybackBackendFactory.Create());

            VideoPlaybackBackendFactory.Override = () => throw new InvalidOperationException("boom");
            var failed = VideoPlaybackBackendFactory.Create();
            Assert.False(failed.IsAvailable);
            Assert.Equal(UnavailableVideoPlaybackBackend.DefaultReason, failed.UnavailableReason);
            failed.Dispose();

            VideoPlaybackBackendFactory.Override = () => null!;
            var nullBackend = VideoPlaybackBackendFactory.Create();
            Assert.False(nullBackend.IsAvailable);
            nullBackend.Dispose();
        }
        finally
        {
            VideoPlaybackBackendFactory.Override = null;
        }
    }

    [Fact]
    public async Task ProdFactoryConstructsGuardedlyAndDisposesCleanly()
    {
        VideoPlaybackBackendFactory.Override = null;
        var backend = VideoPlaybackBackendFactory.Create();
        try
        {
            Assert.NotNull(backend);
            if (!backend.IsAvailable)
            {
                Assert.False(string.IsNullOrWhiteSpace(backend.UnavailableReason));
            }

            await backend.LoadAsync(new VideoSource("file:///nonexistent/clip.mp4", "/nonexistent/clip.mp4"));
            backend.Play();
            backend.Pause();
            backend.Seek(TimeSpan.FromMilliseconds(250));
            backend.SetMuted(true);
            backend.SetVolume(0.25);
        }
        finally
        {
            backend.Dispose();
        }

        using var direct = new LibVlcVideoPlaybackBackend();
        if (!direct.IsAvailable)
        {
            Assert.Equal(UnavailableVideoPlaybackBackend.DefaultReason, direct.UnavailableReason);
            Assert.NotNull(direct.ErrorMessage);
        }
    }

    private sealed class StubBackend : IVideoPlaybackBackend
    {
        public bool IsAvailable => true;
        public string? UnavailableReason => null;
        public bool IsLoaded => false;
        public bool IsPlaying => false;
        public TimeSpan Position => TimeSpan.Zero;
        public TimeSpan Duration => TimeSpan.Zero;
        public bool IsMuted => false;
        public double Volume => 1;
        public string? ErrorMessage => null;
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

        public Task LoadAsync(VideoSource source, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Play() { }
        public void Pause() { }
        public void TogglePlayPause() { }
        public void Seek(TimeSpan position) { }
        public void SetMuted(bool muted) { }
        public void SetVolume(double volume) { }
        public void Dispose() { }
    }
}
