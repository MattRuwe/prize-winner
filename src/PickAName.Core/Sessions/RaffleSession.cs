namespace PickAName.Core.Sessions;

/// <summary>
/// Why a session ended (data entity RaffleSession.endReason). Restart is in the spec but is never
/// raised: when the process restarts, nothing is left to raise it (CAP-03-BR-10).
/// </summary>
public enum EndReason
{
    HostEnded,
    Replaced,
    Expired,
}

/// <summary>
/// One live session's mutable state (data entity RaffleSession; plan A1, A16). Every field is read
/// and changed only while holding <see cref="RaffleSessionStore.Gate"/>. Readers outside the lock get a
/// <see cref="RaffleSessionSnapshot"/>.
/// </summary>
internal sealed class RaffleSession
{
    public required string Id { get; init; }

    /// <summary>Trimmed; null when blank (CAP-03-BR-01).</summary>
    public required string? Name { get; init; }

    /// <summary>Fixed at creation: there is no setter (CAP-03-BR-02).</summary>
    public required bool KeepDisconnectedEntrants { get; init; }

    /// <summary>SHA-256 of the host browser's credential (CAP-03-BR-03, PR-SEC-10).</summary>
    public required string HostCredentialHash { get; init; }

    public required string JoinLink { get; init; }

    /// <summary>
    /// The circuits whose tab shows this session's host screen, and whether each is connected now
    /// (CAP-03-BR-05, plan A8).
    /// </summary>
    public Dictionary<string, bool> HostCircuits { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// A <see cref="TimeProvider.GetTimestamp"/> value, not a clock time, so a clock change can't move
    /// the deadline (CAP-03-BR-05, PR-DATA-07). Set at creation (no host tab attached yet), cleared
    /// when a host tab attaches or reconnects, set again when the last one leaves or drops.
    /// </summary>
    public long? HostAbsentSince { get; set; }

    public List<Entrant> Entrants { get; } = [];

    public List<Win> Wins { get; } = [];

    /// <summary>
    /// The draw pool's round (CAP-05 keeps the old site's "no repeat until everyone has won"): a win
    /// in an earlier round doesn't keep anyone out of this one. Always 1 until CAP-05.
    /// </summary>
    public int PoolRound { get; set; } = 1;

    /// <summary>Raised by every change a viewer can see, so tabs can drop stale snapshots (plan A7).</summary>
    public long Version { get; set; } = 1;

    public List<SessionSubscriber> Subscribers { get; } = [];

    /// <summary>True while at least one attached host tab is connected.</summary>
    public bool HasConnectedHostTab => HostCircuits.ContainsValue(true);

    public RaffleSessionSnapshot ToSnapshot() => new(
        Id,
        Name,
        KeepDisconnectedEntrants,
        JoinLink,
        Version,
        Entrants.Select(e => new EntrantSnapshot(e.EntrantId, e.Name, e.IsConnected)).ToArray(),
        Wins.Count,
        Reveal: null);
}

/// <summary>
/// An entrant (CAP-04 adds its rules; plan A16). Shaped now so CAP-04 and CAP-05 don't have to
/// reshape it (pre-build review m11): a device credential hash for reclaiming an entry from the same
/// phone, and when it disconnected, for the keep-disconnected setting.
/// </summary>
internal sealed class Entrant
{
    public required string EntrantId { get; init; }

    public required string Name { get; init; }

    /// <summary>SHA-256 of the entrant device's credential, when CAP-04 gives one; never shown.</summary>
    public string? DeviceCredentialHash { get; init; }

    public bool IsConnected { get; set; } = true;

    /// <summary>A <see cref="TimeProvider.GetTimestamp"/> value while disconnected; null while connected.</summary>
    public long? DisconnectedSince { get; set; }
}

/// <summary>A win (CAP-05), tagged with the pool round it was drawn in.</summary>
internal sealed record Win(string EntrantId, DateTimeOffset WonAt, int PoolRound);

/// <summary>Someone watching a session. <c>OnChanged</c> is null for an ended-only subscription (plan A7, m10).</summary>
internal sealed record SessionSubscriber(Action<RaffleSessionSnapshot>? OnChanged, Action<SessionEnded> OnEnded);

/// <summary>
/// An immutable copy of a session at one <see cref="Version"/> (plan A7). Each one is the whole
/// state, so a viewer that skips a stale one loses nothing.
/// </summary>
public sealed record RaffleSessionSnapshot(
    string SessionId,
    string? Name,
    bool KeepDisconnectedEntrants,
    string JoinLink,
    long Version,
    IReadOnlyList<EntrantSnapshot> Entrants,
    int WinCount,
    WinnerReveal? Reveal)
{
    public int EntrantCount => Entrants.Count;

    public IReadOnlyList<string> EntrantNames { get; } = Entrants.Select(e => e.Name).ToArray();
}

/// <summary>An entrant as a viewer sees it: never the device credential.</summary>
public sealed record EntrantSnapshot(string EntrantId, string Name, bool IsConnected);

/// <summary>
/// Room for CAP-05's winner reveal (who, and when the reveal started), so every host tab can show the
/// same reveal. Always null until CAP-05 (pre-build review m11).
/// </summary>
public sealed record WinnerReveal(string EntrantId, string Name, DateTimeOffset StartedAt);

/// <summary>A session ended. <see cref="Version"/> is its final version (plan A7).</summary>
public sealed record SessionEnded(string SessionId, EndReason Reason, long Version);
