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

    /// <summary>Fixed at creation: there is no setter (CAP-07-BR-04).</summary>
    public required SessionLook Look { get; init; }

    /// <summary>SHA-256 of the host browser's credential (CAP-03-BR-03, PR-SEC-10).</summary>
    public required string HostCredentialHash { get; init; }

    public required string JoinLink { get; init; }

    /// <summary>Data entity joinCode: 6 digits, fixed for the session's life (CAP-03-BR-15, AC-03-38).</summary>
    public required string JoinCode { get; init; }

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

    /// <summary>Current entrants in join order (CAP-04-UC-01).</summary>
    public List<Entrant> Entrants { get; } = [];

    /// <summary>
    /// Current entrants by name key (CAP-04-CALC-01 step 6, BR-02) and by device key (CAP-04-BR-03),
    /// changed in the same step as <see cref="Entrants"/>, so a removal frees the name and the device
    /// together (plan A4).
    /// </summary>
    public Dictionary<string, Entrant> EntrantsByNameKey { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, Entrant> EntrantsByDeviceKey { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Why each device without an entry is out, by device key, until it enters again or the session ends
    /// (CAP-04-BR-07, CAP-06-BR-06 to BR-08; manage-entrants plan A2). The entries whose cause is Blocked
    /// are the session's blocks; there is no second record that could disagree.
    /// </summary>
    public Dictionary<string, RemovedEntry> RemovedEntries { get; } = new(StringComparer.Ordinal);

    /// <summary>The last block sequence handed out: orders the Blocked list (data entity BlockedDevice.blockedAt).</summary>
    public long LastBlockSequence { get; set; }

    /// <summary>
    /// The tabs of blocked devices waiting to hear of an unblock, by device key (CAP-06-UC-02 step 4;
    /// manage-entrants plan A6).
    /// </summary>
    public Dictionary<string, List<BlockWatcher>> BlockWatchers { get; } = new(StringComparer.Ordinal);

    /// <summary>The last entrant sequence handed out: join order (plan A4).</summary>
    public long LastEntrantSequence { get; set; }

    /// <summary>
    /// Every win of a current entrant, landed or still revealing (data entity Win, CAP-05). A removed
    /// entrant's wins go with them (CAP-05-BR-11); the rest go with the session (CAP-03-BR-06).
    /// </summary>
    public List<Win> Wins { get; } = [];

    /// <summary>
    /// The draw pool's round, the spec's currentRound (CAP-05-CALC-01 step 3, plan A9): a win in an
    /// earlier round doesn't keep anyone out of this one. Starts at 1.
    /// </summary>
    public int PoolRound { get; set; } = 1;

    /// <summary>The last draw number handed out (data entity Win.drawNumber); 0 before the first draw.</summary>
    public int DrawCount { get; set; }

    /// <summary>CAP-05 RaffleSession.drawState: Revealing from the press until the landing (plan A10).</summary>
    public DrawState DrawState { get; set; } = DrawState.Ready;

    /// <summary>
    /// While Revealing: when the reveal lands, as a <see cref="TimeProvider.GetTimestamp"/> value
    /// (CAP-05-BR-07, PR-DATA-07). Null while Ready.
    /// </summary>
    public long? RevealEndsAt { get; set; }

    /// <summary>
    /// CAP-05 RaffleSession.shownWin: the landed win the overlay shows; null before the first landing,
    /// from the next press, and after its entrant is removed (CAP-05-UC-03 step 2).
    /// </summary>
    public string? ShownWinId { get; set; }

    /// <summary>The one-shot landing timer while Revealing (plan A10).</summary>
    public ITimer? LandingTimer { get; set; }

    /// <summary>
    /// The draw whose landing started the post-landing lockout now in force (CAP-05-BR-13); null when
    /// none is. Set at the landing, cleared only by the unlock timer's callback, a removal of the shown
    /// winner or the session's end, so <c>CanDraw</c> never reads the clock (pre-build review Phase 3, M1).
    /// </summary>
    public int? LockoutDrawNumber { get; set; }

    /// <summary>
    /// CAP-05 RaffleSession.showWinnerLockedUntil as a timestamp, for the Development test endpoint
    /// only: nothing decides by it (pre-build review Phase 3, M1).
    /// </summary>
    public long? LockedUntil { get; set; }

    /// <summary>The one-shot unlock timer while the lockout is in force (plan A10).</summary>
    public ITimer? UnlockTimer { get; set; }

    /// <summary>
    /// Data entity RaffleSession.qrEnlarged: which view every host tab shows, the enlarged QR view (true)
    /// or the standard view (false). A new session starts enlarged (CAP-03-BR-13, DEC-18); only the host
    /// changes it (CAP-03-UC-05; big-qr plan A1).
    /// </summary>
    public bool QrEnlarged { get; set; } = true;

    /// <summary>
    /// CAP-05-BR-06: at least one current entrant, Ready, the post-landing lockout over (BR-13), and the
    /// standard view (CAP-03-BR-14; big-qr plan A3).
    /// </summary>
    public bool CanDraw => Entrants.Count > 0 && DrawState == DrawState.Ready && LockoutDrawNumber is null && !QrEnlarged;

    /// <summary>CAP-03-AE-02, AE-03 and the snapshot's winCount: wins whose reveal landed (plan A14).</summary>
    public int LandedWinCount => Wins.Count(w => w.Landed);

    /// <summary>Raised by every change a viewer can see, so tabs can drop stale snapshots (plan A7).</summary>
    public long Version { get; set; } = 1;

    public List<SessionSubscriber> Subscribers { get; } = [];

    /// <summary>True while at least one attached host tab is connected.</summary>
    public bool HasConnectedHostTab => HostCircuits.ContainsValue(true);

    public RaffleSessionSnapshot ToSnapshot()
    {
        // CAP-06-BR-02, CAP-05-BR-07: landed wins only. One set per snapshot, not a search per entrant: a
        // snapshot is built on every join, with up to 500 entrants (manage-entrants plan A7).
        var winners = Wins.Where(w => w.Landed).Select(w => w.EntrantId).ToHashSet(StringComparer.Ordinal);
        return new RaffleSessionSnapshot(
            Id,
            Name,
            KeepDisconnectedEntrants,
            JoinLink,
            JoinCode,
            Version,
            Entrants.Select(e => new EntrantSnapshot(e.EntrantId, e.Name, e.IsConnected, winners.Contains(e.EntrantId))).ToArray(),
            LandedWinCount,
            DrawViewLocked(),
            QrEnlarged,
            // CAP-06-UC-02 step 1: most recently blocked first.
            RemovedEntries.Values
                .Where(r => r.Cause == RemovalCause.Blocked)
                .OrderByDescending(r => r.BlockSequence)
                .Select(r => new BlockedPerson(r.BlockId!, r.Name))
                .ToArray(),
            Look);
    }

    /// <summary>
    /// Plan A10: what the host tabs show of the draw. The winner's name is in it only once landed
    /// (CAP-05-BR-07).
    /// </summary>
    private DrawView DrawViewLocked()
    {
        var shown = ShownWinId is null ? null : Wins.Find(w => w.WinId == ShownWinId);
        var shownName = shown is null ? null : Entrants.Find(e => e.EntrantId == shown.EntrantId)?.Name;

        // CAP-05-BR-05: the notice shows only while no reveal is playing.
        var everyoneHasWon = DrawState == DrawState.Ready
            && DrawPool.EveryoneHasWon(Entrants.Select(e => e.EntrantId).ToArray(), Wins.Select(w => w.ToPoolWin()), PoolRound);
        return new DrawView(DrawState, DrawCount, RevealEndsAt, shownName, CanDraw, everyoneHasWon);
    }
}

/// <summary>
/// An entrant (data entity Entrant, CAP-04; plan A4 to A6). Read and changed only under the store's
/// lock.
/// </summary>
internal sealed class Entrant
{
    /// <summary>A GUID, never shown.</summary>
    public required string EntrantId { get; init; }

    /// <summary>Prepared per CAP-04-CALC-01 steps 1 to 5, as typed.</summary>
    public required string Name { get; init; }

    /// <summary>CAP-04-CALC-01 step 6.</summary>
    public required string NameKey { get; init; }

    /// <summary>Per-session hash of the device's credential (plan A2); never shown.</summary>
    public required string DeviceEntryKey { get; init; }

    /// <summary>Join order within the session.</summary>
    public required long Sequence { get; init; }

    public required DateTimeOffset JoinedAt { get; init; }

    /// <summary>
    /// Connected while any attached tab's circuit is connected (CAP-04 Entrant state transitions,
    /// plan A5).
    /// </summary>
    public bool IsConnected { get; set; } = true;

    /// <summary>A <see cref="TimeProvider.GetTimestamp"/> value while disconnected; null while connected.</summary>
    public long? DisconnectedSince { get; set; }

    /// <summary>The circuits of tabs showing this entry, and whether each is connected now (plan A5).</summary>
    public Dictionary<string, bool> Circuits { get; } = new(StringComparer.Ordinal);

    /// <summary>One subscriber per attached circuit (plan A7, pre-build review m5).</summary>
    public Dictionary<string, EntrySubscriber> Subscribers { get; } = new(StringComparer.Ordinal);

    /// <summary>The one-shot removal timer while disconnected in a keep-off session (CAP-04-BR-06, plan A6).</summary>
    public ITimer? RemovalTimer { get; set; }

    /// <summary>Bumped by every disconnect and reconnect, so a stale timer does nothing (plan A6).</summary>
    public long DisconnectGeneration { get; set; }
}

/// <summary>
/// A device whose entry was removed, and why (manage-entrants plan A2). The name is the entry's, as shown.
/// The block id and sequence are set only while the cause is Blocked (data entity BlockedDevice, CAP-06).
/// </summary>
internal sealed record RemovedEntry(string Name, RemovalCause Cause, string? BlockId = null, long BlockSequence = 0);

/// <summary>A blocked device's tab, told once when the host unblocks the device (manage-entrants plan A6).</summary>
internal sealed record BlockWatcher(Action OnUnblocked);

/// <summary>An entrant's phone: its own changes and the end only (plan A7).</summary>
internal sealed record EntrySubscriber(Action<EntryState> OnChanged, Action<SessionEnded> OnEnded);

/// <summary>
/// A win (data entity Win, CAP-05; plan A10). Read and changed only under the store's lock. Times are
/// <see cref="TimeProvider.GetTimestamp"/> values, never wall-clock times (PR-DATA-07).
/// </summary>
internal sealed class Win
{
    /// <summary>A GUID, never shown.</summary>
    public required string WinId { get; init; }

    public required string EntrantId { get; init; }

    /// <summary>The spec's roundNumber: the session's pool round when drawn.</summary>
    public required int PoolRound { get; init; }

    public required int DrawNumber { get; init; }

    /// <summary>The press (Win.drawnAt), as a timestamp.</summary>
    public required long DrawnAt { get; init; }

    /// <summary>True once the reveal landed (CAP-05-BR-07, BR-09).</summary>
    public bool Landed { get; set; }

    /// <summary>The landing, as a timestamp; null until then.</summary>
    public long? LandedAt { get; set; }

    public PoolWin ToPoolWin() => new(EntrantId, PoolRound);
}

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
    string JoinCode,
    long Version,
    IReadOnlyList<EntrantSnapshot> Entrants,
    int WinCount,
    DrawView Draw,
    bool QrEnlarged,
    IReadOnlyList<BlockedPerson> Blocked,
    SessionLook Look)
{
    public int EntrantCount => Entrants.Count;

    public IReadOnlyList<string> EntrantNames { get; } = Entrants.Select(e => e.Name).ToArray();
}

/// <summary>
/// An entrant as a viewer sees it: never the device credential. <see cref="HasWon"/> counts landed wins
/// only, so it can't give a reveal away (CAP-06-BR-02).
/// </summary>
public sealed record EntrantSnapshot(string EntrantId, string Name, bool IsConnected, bool HasWon);

/// <summary>
/// A row of the host's Blocked list (CAP-06-UC-02 step 1): the block's own id and the name the person had,
/// never the device key (NF-SEC-06).
/// </summary>
public sealed record BlockedPerson(string BlockId, string Name);

/// <summary>A session ended. <see cref="Version"/> is its final version (plan A7).</summary>
public sealed record SessionEnded(string SessionId, EndReason Reason, long Version);
