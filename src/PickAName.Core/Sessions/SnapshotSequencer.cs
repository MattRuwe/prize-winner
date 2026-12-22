namespace PickAName.Core.Sessions;

/// <summary>
/// Puts a viewer's snapshots in order (plan A7; pre-build review M1). Changes are delivered after the
/// store's lock is released, so two can reach a tab in either order. Each snapshot is the whole state,
/// so dropping one older than what is on screen loses nothing; and once the session has ended, nothing
/// re-renders it. One per host screen or entrant view; callbacks may arrive on any thread.
/// </summary>
public sealed class SnapshotSequencer
{
    private readonly Lock _gate = new();
    private long _lastVersion;
    private bool _ended;

    /// <summary>True when this snapshot is newer than every one accepted so far and the session hasn't ended.</summary>
    public bool Accept(RaffleSessionSnapshot snapshot) => Accept(snapshot.Version);

    /// <summary>
    /// The same rule by version alone, for an entrant view's <see cref="EntryState"/> (CAP-04 plan A7).
    /// </summary>
    public bool Accept(long version)
    {
        lock (_gate)
        {
            if (_ended || version <= _lastVersion)
            {
                return false;
            }

            _lastVersion = version;
            return true;
        }
    }

    /// <summary>True the first time only: the end is terminal (plan A7).</summary>
    public bool AcceptEnded()
    {
        lock (_gate)
        {
            if (_ended)
            {
                return false;
            }

            _ended = true;
            return true;
        }
    }

    public bool IsEnded
    {
        get
        {
            lock (_gate)
            {
                return _ended;
            }
        }
    }
}
