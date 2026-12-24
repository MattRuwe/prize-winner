namespace PickAName.Core.Sessions;

/// <summary>
/// CAP-04 Enter a Raffle over CAP-03's engine (plan A1): entering (UC-01), returning to an entry
/// (UC-02), entrant presence and the removal of a disconnected entrant (UC-03). Every check and the
/// change it decides share the store's one lock; subscribers and activity events are called after it
/// is released (CAP-03 plan A1, A7).
/// </summary>
public sealed partial class RaffleSessionService
{
    // -----------------------------------------------------------------------------------------
    // Opening the join link and entering (CAP-04-UC-01, UC-02)
    // -----------------------------------------------------------------------------------------

    /// <summary>
    /// What the join link shows this browser (plan A4, A8): CAP-03-WARN-04 for an ended or unknown
    /// session (CAP-04-BR-10), the host screen for its host browser (CAP-04-BR-09), the entered view
    /// for a device holding an entry (CAP-04-BR-03), CAP-06-WARN-03 for a blocked one (CAP-06-BR-07),
    /// otherwise the form, with CAP-04-WARN-05 and the previous name after a disconnect removal
    /// (CAP-04-BR-07) or CAP-06-WARN-02 after a removal by the host (CAP-06-BR-06). Read-only: it
    /// attaches nothing (plan A5).
    /// </summary>
    public OpenEntryResult OpenEntry(string? sessionId, string browserCredential)
    {
        ArgumentException.ThrowIfNullOrEmpty(browserCredential);
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return new OpenEntryResult(OpenEntryOutcome.Ended, null, null, null, null);
        }

