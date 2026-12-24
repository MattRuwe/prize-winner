namespace PickAName.Core.Sessions;

/// <summary>
/// Wrong join codes per internet connection (data entity WrongCodeCount, CAP-04-BR-16; join-code plan
/// A4). <see cref="RaffleSessionStore"/> owns it and it is used only under the store's lock, so a check
/// and the count that follows can't interleave with another try. Times are
/// <see cref="TimeProvider.GetTimestamp"/> values (PR-DATA-07), and so is the window's length.
/// </summary>
internal sealed class WrongCodeCounter
{
    private readonly Dictionary<string, Connection> _byKey = new(StringComparer.Ordinal);

    /// <summary>How many connections have anything counted, for tests.</summary>
    public int Count => _byKey.Count;

    /// <summary>
    /// Whether the connection has to wait. A wait that is over goes with its count, so the count starts
    /// again from zero.
    /// </summary>
    public bool IsWaiting(string connectionKey, long now)
    {
        if (!_byKey.TryGetValue(connectionKey, out var connection) || connection.WaitEndsAt is not { } endsAt)
        {
            return false;
        }

        if (now < endsAt)
        {
            return true;
        }

        _byKey.Remove(connectionKey);
        return false;
    }

    /// <summary>
    /// Counts one wrong code from a connection that isn't waiting. The one that reaches the limit
    /// (CAP-04-CFG-03) within the window (CAP-04-CFG-04) starts a wait as long as the window.
    /// </summary>
    public void Add(string connectionKey, long now, int limit, long window)
    {
        if (!_byKey.TryGetValue(connectionKey, out var connection))
        {
            _byKey.Add(connectionKey, connection = new Connection());
        }

        connection.DropOld(now, window);
        connection.Times.Enqueue(now);
        if (connection.Times.Count >= limit)
        {
            connection.WaitEndsAt = now + window;
        }
    }

    /// <summary>
    /// The sweep (plan A4): forgets every connection whose wait is over or whose wrong codes are all too old
    /// to count, so an address isn't kept longer than it matters (PR-SEC-12).
    /// </summary>
    public void DropOutOfDate(long now, long window)
    {
        foreach (var (key, connection) in _byKey.ToArray())
        {
            if (connection.WaitEndsAt is { } endsAt)
            {
                if (now >= endsAt)
                {
                    _byKey.Remove(key);
                }

                continue;
            }

            connection.DropOld(now, window);
            if (connection.Times.Count == 0)
            {
                _byKey.Remove(key);
            }
        }
    }

    public void Clear() => _byKey.Clear();

    private sealed class Connection
    {
        /// <summary>When each wrong code was tried, oldest first; never more than the limit.</summary>
        public Queue<long> Times { get; } = new();

        public long? WaitEndsAt { get; set; }

        /// <summary>A wrong code exactly one window old no longer counts.</summary>
        public void DropOld(long now, long window)
        {
            while (Times.TryPeek(out var oldest) && now - oldest >= window)
            {
                Times.Dequeue();
            }
        }
    }
}
