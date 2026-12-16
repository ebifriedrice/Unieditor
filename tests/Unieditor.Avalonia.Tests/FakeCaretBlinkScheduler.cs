using Unieditor.Avalonia.Controls;

namespace Unieditor.Avalonia.Tests;

internal sealed class FakeCaretBlinkScheduler : ICaretBlinkScheduler
{
    private Action? _callback;

    public int ScheduleCount { get; private set; }

    public int TickCount { get; private set; }

    public TimeSpan? LastInterval { get; private set; }

    public bool IsRunning => _callback is not null;

    public IDisposable Schedule(TimeSpan interval, Action callback)
    {
        ScheduleCount++;
        LastInterval = interval;
        _callback = callback;
        return new Subscription(this, callback);
    }

    public bool FireTick()
    {
        var callback = _callback;
        if (callback is null)
        {
            return false;
        }

        TickCount++;
        callback();
        return true;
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
        private readonly FakeCaretBlinkScheduler _owner;
        private readonly Action _callback;
        private bool _disposed;

        public Subscription(FakeCaretBlinkScheduler owner, Action callback)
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
