using System.Globalization;
using Microsoft.Extensions.Options;
using PickAName.Core.Telemetry;

namespace PickAName.Core.Sessions;

/// <summary>The sweep the expiry timer runs; an interface so its failure handling can be tested.</summary>
internal interface ISessionExpirySweep
{
    int ExpireAbsentSessions();
}

/// <summary>
/// The rules of CAP-03 (UC-01 to UC-04) over the in-memory store. Every operation runs its check and
/// its change under the store's one lock, capturing the snapshot and the subscribers inside, and calls
/// subscribers and records activity events after releasing it (plan A1, A7). Singleton.
/// </summary>
public sealed partial class RaffleSessionService : ISessionExpirySweep
{
    private readonly RaffleSessionStore _store;
    private readonly RaffleSessionOptions _options;
    private readonly string _baseUrl;
    private readonly TimeProvider _time;
    private readonly SessionActivity _activity;
    private readonly IDrawRandom _random;
    private readonly LookCalendar _looks;
    private readonly Func<string> _newJoinCode;
    private readonly ILogger<RaffleSessionService> _logger;

    public RaffleSessionService(
        RaffleSessionStore store,
        IOptions<RaffleSessionOptions> options,
        IOptions<AppOptions> appOptions,
        TimeProvider time,
        IActivityRecorder activity,
        IDrawRandom random,
        LookCalendar looks,
        ILogger<RaffleSessionService> logger)
        : this(store, options, appOptions, time, activity, random, looks, logger, JoinCodes.NewCode)
    {
    }

    /// <summary>With the join-code source, so a test can force a code that is taken (join-code plan A2).</summary>
    internal RaffleSessionService(
        RaffleSessionStore store,
        IOptions<RaffleSessionOptions> options,
        IOptions<AppOptions> appOptions,
        TimeProvider time,
        IActivityRecorder activity,
        IDrawRandom random,
        LookCalendar looks,
        ILogger<RaffleSessionService> logger,
        Func<string> newJoinCode)
    {
        _store = store;
        _options = options.Value;
        _baseUrl = appOptions.Value.BaseUrl;
        _time = time;
        _activity = new SessionActivity(activity);
        _random = random;
        _looks = looks;
        _newJoinCode = newJoinCode;
        _logger = logger;
    }

    // -----------------------------------------------------------------------------------------
    // Create, find, end
    // -----------------------------------------------------------------------------------------

    /// <summary>
    /// CAP-03-UC-01. <paramref name="replaceSessionId"/> is the session CAP-03-WARN-03 named when the
    /// host chose End it and start a new one (plan A22). A missing or unknown <paramref name="look"/>
    /// becomes today's default look (CAP-07-BR-01, CAP-07-UC-01 4.exc.1); one out of season is as good as any (BR-15).
    /// </summary>
    public CreateSessionResult Create(string hostCredential, string? name, bool keepDisconnectedEntrants = true,
        string? replaceSessionId = null, SessionLook? look = null)
    {
        var hostHash = HostCredential.Hash(hostCredential);

        // CAP-03-BR-01, UC-01 step 4: trimmed; blank means no name.
        var trimmed = string.IsNullOrWhiteSpace(name) ? null : name.Trim();

        // CAP-03-BR-01, CFG-03: counted in user-perceived characters (text elements), checked before
        // any session is touched, so a refused replace ends nothing (AC-03-25).
        if (trimmed is not null && new StringInfo(trimmed).LengthInTextElements > _options.MaxNameLength)
        {
            // CAP-03-DEC-14: a refused create records nothing.
            return CreateSessionResult.NameTooLong(_options.MaxNameLength);
        }

        // CAP-03-DEC-10: no human check, rate limit or live-session cap here, by decision; a limit
        // would go at this point.
        EndedSession? replaced = null;
        RaffleSessionSnapshot created;
        lock (_store.Gate)
        {
            // CAP-03-BR-04: one live session per browser. The check and the create share the lock, so
            // two tabs pressing Create together make one session.
            var hosted = _store.FindByHostHash(hostHash);
            if (hosted is not null)
            {
                if (!string.Equals(hosted.Id, replaceSessionId, StringComparison.Ordinal))
                {
                    // UC-01 5.alt.1: nothing created, nothing ended (AC-03-26).
                    return CreateSessionResult.AlreadyHosting(hosted.Id, hosted.Name);
                }
            }

            // Both before the old session ends: a throw here leaves it live.
            var id = NewUniqueIdLocked();
            var joinCode = NewUniqueCodeLocked();
            if (hosted is not null)
            {
                // UC-01 2.alt.1.3: the old session ends only now, as Replaced (CAP-03-DEC-12).
                replaced = EndLocked(hosted, EndReason.Replaced);
            }

            var session = new RaffleSession
            {
                Id = id,
                Name = trimmed,
                KeepDisconnectedEntrants = keepDisconnectedEntrants,
                // CAP-07-BR-01, CAP-07-UC-01 4.exc.1.
                Look = look is { } known && Enum.IsDefined(known) ? known : _looks.DefaultLook(),
                HostCredentialHash = hostHash,
                JoinLink = $"{_baseUrl}/join/{id}",
                JoinCode = joinCode,
                // Data entity hostAbsentSince: set at creation; no host tab is attached yet (plan A8).
                HostAbsentSince = _time.GetTimestamp(),
            };
            _store.Add(session);
            created = session.ToSnapshot();
        }

        if (replaced is not null)
        {
            Publish(replaced);
        }

        _activity.Created(created, replacedPreviousSession: replaced is not null);
        return CreateSessionResult.Created(created);
    }

