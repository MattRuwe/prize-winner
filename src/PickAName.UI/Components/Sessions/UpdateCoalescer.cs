namespace PickAName.UI.Components.Sessions;

/// <summary>
/// Sends at most one update per window, carrying the latest value (plan A7; CAP-03-BR-09, PR-OPS-12).
/// The first change after a quiet spell starts the window; changes inside it replace the pending value;
/// when the window ends, the latest value is sent once. So a burst of 500 joins sends one name list, and
/// a lone change is sent within the window (250 ms on the host screen, well inside BR-09's 2 seconds).
/// Thread-safe: session changes arrive on any thread.
/// </summary>
public sealed class UpdateCoalescer<T> : IDisposable
{
    private readonly Lock _gate = new();
    private readonly ITimer _timer;
    private readonly TimeSpan _window;
    private readonly Action<T> _send;
    private bool _pending;
    private bool _disposed;
    private T _latest = default!;

    public UpdateCoalescer(TimeProvider time, TimeSpan window, Action<T> send)
    {
        _window = window;
        _send = send;
        _timer = time.CreateTimer(_ => Flush(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>A new value; it is sent when the current window ends.</summary>
    public void Post(T value)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _latest = value;
            if (!_pending)
            {
                _pending = true;
                _timer.Change(_window, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private void Flush()
    {
        T value;
        lock (_gate)
        {
            if (_disposed || !_pending)
            {
                return;
            }

            _pending = false;
            value = _latest;
        }

        _send(value);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
        }

        _timer.Dispose();
    }
}
