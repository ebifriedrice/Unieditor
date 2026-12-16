using Avalonia.Threading;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// One-shot timer used by <see cref="AnimatedImageControl"/> to advance frames. Each tick
/// schedules the next frame with that frame's own duration, so variable frame delays are
/// preserved. Tests inject a deterministic implementation to step frames without sleeping.
/// </summary>
internal interface IImageAnimationScheduler
{
    IDisposable Schedule(TimeSpan interval, Action callback);
}

internal sealed class DispatcherImageAnimationScheduler : IImageAnimationScheduler
{
    public IDisposable Schedule(TimeSpan interval, Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var timer = new DispatcherTimer { Interval = interval > TimeSpan.Zero ? interval : TimeSpan.FromMilliseconds(1) };
        var subscription = new Subscription(timer, callback);
        timer.Tick += subscription.OnTick;
        timer.Start();
        return subscription;
    }

    private sealed class Subscription : IDisposable
    {
        private readonly DispatcherTimer _timer;
        private readonly Action _callback;
        private bool _disposed;

        public Subscription(DispatcherTimer timer, Action callback)
        {
            _timer = timer;
            _callback = callback;
        }

        public void OnTick(object? sender, EventArgs e)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _timer.Tick -= OnTick;
            _timer.Stop();
            _callback();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _timer.Tick -= OnTick;
            _timer.Stop();
        }
    }
}
