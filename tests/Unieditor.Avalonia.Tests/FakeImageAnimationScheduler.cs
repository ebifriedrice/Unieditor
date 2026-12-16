using Unieditor.Avalonia.Controls;

namespace Unieditor.Avalonia.Tests;

internal sealed class FakeImageAnimationScheduler : IImageAnimationScheduler
{
    private Action? _pending;
    private TimeSpan _pendingInterval;

    public int ScheduleCount { get; private set; }

    public int FireCount { get; private set; }

    public int ActiveCount { get; private set; }

    public bool HasPending => _pending is not null;

    public TimeSpan LastInterval { get; private set; }

    public TimeSpan? PendingInterval => _pending is null ? null : _pendingInterval;

    public IDisposable Schedule(TimeSpan interval, Action callback)
    {
        ScheduleCount++;
        LastInterval = interval;
        _pending = callback;
        _pendingInterval = interval;
        ActiveCount++;
        return new Subscription(this, callback);
    }

    public bool FireNext()
    {
        var callback = _pending;
        if (callback is null)
        {
            return false;
        }

        _pending = null;
        FireCount++;
        callback();
        return true;
    }

    private void Cancel(Action callback)
    {
        if (ReferenceEquals(_pending, callback))
        {
            _pending = null;
        }

        ActiveCount = Math.Max(0, ActiveCount - 1);
    }

    private sealed class Subscription : IDisposable
    {
        private readonly FakeImageAnimationScheduler _owner;
        private readonly Action _callback;
        private bool _disposed;

        public Subscription(FakeImageAnimationScheduler owner, Action callback)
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
