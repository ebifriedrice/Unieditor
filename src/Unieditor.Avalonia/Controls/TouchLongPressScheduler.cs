using Avalonia.Threading;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Delays touch long-press recognition. Tests inject a deterministic scheduler so they can
/// fire or dispose the pending callback without real sleeps; the default runtime scheduler
/// posts a <see cref="DispatcherTimer"/> callback on the UI thread.
/// </summary>
internal interface ILongPressScheduler
{
    IDisposable Schedule(TimeSpan delay, Action callback);
}

internal sealed class DispatcherLongPressScheduler : ILongPressScheduler
{
    public IDisposable Schedule(TimeSpan delay, Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var timer = new DispatcherTimer { Interval = delay };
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

            Dispose();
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
