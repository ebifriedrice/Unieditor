using Unieditor.Avalonia.Controls;

namespace Unieditor.Avalonia.Tests;

internal sealed class FakeLongPressScheduler : ILongPressScheduler
{
    private Action? _callback;

    public int ScheduleCount { get; private set; }

    public TimeSpan? LastDelay { get; private set; }

    public bool HasPending => _callback is not null;

    public IDisposable Schedule(TimeSpan delay, Action callback)
    {
        ScheduleCount++;
        LastDelay = delay;
        _callback = callback;
        return new Subscription(this, callback);
    }

    public void Fire()
    {
        var callback = _callback;
        _callback = null;
        callback?.Invoke();
    }

    private void Cancel(Action callback)
    {
        if (ReferenceEquals(_callback, callback))
        {
            _callback = null;
        }
    }

    private sealed class Subscription : IDisposable
    {
        private readonly FakeLongPressScheduler _owner;
        private readonly Action _callback;
        private bool _disposed;

        public Subscription(FakeLongPressScheduler owner, Action callback)
        {
            _owner = owner;
            _callback = callback;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _owner.Cancel(_callback);
        }
    }
}