    /// <summary>The live session this browser hosts, if any (CAP-03-UC-02, plan A21).</summary>
    public RaffleSessionSnapshot? FindForHost(string hostCredential)
    {
        var hostHash = HostCredential.Hash(hostCredential);
        lock (_store.Gate)
        {
            return _store.FindByHostHash(hostHash)?.ToSnapshot();
        }
    }

    /// <summary>A live session by id; null for an unknown, malformed or ended id (CAP-03-BR-07).</summary>
    public RaffleSessionSnapshot? Find(string? sessionId)
    {
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return null;
        }

        lock (_store.Gate)
        {
            return _store.Find(sessionId!)?.ToSnapshot();
        }
    }

    /// <summary>
    /// A live session's look; null for an unknown, malformed or ended id (CAP-07-BR-03). It says nothing
    /// private, so any visitor's page may ask before the server knows who is looking (session-looks plan A3).
    /// </summary>
    public SessionLook? LookOf(string? sessionId)
    {
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return null;
        }

        lock (_store.Gate)
        {
            return _store.Find(sessionId!)?.Look;
        }
    }

    /// <summary>
    /// What the join link shows this browser (plan A6): the host screen to the creating browser only
    /// (CAP-03-BR-03), which is never an entrant in its own session (CAP-03-BR-12); the entrant
    /// experience to everyone else; CAP-03-WARN-04 for an unknown or ended id (CAP-03-BR-07).
    /// </summary>
    public ViewerRole ResolveViewer(string? sessionId, string? hostCredential)
    {
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return ViewerRole.Ended;
        }

        var hostHash = string.IsNullOrEmpty(hostCredential) ? null : HostCredential.Hash(hostCredential);
        lock (_store.Gate)
        {
            var session = _store.Find(sessionId!);
            if (session is null)
            {
                return ViewerRole.Ended;
            }

            return string.Equals(session.HostCredentialHash, hostHash, StringComparison.Ordinal)
                ? ViewerRole.Host
                : ViewerRole.Entrant;
        }
    }

    /// <summary>CAP-03-UC-03 step 4: the host ends the session.</summary>
    public EndSessionResult End(string? sessionId, string hostCredential)
    {
        var hostHash = HostCredential.Hash(hostCredential);
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return new EndSessionResult(EndOutcome.SessionNotFound, SessionMessages.SessionEnded);
        }

        EndedSession ended;
        lock (_store.Gate)
        {
            var session = _store.Find(sessionId!);
            if (session is null)
            {
                return new EndSessionResult(EndOutcome.SessionNotFound, SessionMessages.SessionEnded);
            }

            // CAP-03-BR-03: only the creating browser may end it. CAP-03-DEC-14: no event for a refusal.
            if (!string.Equals(session.HostCredentialHash, hostHash, StringComparison.Ordinal))
            {
                return new EndSessionResult(EndOutcome.NotTheHost, SessionMessages.NotTheHost);
            }

            ended = EndLocked(session, EndReason.HostEnded);
        }

        Publish(ended);
        return new EndSessionResult(EndOutcome.Ended, null);
    }

    /// <summary>
    /// CAP-03-UC-05: the host shows the enlarged QR view (<paramref name="enlarged"/> true) or the
    /// standard view on every host tab (big-qr plan A2). Under the lock like <see cref="End"/>: an
    /// unknown or ended session and another browser are refused (CAP-03-BR-03, BR-07); enlarging while a
    /// reveal plays is refused (UC-05 5.alt.1); asking for the view the session is already in changes
    /// nothing and publishes nothing. A switch bumps the version, so every host tab follows it
    /// (CAP-03-BR-13), and tells no entrant's phone anything (AC-03-35). No activity event (CAP-03-DEC-19).
    /// </summary>
    public QrViewResult SetQrEnlarged(string? sessionId, string? hostCredential, bool enlarged)
    {
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return new QrViewResult(QrViewOutcome.SessionNotFound);
        }

        var hostHash = string.IsNullOrEmpty(hostCredential) ? null : HostCredential.Hash(hostCredential);
        Change change;
        lock (_store.Gate)
        {
            var session = _store.Find(sessionId!);
            if (session is null)
            {
                return new QrViewResult(QrViewOutcome.SessionNotFound);
            }

            if (!string.Equals(session.HostCredentialHash, hostHash, StringComparison.Ordinal))
            {
                return new QrViewResult(QrViewOutcome.NotTheHost);
            }

            if (session.QrEnlarged == enlarged)
            {
                return new QrViewResult(QrViewOutcome.Applied);
            }

            if (enlarged && session.DrawState == DrawState.Revealing)
            {
                return new QrViewResult(QrViewOutcome.RevealInProgress);
            }

            session.QrEnlarged = enlarged;
            change = ChangedLocked(session);
        }

        Publish(change);
        return new QrViewResult(QrViewOutcome.Applied);
    }

    // -----------------------------------------------------------------------------------------
    // Host presence (CAP-03-BR-05, plan A8)
    // -----------------------------------------------------------------------------------------

    /// <summary>
    /// A tab's host screen is showing on <paramref name="circuitId"/>, interactive. The session stops
    /// counting absence (CAP-03-UC-02 step 3). Refused when the session has ended.
    /// </summary>
    public HostAttachResult HostAttached(string sessionId, string circuitId)
    {
        ArgumentException.ThrowIfNullOrEmpty(circuitId);
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return HostAttachResult.SessionEnded;
        }

        lock (_store.Gate)
        {
            var session = _store.Find(sessionId);
            if (session is null)
            {
                return HostAttachResult.SessionEnded;
            }

            // A circuit shows one host screen at a time.
            var previous = _store.FindByCircuit(circuitId);
            if (previous is not null && !ReferenceEquals(previous, session))
            {
                previous.HostCircuits.Remove(circuitId);
                UpdateAbsenceLocked(previous);
            }

            session.HostCircuits[circuitId] = true;
            _store.IndexCircuit(circuitId, session.Id);
            UpdateAbsenceLocked(session);
            return HostAttachResult.Attached;
        }
    }

    /// <summary>The tab left the host screen (its <c>Dispose</c>): it no longer holds the session open.</summary>
    public void HostDetached(string sessionId, string circuitId)
    {
        lock (_store.Gate)
        {
            var session = _store.FindByCircuit(circuitId);
            if (session is null || session.Id != sessionId)
            {
                return;
            }

            session.HostCircuits.Remove(circuitId);
            _store.UnindexCircuit(circuitId);
            UpdateAbsenceLocked(session);
        }
    }

    /// <summary>The circuit's connection came back. Counts only while its host screen is still attached.</summary>
    public void HostConnected(string circuitId) => SetCircuitConnected(circuitId, true);

    /// <summary>The circuit's connection dropped.</summary>
    public void HostDisconnected(string circuitId) => SetCircuitConnected(circuitId, false);

    /// <summary>
    /// The circuit is gone for good. A circuit that never showed a host screen, an entrant's included,
    /// isn't in the host index, so this changes nothing for it (CAP-04 pre-build review M2).
    /// </summary>
    public void HostCircuitClosed(string circuitId)
    {
        lock (_store.Gate)
        {
            var session = _store.FindByCircuit(circuitId);
            _store.UnindexCircuit(circuitId);
            if (session is null)
            {
                return;
            }

            session.HostCircuits.Remove(circuitId);
            UpdateAbsenceLocked(session);
        }
    }

    private void SetCircuitConnected(string circuitId, bool connected)
    {
        lock (_store.Gate)
        {
            var session = _store.FindByCircuit(circuitId);
            if (session is null || !session.HostCircuits.ContainsKey(circuitId))
            {
                return;
            }

            session.HostCircuits[circuitId] = connected;
            UpdateAbsenceLocked(session);
        }
    }

    /// <summary>
    /// CAP-03-BR-05: absence starts when the last connected host tab goes and stops when one is back.
    /// It keeps its first start while it lasts, so the 30 minutes are "without a break".
    /// </summary>
    private void UpdateAbsenceLocked(RaffleSession session)
    {
        if (session.HasConnectedHostTab)
        {
            session.HostAbsentSince = null;
        }
        else
        {
            session.HostAbsentSince ??= _time.GetTimestamp();
        }
    }

    // -----------------------------------------------------------------------------------------
    // Expiry (CAP-03-UC-04)
    // -----------------------------------------------------------------------------------------

    /// <summary>
    /// Ends every session whose host has been absent for CAP-03-CFG-01 or more (CAP-03-BR-05). Elapsed
    /// time comes from timestamps, never the wall clock, so a clock change moves nothing (PR-DATA-07).
    /// Returns how many ended. The same sweep forgets wrong-code counts that no longer matter
    /// (CAP-04-BR-16; join-code plan A4).
    /// </summary>
    public int ExpireAbsentSessions()
    {
        var limit = TimeSpan.FromMinutes(_options.HostAbsenceLimitMinutes);
        List<EndedSession> expired = [];
        lock (_store.Gate)
        {
            var now = _time.GetTimestamp();
            _store.WrongCodes.DropOutOfDate(now, WrongCodeWindow);
            var due = _store.All
                .Where(s => s.HostAbsentSince is { } since && _time.GetElapsedTime(since, now) >= limit)
                .ToList();
            foreach (var session in due)
            {
                expired.Add(EndLocked(session, EndReason.Expired));
            }
        }

        foreach (var ended in expired)
        {
            Publish(ended);
        }

        return expired.Count;
    }

    /// <summary>
    /// Ends one session now as if CAP-03-CFG-01 had passed (UC-04; pre-build review m2). For the
    /// Development test endpoint only.
    /// </summary>
    public bool ExpireNow(string sessionId)
    {
        EndedSession ended;
        lock (_store.Gate)
        {
            var session = SessionIds.IsWellFormed(sessionId) ? _store.Find(sessionId) : null;
            if (session is null)
            {
                return false;
            }

            ended = EndLocked(session, EndReason.Expired);
        }

        Publish(ended);
        return true;
    }

    // -----------------------------------------------------------------------------------------
    // Subscriptions (plan A7, A10)
    // -----------------------------------------------------------------------------------------

    /// <summary>
    /// For host screens. Under the lock: the current snapshot and a subscription, or
    /// <see cref="SubscribeResult.IsEnded"/> when the session has already ended, so a tab never waits
    /// for an end that already happened. Callbacks arrive on any thread, possibly out of order; order
    /// them by version with <see cref="SnapshotSequencer"/>.
    /// </summary>
    public SubscribeResult Subscribe(string? sessionId, Action<RaffleSessionSnapshot> onChanged, Action<SessionEnded> onEnded)
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        return SubscribeCore(sessionId, new SessionSubscriber(onChanged, onEnded));
    }

    /// <summary>
    /// For entrant phones: only the end, not every change, so 500 phones aren't sent every join
    /// (pre-build review m10). Returns the current snapshot too, or ended.
    /// </summary>
    public SubscribeResult SubscribeEnded(string? sessionId, Action<SessionEnded> onEnded) =>
        SubscribeCore(sessionId, new SessionSubscriber(null, onEnded));

    private SubscribeResult SubscribeCore(string? sessionId, SessionSubscriber subscriber)
    {
        ArgumentNullException.ThrowIfNull(subscriber.OnEnded);
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return SubscribeResult.Ended;
        }

        lock (_store.Gate)
        {
            var session = _store.Find(sessionId!);
            if (session is null)
            {
                return SubscribeResult.Ended;
            }

            session.Subscribers.Add(subscriber);
            return new SubscribeResult(session.ToSnapshot(), new Subscription(_store, session, subscriber));
        }
    }

    private sealed class Subscription(RaffleSessionStore store, RaffleSession session, SessionSubscriber subscriber) : IDisposable
    {
        public void Dispose()
        {
            lock (store.Gate)
            {
                session.Subscribers.Remove(subscriber);
            }
        }
    }

    // -----------------------------------------------------------------------------------------
    // For the Development test endpoints
    // -----------------------------------------------------------------------------------------

    /// <summary>How many sessions are live.</summary>
    public int LiveSessionCount
    {
        get
        {
            lock (_store.Gate)
            {
                return _store.Count;
            }
        }
    }

    /// <summary>
    /// Whether a host tab is connected to this session now, that is, its absence timer is stopped
    /// (CAP-03-BR-05); null when the session isn't live. For the Development test endpoint, so E2E can
    /// see presence come back after a circuit resume (CAP-03 pre-build review Phase 3, M2).
    /// </summary>
    public bool? IsHostPresent(string? sessionId)
    {
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return null;
        }

        lock (_store.Gate)
        {
            return _store.Find(sessionId!) is { } session ? session.HostAbsentSince is null : null;
        }
    }

    /// <summary>
    /// The E2E reset (PR-TEST-14): every session goes, with no event, standing in for a restart
    /// (CAP-03-BR-10), and so do the wrong-code counts (CAP-04-BR-16).
    /// </summary>
    public void ResetAll()
    {
        lock (_store.Gate)
        {
            // CAP-04 plan A17: no session ends, so the removal timers, and CAP-05's landing and unlock
            // timers, are disposed here (pre-build review Phase 3, m2).
            foreach (var session in _store.All)
            {
                DiscardDrawLocked(session);
                DiscardEntrantsLocked(session);
            }

            _store.Clear();
        }
    }

    // -----------------------------------------------------------------------------------------
    // Inside the lock: change and capture. Outside it: notify and record.
    // -----------------------------------------------------------------------------------------

    private string NewUniqueIdLocked()
    {
        // CAP-03-BR-07: unique among live sessions; a collision at ~71 bits is redrawn.
        string id;
        do
        {
            id = SessionIds.NewSessionId();
        }
        while (_store.ContainsId(id));
        return id;
    }

    private string NewUniqueCodeLocked()
    {
        // Join-code plan A2: with half the codes taken a redraw would start to hold the lock. Memory runs out
        // long before, so this isn't an expected state (PR-ARCH-05).
        if (_store.JoinCodeIndexCount >= JoinCodes.Total / 2)
        {
            throw new InvalidOperationException("Too many live sessions to give out another join code (CAP-03-BR-15).");
        }

        // CAP-03-BR-15: redrawing a taken code leaves every unused one equally likely.
        string code;
        do
        {
            code = _newJoinCode();
        }
        while (_store.FindByJoinCode(code) is not null);
        return code;
    }

    /// <summary>
    /// CAP-03-BR-06: the session leaves every map now, in this locked step, with its circuits; the
    /// subscribers are captured to be told after the lock is released.
    /// </summary>
    private EndedSession EndLocked(RaffleSession session, EndReason reason)
    {
        _store.Remove(session);
        session.Version++;
        var subscribers = session.Subscribers.ToArray();

        // CAP-03-IF-02, CAP-04 plan A7: every entrant's phone hears the end once.
        var entrySubscribers = session.Entrants.SelectMany(e => e.Subscribers.Values).ToArray();
        var ended = new EndedSession(
            new SessionEnded(session.Id, reason, session.Version),
            subscribers,
            entrySubscribers,
            session.Entrants.Count,
            // CAP-03-AE-02, AE-03: landed wins only; a reveal cut off by the end never landed (CAP-05-BR-10).
            session.LandedWinCount);
        session.Subscribers.Clear();
        session.HostCircuits.Clear();

        // CAP-05-BR-10: the end wins. The landing and unlock timers go in this locked step, so a reveal
        // in progress never lands.
        DiscardDrawLocked(session);
        DiscardEntrantsLocked(session);
        return ended;
    }

    /// <summary>
    /// CAP-03-BR-06, CAP-04 plan A6: an ended or reset session's entrants go with their removal
    /// timers, circuits and subscribers, and the removed-entry records with them (pre-build review M2):
    /// the blocks, and the tabs waiting to hear of an unblock, go too (CAP-06-BR-08).
    /// The store has already dropped the circuits from its index.
    /// </summary>
    private static void DiscardEntrantsLocked(RaffleSession session)
    {
        foreach (var entrant in session.Entrants)
        {
            entrant.RemovalTimer?.Dispose();
            entrant.RemovalTimer = null;
            entrant.DisconnectGeneration++;
            entrant.Circuits.Clear();
            entrant.Subscribers.Clear();
        }

        session.Entrants.Clear();
        session.EntrantsByNameKey.Clear();
        session.EntrantsByDeviceKey.Clear();
        session.RemovedEntries.Clear();
        session.BlockWatchers.Clear();
    }

    private static Change ChangedLocked(RaffleSession session)
    {
        session.Version++;
        return new Change(session.ToSnapshot(), session.Subscribers.Where(s => s.OnChanged is not null).ToArray());
    }

    private void Publish(EndedSession ended)
    {
        // CAP-03-IF-02: every viewer hears the end; a failing one can't stop the others (plan A7).
        var onEnded = ended.Subscribers.Select(s => s.OnEnded).Concat(ended.EntrySubscribers.Select(s => s.OnEnded));
        foreach (var subscriber in onEnded)
        {
            try
            {
                subscriber(ended.Notice);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "A session subscriber failed on Ended for {SessionId}", ended.Notice.SessionId);
            }
        }

        if (ended.Notice.Reason == EndReason.Expired)
        {
            _activity.Expired(ended.Notice.SessionId, ended.EntrantCount, ended.WinCount);
        }
        else
        {
            _activity.Ended(ended.Notice.SessionId, ended.EntrantCount, ended.WinCount, ended.Notice.Reason);
        }
    }

    private void Publish(Change change)
    {
        // CAP-03-BR-09, IF-03: every host tab gets the new snapshot.
        foreach (var subscriber in change.Subscribers)
        {
            try
            {
                subscriber.OnChanged!(change.Snapshot);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "A session subscriber failed on a change to {SessionId}", change.Snapshot.SessionId);
            }
        }
    }

    private sealed record EndedSession(SessionEnded Notice, SessionSubscriber[] Subscribers, EntrySubscriber[] EntrySubscribers,
        int EntrantCount, int WinCount);

    private sealed record Change(RaffleSessionSnapshot Snapshot, SessionSubscriber[] Subscribers);
}
