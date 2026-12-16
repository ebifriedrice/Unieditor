using Avalonia.Threading;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Drives the recurring caret blink phase while an editor surface is focused and editable.
/// The subscription invokes <paramref name="callback"/> once per interval until disposed.
/// Tests inject a deterministic scheduler so they can advance blink phases without real
/// sleeps; the default runtime scheduler runs a <see cref="DispatcherTimer"/> on the UI
/// thread.
/// </summary>
internal interface ICaretBlinkScheduler
{
    IDisposable Schedule(TimeSpan interval, Action callback);
}

internal sealed class DispatcherCaretBlinkScheduler : ICaretBlinkScheduler
{
    public IDisposable Schedule(TimeSpan interval, Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var timer = new DispatcherTimer { Interval = interval };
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
            if (!_disposed)
            {
                _callback();
            }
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