        var hostHash = HostCredential.Hash(browserCredential);
        var deviceKey = DeviceEntryKey.For(sessionId!, browserCredential);
        lock (_store.Gate)
        {
            var session = _store.Find(sessionId!);
            if (session is null)
            {
                return new OpenEntryResult(OpenEntryOutcome.Ended, null, null, null, null);
            }

            if (IsHostLocked(session, hostHash))
            {
                return new OpenEntryResult(OpenEntryOutcome.Host, session.Name, null, null, null);
            }

            if (session.EntrantsByDeviceKey.TryGetValue(deviceKey, out var entrant))
            {
                return new OpenEntryResult(OpenEntryOutcome.Entered, session.Name, StateLocked(session, entrant), null, null);
            }

            var removed = session.RemovedEntries.GetValueOrDefault(deviceKey);
            return new OpenEntryResult(
                removed?.Cause == RemovalCause.Blocked ? OpenEntryOutcome.Blocked : OpenEntryOutcome.Form,
                session.Name, null, PreviousName(removed), NoticeFor(removed));
        }
    }

    /// <summary>
    /// CAP-04-UC-01 steps 3 to 5 (plan A4). The name is prepared outside the lock; under it, in this
    /// order: the session is live (CAP-04-BR-10), the browser isn't its host (CAP-04-BR-09), the device
    /// isn't blocked (CAP-06-BR-07, before the name so a blocked phone never gets a name error), its
    /// existing entry is returned (CAP-04-BR-03, before the limit so a full session never
    /// refuses its own entrants, BR-04), the name is not empty or too long (BR-01) and is free
    /// (BR-02), and the session has room (BR-04, CAP-03-BR-11). On <see cref="EntryOutcome.Entered"/>,
    /// created or not, this tab's circuit is attached and subscribed in the same step (plan A5).
    /// </summary>
    public EntryResult TryEnter(string? sessionId, string browserCredential, string? rawName, string circuitId,
        Action<EntryState> onChanged, Action<SessionEnded> onEnded)
    {
        ArgumentException.ThrowIfNullOrEmpty(browserCredential);
        ArgumentException.ThrowIfNullOrEmpty(circuitId);
        ArgumentNullException.ThrowIfNull(onChanged);
        ArgumentNullException.ThrowIfNull(onEnded);

        // CAP-04-CALC-01: pure, so outside the lock.
        var prepared = EntrantName.Prepare(rawName);
        var nameKey = prepared.IsEmpty ? "" : EntrantName.Key(prepared.Text);

        if (!SessionIds.IsWellFormed(sessionId))
        {
            return EntryResult.Refused(EntryOutcome.Ended, SessionMessages.SessionEnded);
        }

        var hostHash = HostCredential.Hash(browserCredential);
        var deviceKey = DeviceEntryKey.For(sessionId!, browserCredential);
        var subscriber = new EntrySubscriber(onChanged, onEnded);
        List<Change> changes;
        EntryResult result;
        (string SessionId, int EntrantCount, bool Reentry)? joined = null;
        lock (_store.Gate)
        {
            var session = _store.Find(sessionId!);
            if (session is null)
            {
                // CAP-04-BR-10, UC-01 4.exc.5.
                return EntryResult.Refused(EntryOutcome.Ended, SessionMessages.SessionEnded);
            }

            // CAP-04-BR-09: the host browser never enters its own session.
            if (IsHostLocked(session, hostHash))
            {
                return EntryResult.Refused(EntryOutcome.HostCannotEnter, EntryMessages.HostCannotEnter);
            }

            // CAP-06-BR-07: the block shares the lock with the entry it refuses (manage-entrants plan A5).
            if (session.RemovedEntries.TryGetValue(deviceKey, out var removed) && removed.Cause == RemovalCause.Blocked)
            {
                return EntryResult.Refused(EntryOutcome.Blocked, ManageMessages.Blocked);
            }

            var dirty = new List<RaffleSession>();

            // CAP-04-BR-03, UC-01 5.alt.1: a double tap or a second tab returns the device's entry.
            if (session.EntrantsByDeviceKey.TryGetValue(deviceKey, out var existing))
            {
                var existingSubscription = AttachLocked(session, existing, circuitId, subscriber, dirty);
                result = new EntryResult(EntryOutcome.Entered, null, false, existing.EntrantId,
                    StateLocked(session, existing), existingSubscription);
                changes = ChangesLocked(dirty);
            }
            else
            {
                // CAP-04-BR-01, WARN-01 and WARN-02.
                if (prepared.IsEmpty)
                {
                    return EntryResult.Refused(EntryOutcome.Empty, EntryMessages.NameEmpty);
                }

                if (prepared.Length > _options.MaxEntrantNameLength)
                {
                    return EntryResult.Refused(EntryOutcome.TooLong, EntryMessages.NameTooLong(_options.MaxEntrantNameLength));
                }

                // CAP-04-BR-02: unique among current entrants, connected or disconnected. The check and
                // the add share the lock, so of two racing "Sam"s exactly one enters (AC-04-10).
                if (session.EntrantsByNameKey.ContainsKey(nameKey))
                {
                    return EntryResult.Refused(EntryOutcome.NameTaken, EntryMessages.NameTaken);
                }

                // CAP-04-BR-04, CAP-03-BR-11: never past CAP-03-CFG-02 (AC-04-16).
                if (session.Entrants.Count >= _options.MaxEntrants)
                {
                    return EntryResult.Refused(EntryOutcome.Full, EntryMessages.SessionFull);
                }

                // CAP-04-UC-01 step 5: a new entrant, Connected. A device whose entry was removed makes
                // a new entrant with no wins and is forgotten as removed (CAP-04-BR-07, CAP-06-BR-06, BR-08).
                var reentry = session.RemovedEntries.Remove(deviceKey);
                var entrant = new Entrant
                {
                    EntrantId = Guid.NewGuid().ToString("N"),
                    Name = prepared.Text,
                    NameKey = nameKey,
                    DeviceEntryKey = deviceKey,
                    Sequence = ++session.LastEntrantSequence,
                    JoinedAt = _time.GetUtcNow(),
                };
                session.Entrants.Add(entrant);
                session.EntrantsByNameKey.Add(nameKey, entrant);
                session.EntrantsByDeviceKey.Add(deviceKey, entrant);
                var subscription = AttachLocked(session, entrant, circuitId, subscriber, dirty);
                dirty.Add(session);
                changes = ChangesLocked(dirty);
                result = new EntryResult(EntryOutcome.Entered, null, true, entrant.EntrantId,
                    StateLocked(session, entrant), subscription);
                joined = (session.Id, session.Entrants.Count, reentry);
            }
        }

        // CAP-04-BR-11, CAP-03-IF-03: every host tab hears the entry.
        Publish(changes);

        // CAP-04-AE-01, CAP-04-DEC-13: a new entrant only.
        if (joined is { } j)
        {
            _activity.EntrantJoined(j.SessionId, j.EntrantCount, j.Reentry);
        }

        return result;
    }

    /// <summary>
    /// The entered view, once interactive, attaches its tab's circuit and subscribes to the entry in
    /// one locked step, so no change falls between the two (plan A5). A device whose entry went in the
    /// meantime gets <see cref="AttachEntryOutcome.Removed"/> (CAP-04-BR-07, CAP-06-BR-06) or
    /// <see cref="AttachEntryOutcome.Blocked"/> (CAP-06-BR-07); nothing is attached unless the outcome is <see cref="AttachEntryOutcome.Entered"/>. A reconnect stops the removal
    /// timer (CAP-04-UC-02 step 2).
    /// </summary>
    public AttachEntryResult AttachEntry(string? sessionId, string browserCredential, string circuitId,
        Action<EntryState> onChanged, Action<SessionEnded> onEnded)
    {
        ArgumentException.ThrowIfNullOrEmpty(browserCredential);
        ArgumentException.ThrowIfNullOrEmpty(circuitId);
        ArgumentNullException.ThrowIfNull(onChanged);
        ArgumentNullException.ThrowIfNull(onEnded);
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return new AttachEntryResult(AttachEntryOutcome.Ended, null, null, null, null, null);
        }

        var deviceKey = DeviceEntryKey.For(sessionId!, browserCredential);
        AttachEntryResult result;
        List<Change> changes;
        lock (_store.Gate)
        {
            var session = _store.Find(sessionId!);
            if (session is null)
            {
                return new AttachEntryResult(AttachEntryOutcome.Ended, null, null, null, null, null);
            }

            if (!session.EntrantsByDeviceKey.TryGetValue(deviceKey, out var entrant))
            {
                var removed = session.RemovedEntries.GetValueOrDefault(deviceKey);
                var outcome = removed?.Cause switch
                {
                    RemovalCause.Disconnected or RemovalCause.Host => AttachEntryOutcome.Removed,
                    RemovalCause.Blocked => AttachEntryOutcome.Blocked,
                    _ => AttachEntryOutcome.NoEntry,
                };
                return new AttachEntryResult(outcome, null, null, null, PreviousName(removed), NoticeFor(removed));
            }

            var dirty = new List<RaffleSession>();
            var subscription = AttachLocked(session, entrant, circuitId, new EntrySubscriber(onChanged, onEnded), dirty);
            changes = ChangesLocked(dirty);
            result = new AttachEntryResult(AttachEntryOutcome.Entered, entrant.EntrantId, StateLocked(session, entrant),
                subscription, null, null);
        }

        Publish(changes);
        return result;
    }

    // -----------------------------------------------------------------------------------------
    // Entrant presence (CAP-04 Entrant state transitions, BR-05, BR-06; plan A5)
    // -----------------------------------------------------------------------------------------

    /// <summary>The entered view went away on this circuit (its <c>Dispose</c>): it no longer keeps the entrant connected.</summary>
    public void EntrantDetached(string sessionId, string entrantId, string circuitId) =>
        RemoveCircuit(sessionId, entrantId, circuitId);

    /// <summary>The circuit is gone for good (plan A5).</summary>
    public void EntrantCircuitClosed(string sessionId, string entrantId, string circuitId) =>
        RemoveCircuit(sessionId, entrantId, circuitId);

    /// <summary>The circuit's connection dropped.</summary>
    public void EntrantCircuitDown(string sessionId, string entrantId, string circuitId) =>
        SetEntrantCircuit(sessionId, entrantId, circuitId, false);

    /// <summary>The circuit's connection came back (CAP-04-UC-02 step 2, UC-03 1.alt.2).</summary>
    public void EntrantCircuitUp(string sessionId, string entrantId, string circuitId) =>
        SetEntrantCircuit(sessionId, entrantId, circuitId, true);

    private void SetEntrantCircuit(string sessionId, string entrantId, string circuitId, bool connected)
    {
        Change? change = null;
        lock (_store.Gate)
        {
            var attached = FindAttachedLocked(sessionId, entrantId, circuitId);
            if (attached is null || attached.Entrant.Circuits[circuitId] == connected)
            {
                return;
            }

            attached.Entrant.Circuits[circuitId] = connected;
            if (UpdateConnectionLocked(attached.Session, attached.Entrant))
            {
                change = ChangedLocked(attached.Session);
            }
        }

        if (change is not null)
        {
            Publish(change);
        }
    }

    private void RemoveCircuit(string sessionId, string entrantId, string circuitId)
    {
        Change? change = null;
        lock (_store.Gate)
        {
            var attached = FindAttachedLocked(sessionId, entrantId, circuitId);
            if (attached is null)
            {
                return;
            }

            if (DetachLocked(attached.Session, attached.Entrant, circuitId))
            {
                change = ChangedLocked(attached.Session);
            }
        }

        if (change is not null)
        {
            Publish(change);
        }
    }

    /// <summary>
    /// The circuit is attached to this entry. An unknown circuit, or one attached elsewhere, changes
    /// nothing; a host circuit is never in this index (pre-build review M2).
    /// </summary>
    private EntrantCircuit? FindAttachedLocked(string sessionId, string entrantId, string circuitId)
    {
        var attached = _store.FindEntrantCircuit(circuitId);
        return attached is not null
            && string.Equals(attached.Session.Id, sessionId, StringComparison.Ordinal)
            && string.Equals(attached.Entrant.EntrantId, entrantId, StringComparison.Ordinal)
                ? attached
                : null;
    }

    /// <summary>
    /// Attaches the circuit, connected, and makes this its one subscriber on the entry: a repeat from
    /// the same circuit replaces the earlier subscription (pre-build review m5). A circuit shows one
    /// entry at a time, so it leaves any other entry first.
    /// </summary>
    private EntrySubscription AttachLocked(RaffleSession session, Entrant entrant, string circuitId,
        EntrySubscriber subscriber, List<RaffleSession> dirty)
    {
        var previous = _store.FindEntrantCircuit(circuitId);
        if (previous is not null && !ReferenceEquals(previous.Entrant, entrant)
            && DetachLocked(previous.Session, previous.Entrant, circuitId))
        {
            dirty.Add(previous.Session);
        }

        entrant.Circuits[circuitId] = true;
        entrant.Subscribers[circuitId] = subscriber;
        _store.IndexEntrantCircuit(circuitId, new EntrantCircuit(session, entrant));
        if (UpdateConnectionLocked(session, entrant))
        {
            dirty.Add(session);
        }

        return new EntrySubscription(_store, entrant, circuitId, subscriber);
    }

    /// <summary>Takes the circuit and its subscriber off the entry. True when the entrant's state changed.</summary>
    private bool DetachLocked(RaffleSession session, Entrant entrant, string circuitId)
    {
        entrant.Circuits.Remove(circuitId);
        entrant.Subscribers.Remove(circuitId);
        _store.UnindexEntrantCircuit(circuitId);
        return UpdateConnectionLocked(session, entrant);
    }

    /// <summary>
    /// CAP-04 Entrant state transitions: Connected while any attached circuit is connected. Each
    /// change bumps the disconnect generation and stops any removal timer; becoming Disconnected in a
    /// session that doesn't keep disconnected entrants starts a one-shot timer for CAP-04-CFG-01
    /// (CAP-04-BR-06, plan A6). A keep-on session never starts one (CAP-04-BR-05). True when the
    /// state changed.
    /// </summary>
    private bool UpdateConnectionLocked(RaffleSession session, Entrant entrant)
    {
        var connected = entrant.Circuits.ContainsValue(true);
        if (connected == entrant.IsConnected)
        {
            return false;
        }

        entrant.IsConnected = connected;
        entrant.DisconnectGeneration++;
        entrant.RemovalTimer?.Dispose();
        entrant.RemovalTimer = null;
        if (connected)
        {
            entrant.DisconnectedSince = null;
            return true;
        }

        entrant.DisconnectedSince = _time.GetTimestamp();
        if (!session.KeepDisconnectedEntrants)
        {
            // CAP-04-BR-06: measured by TimeProvider's timer, so clock changes don't move it (PR-DATA-07).
            entrant.RemovalTimer = _time.CreateTimer(
                OnRemovalTimer,
                new RemovalTicket(session.Id, entrant.EntrantId, entrant.DisconnectGeneration),
                TimeSpan.FromSeconds(_options.EntrantRemovalDelaySeconds),
                Timeout.InfiniteTimeSpan);
        }

        return true;
    }

    // -----------------------------------------------------------------------------------------
    // Removal (CAP-04-UC-03, plan A6, A8)
    // -----------------------------------------------------------------------------------------

    /// <summary>Which disconnect a removal timer was started for (plan A6).</summary>
    internal sealed record RemovalTicket(string SessionId, string EntrantId, long Generation);

    /// <summary>A timer callback catches and logs its own failures; nothing is thrown onto the timer thread (plan A6).</summary>
    private void OnRemovalTimer(object? state)
    {
        try
        {
            RemoveIfStillDisconnected((RemovalTicket)state!);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Removing a disconnected entrant failed");
        }
    }

    /// <summary>
    /// CAP-04-BR-06: removes the entrant only if it still exists, is still Disconnected and the
    /// generation is the one the timer was started for. It trusts the generation, not the clock: a
    /// timer may fire a few milliseconds before a timestamp says the delay is up, and a check that
    /// skipped the removal then would leave the entrant in for good (plan A6).
    /// </summary>
    internal bool RemoveIfStillDisconnected(RemovalTicket ticket)
    {
        Removal removal;
        lock (_store.Gate)
        {
            var session = _store.Find(ticket.SessionId);
            var entrant = session?.Entrants.Find(e => e.EntrantId == ticket.EntrantId);
            if (session is null || entrant is null || session.KeepDisconnectedEntrants
                || entrant.IsConnected || entrant.DisconnectGeneration != ticket.Generation)
            {
                return false;
            }

            removal = RemoveLocked(session, [entrant], RemovalCause.Disconnected);
        }

        Publish(removal);
        return true;
    }

    /// <summary>
    /// Removes, now, every Disconnected entrant of a session that doesn't keep them, as if
    /// CAP-04-CFG-01 had passed (plan A17; the same path as the timer). Null for an unknown or ended
    /// session; 0 for a keep-on session. For the Development test endpoint only.
    /// </summary>
    public int? RemoveDisconnectedNow(string? sessionId)
    {
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return null;
        }

        Removal removal;
        int count;
        lock (_store.Gate)
        {
            var session = _store.Find(sessionId!);
            if (session is null)
            {
                return null;
            }

            List<Entrant> due = session.KeepDisconnectedEntrants ? [] : session.Entrants.Where(e => !e.IsConnected).ToList();
            if (due.Count == 0)
            {
                return 0;
            }

            count = due.Count;
            removal = RemoveLocked(session, due, RemovalCause.Disconnected);
        }

        Publish(removal);
        return count;
    }

    /// <summary>
    /// CAP-04-UC-03 step 1, CAP-06-UC-01 step 7: the name and the place are freed with the entrant, the
    /// device is remembered with why it is out (CAP-04-BR-07, CAP-06-BR-06, BR-07), its circuits and timer go, and the host tabs and
    /// that entrant's own subscribers are told after the lock (CAP-04-BR-11, plan A7). Their wins go in
    /// the same step (CAP-05-BR-11, plan A13).
    /// </summary>
    private Removal RemoveLocked(RaffleSession session, IReadOnlyList<Entrant> entrants, RemovalCause cause)
    {
        var captured = new List<(Entrant Entrant, EntrySubscriber[] Subscribers)>();
        foreach (var entrant in entrants)
        {
            session.Entrants.Remove(entrant);
            session.EntrantsByNameKey.Remove(entrant.NameKey);
            session.EntrantsByDeviceKey.Remove(entrant.DeviceEntryKey);
            session.RemovedEntries[entrant.DeviceEntryKey] = cause == RemovalCause.Blocked
                ? new RemovedEntry(entrant.Name, cause, Guid.NewGuid().ToString("N"), ++session.LastBlockSequence)
                : new RemovedEntry(entrant.Name, cause);
            foreach (var circuitId in entrant.Circuits.Keys)
            {
                _store.UnindexEntrantCircuit(circuitId);
            }

            entrant.Circuits.Clear();
            entrant.RemovalTimer?.Dispose();
            entrant.RemovalTimer = null;
            entrant.DisconnectGeneration++;
            RemoveWinsLocked(session, entrant);
            captured.Add((entrant, entrant.Subscribers.Values.ToArray()));
            entrant.Subscribers.Clear();
        }

        var change = ChangedLocked(session);
        var notices = captured
            .Select(c => (c.Subscribers, new EntryState(session.Version, session.Name, c.Entrant.Name, HasWon: false, Removed: NoticeFor(cause))))
            .ToArray();
        return new Removal(change, notices);
    }

    private void Publish(Removal removal)
    {
        Publish(removal.HostChange);
        foreach (var (subscribers, state) in removal.Notices)
        {
            foreach (var subscriber in subscribers)
            {
                try
                {
                    subscriber.OnChanged(state);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "An entrant subscriber failed on a removal in {SessionId}", removal.HostChange.Snapshot.SessionId);
                }
            }
        }
    }

    private sealed record Removal(Change HostChange, (EntrySubscriber[] Subscribers, EntryState State)[] Notices);

    // -----------------------------------------------------------------------------------------
    // Helpers
    // -----------------------------------------------------------------------------------------

    /// <summary>The Development test endpoint's view of a session's entrants (pre-build review M1). Null when unknown or ended.</summary>
    public IReadOnlyList<EntrantTestRow>? ListEntrants(string? sessionId)
    {
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return null;
        }

        lock (_store.Gate)
        {
            var session = _store.Find(sessionId!);
            return session?.Entrants
                .Select(e => new EntrantTestRow(e.EntrantId, e.Name, e.IsConnected, HasWonLocked(session, e)))
                .ToArray();
        }
    }

    /// <summary>What a removed device's phone shows, by cause; null after an unblock (manage-entrants plan A4).</summary>
    private RemovalNotice? NoticeFor(RemovalCause? cause) => cause switch
    {
        // CAP-04-WARN-05, CAP-06-WARN-02, CAP-06-WARN-03.
        RemovalCause.Disconnected => new(RemovalCause.Disconnected, EntryMessages.Removed(_options.EntrantRemovalDelaySeconds)),
        RemovalCause.Host => new(RemovalCause.Host, ManageMessages.RemovedByHost),
        RemovalCause.Blocked => new(RemovalCause.Blocked, ManageMessages.Blocked),
        _ => null,
    };

    private RemovalNotice? NoticeFor(RemovedEntry? removed) => NoticeFor(removed?.Cause);

    /// <summary>The name to offer again: only after a disconnect (CAP-04-BR-07), never after the host's removal (CAP-06-BR-06).</summary>
    private static string? PreviousName(RemovedEntry? removed) =>
        removed?.Cause == RemovalCause.Disconnected ? removed.Name : null;

    private static bool IsHostLocked(RaffleSession session, string hostHash) =>
        string.Equals(session.HostCredentialHash, hostHash, StringComparison.Ordinal);

    private static EntryState StateLocked(RaffleSession session, Entrant entrant) =>
        new(session.Version, session.Name, entrant.Name, HasWonLocked(session, entrant), Removed: null);

    /// <summary>
    /// CAP-05-BR-09, plan A12: a landed win in this session, in any round. A win still revealing doesn't
    /// count, so no phone learns of it before the landing (CAP-05-DEC-09).
    /// </summary>
    private static bool HasWonLocked(RaffleSession session, Entrant entrant) =>
        session.Wins.Exists(w => w.Landed && w.EntrantId == entrant.EntrantId);

    private static List<Change> ChangesLocked(List<RaffleSession> dirty) =>
        dirty.Distinct().Select(ChangedLocked).ToList();

    private void Publish(List<Change> changes)
    {
        foreach (var change in changes)
        {
            Publish(change);
        }
    }

    /// <summary>
    /// Disposing unsubscribes this circuit's subscriber, unless a later attach from the same circuit
    /// already replaced it (pre-build review m5). It doesn't detach the circuit: that is
    /// <see cref="EntrantDetached"/>.
    /// </summary>
    private sealed class EntrySubscription(RaffleSessionStore store, Entrant entrant, string circuitId, EntrySubscriber subscriber)
        : IDisposable
    {
        public void Dispose()
        {
            lock (store.Gate)
            {
                if (entrant.Subscribers.TryGetValue(circuitId, out var current) && ReferenceEquals(current, subscriber))
                {
                    entrant.Subscribers.Remove(circuitId);
                }
            }
        }
    }
}
