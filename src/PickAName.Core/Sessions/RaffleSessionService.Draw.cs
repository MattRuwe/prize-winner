namespace PickAName.Core.Sessions;

/// <summary>
/// CAP-05 Draw Winners over CAP-03's engine (plan A1, A9, A10, A13): the draw at the press, the reveal
/// and its landing timer, the post-landing lockout and its unlock timer, and the wins of a removed
/// entrant. Every check and the change it decides share the store's one lock; subscribers and activity
/// events are called after it is released (CAP-03 plan A1, A7).
/// </summary>
public sealed partial class RaffleSessionService
{
    /// <summary>
    /// CAP-05-UC-01 steps 1 to 4 (plan A9, A10). Under the lock: the session is live (CAP-05-BR-10), the
    /// browser is its host (BR-01), it has entrants, no reveal is playing and the post-landing lockout
    /// is over (BR-06, BR-13). Otherwise nothing changes, so simultaneous presses in two tabs make one
    /// win (AC-05-10). On success the winner is fixed now (BR-08), the win is recorded unlanded, every
    /// host tab is told a reveal ends at a given time, and a one-shot timer lands it. The winner isn't
    /// in the result or the snapshot until then (BR-07).
    /// </summary>
    public DrawResult Draw(string? sessionId, string? browserCredential)
    {
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return new DrawResult(DrawOutcome.Ended, null);
        }

        // CAP-05-BR-01: no credential is never the host's (pre-build review Phase 3, m4); hash outside the lock.
        var hostHash = string.IsNullOrEmpty(browserCredential) ? null : HostCredential.Hash(browserCredential);
        Change change;
        (string SessionId, int RoundNumber, int DrawNumber, int EligibleCount, int EntrantCount, bool StartedNewRound) drawn;
        lock (_store.Gate)
        {
            var session = _store.Find(sessionId!);
            if (session is null)
            {
                // CAP-05-BR-10: after the end no draw is accepted.
                return new DrawResult(DrawOutcome.Ended, null);
            }

            if (hostHash is null || !IsHostLocked(session, hostHash))
            {
                return new DrawResult(DrawOutcome.NotHost, null);
            }

            // CAP-03-BR-14, CAP-05-BR-06: no draw while the session is in the enlarged QR view, checked
            // before anything is picked, so a stale tab's press changes nothing (big-qr plan A3).
            if (session.QrEnlarged)
            {
                return new DrawResult(DrawOutcome.QrEnlarged, null);
            }

            // CAP-05-BR-06: entrants, Ready, and (BR-13) the lockout over; a refusal changes nothing.
            if (session.Entrants.Count == 0)
            {
                return new DrawResult(DrawOutcome.NoEntrants, null);
            }

            if (session.DrawState == DrawState.Revealing)
            {
                return new DrawResult(DrawOutcome.RevealInProgress, null);
            }

            if (session.LockoutDrawNumber is not null)
            {
                return new DrawResult(DrawOutcome.Locked, null);
            }

            // CAP-05-CALC-01, BR-02 to BR-04: picked before anything changes, so a failing source leaves
            // the session as it was.
            var choice = DrawPool.Choose(
                session.Entrants.Select(e => e.EntrantId).ToArray(),
                session.Wins.Select(w => w.ToPoolWin()),
                session.PoolRound,
                _random)!;

            var now = _time.GetTimestamp();
            session.PoolRound = choice.PoolRound;
            session.DrawCount++;
            session.Wins.Add(new Win
            {
                WinId = Guid.NewGuid().ToString("N"),
                EntrantId = choice.EntrantId,
                PoolRound = choice.PoolRound,
                DrawNumber = session.DrawCount,
                DrawnAt = now,
            });

            // CAP-05-UC-01 step 4: the previous winner's overlay clears as the reveal starts (AC-05-13).
            session.ShownWinId = null;
            session.DrawState = DrawState.Revealing;

            // CAP-05-BR-07, CFG-01: the reveal lasts the configured time from the press, on the
            // timestamp clock (pre-build review Phase 3, m4).
            session.RevealEndsAt = now + (_options.RevealDurationSeconds * _time.TimestampFrequency);
            session.LandingTimer?.Dispose();
            session.LandingTimer = _time.CreateTimer(
                OnLandingTimer,
                new DrawTicket(session.Id, session.DrawCount),
                TimeSpan.FromSeconds(_options.RevealDurationSeconds),
                Timeout.InfiniteTimeSpan);

            change = ChangedLocked(session);
            drawn = (session.Id, choice.PoolRound, session.DrawCount, choice.EligibleCount, session.Entrants.Count, choice.StartedNewRound);
        }

        // CAP-03-IF-03: every host tab starts the reveal. No entrant's phone hears anything (CAP-05-BR-09).
        Publish(change);

        // CAP-05-AE-01, DEC-14: a successful draw only.
        _activity.WinnerDrawn(drawn.SessionId, drawn.RoundNumber, drawn.DrawNumber, drawn.EligibleCount, drawn.EntrantCount,
            drawn.StartedNewRound);
        return new DrawResult(DrawOutcome.Started, drawn.DrawNumber);
    }

    /// <summary>Which draw a landing or unlock timer was started for (plan A10).</summary>
    internal sealed record DrawTicket(string SessionId, int DrawNumber);

    /// <summary>A timer callback catches and logs its own failures; nothing is thrown onto the timer thread (plan A6, A10).</summary>
    private void OnLandingTimer(object? state)
    {
        try
        {
            LandIfStillRevealing((DrawTicket)state!);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Landing a reveal failed");
        }
    }

    private void OnUnlockTimer(object? state)
    {
        try
        {
            UnlockIfStillLocked((DrawTicket)state!);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ending a post-landing lockout failed");
        }
    }

    /// <summary>
    /// CAP-05-UC-01 steps 6 to 8 (plan A10). Lands the reveal only if the session is live, still
    /// Revealing for this draw number and the win still exists (CAP-05-BR-10, BR-11). Like the removal
    /// timer, it trusts the draw number, not the clock: a timer may fire a few milliseconds before a
    /// timestamp says the reveal is over, and a check that skipped the landing then would leave the
    /// session Revealing for good. Then every host tab shows the overlay and the winner's phone shows
    /// the win (BR-09), after the lock.
    /// </summary>
    internal bool LandIfStillRevealing(DrawTicket ticket)
    {
        Change change;
        (EntrySubscriber[] Subscribers, EntryState State) winner;
        lock (_store.Gate)
        {
            var session = _store.Find(ticket.SessionId);
            if (session is null || session.DrawState != DrawState.Revealing || session.DrawCount != ticket.DrawNumber)
            {
                return false;
            }

            var win = session.Wins.Find(w => w.DrawNumber == ticket.DrawNumber);
            var entrant = win is null ? null : session.Entrants.Find(e => e.EntrantId == win.EntrantId);
            if (win is null || entrant is null)
            {
                return false;
            }

            var now = _time.GetTimestamp();
            win.Landed = true;
            win.LandedAt = now;
            session.ShownWinId = win.WinId;
            session.DrawState = DrawState.Ready;
            session.RevealEndsAt = null;
            session.LandingTimer?.Dispose();
            session.LandingTimer = null;

            // CAP-05-BR-13, CFG-02: Show Winner stays disabled until the unlock timer's callback says
            // otherwise; 0 means no lockout. LockedUntil is for the test endpoint only (pre-build
            // review Phase 3, M1).
            if (_options.PostLandingLockoutSeconds > 0)
            {
                session.LockoutDrawNumber = ticket.DrawNumber;
                session.LockedUntil = now + (_options.PostLandingLockoutSeconds * _time.TimestampFrequency);
                session.UnlockTimer?.Dispose();
                session.UnlockTimer = _time.CreateTimer(
                    OnUnlockTimer,
                    ticket,
                    TimeSpan.FromSeconds(_options.PostLandingLockoutSeconds),
                    Timeout.InfiniteTimeSpan);
            }

            change = ChangedLocked(session);
            winner = (entrant.Subscribers.Values.ToArray(), StateLocked(session, entrant));
        }

        // CAP-05-BR-07: the overlay on every host tab. CAP-05-BR-09, IF-01: the winner's phone only.
        Publish(change);
        NotifyEntry(winner.Subscribers, winner.State, ticket.SessionId);
        return true;
    }

    /// <summary>
    /// CAP-05-BR-13: ends the lockout started by this draw's landing, if it is still in force, and
    /// bumps the version so every host tab enables Show Winner. The callback is authoritative: CanDraw
    /// and Draw read only the state it clears, never the clock (pre-build review Phase 3, M1).
    /// </summary>
    internal bool UnlockIfStillLocked(DrawTicket ticket)
    {
        Change change;
        lock (_store.Gate)
        {
            var session = _store.Find(ticket.SessionId);
            if (session is null || session.LockoutDrawNumber != ticket.DrawNumber)
            {
                return false;
            }

            ClearLockoutLocked(session);
            change = ChangedLocked(session);
        }

        Publish(change);
        return true;
    }

    /// <summary>
    /// CAP-05-BR-11, UC-03, plan A13, inside <see cref="RemoveLocked"/>: every win of the entrant goes.
    /// If one is the shown win, the overlay clears and the lockout with it, so Show Winner is enabled
    /// at once where entrants remain (pre-build review Phase 3, m4). If one is the reveal in progress,
    /// the reveal stops without landing and its timer goes (UC-01 5.exc.2). An earlier winner's removal
    /// leaves the overlay (UC-03 2.alt.1). Nothing is redrawn.
    /// </summary>
    private static void RemoveWinsLocked(RaffleSession session, Entrant entrant)
    {
        foreach (var win in session.Wins.Where(w => w.EntrantId == entrant.EntrantId).ToList())
        {
            session.Wins.Remove(win);
            if (win.WinId == session.ShownWinId)
            {
                session.ShownWinId = null;
                ClearLockoutLocked(session);
            }

            if (session.DrawState == DrawState.Revealing && win.DrawNumber == session.DrawCount)
            {
                session.DrawState = DrawState.Ready;
                session.RevealEndsAt = null;
                session.LandingTimer?.Dispose();
                session.LandingTimer = null;
            }
        }
    }

    private static void ClearLockoutLocked(RaffleSession session)
    {
        session.LockoutDrawNumber = null;
        session.LockedUntil = null;
        session.UnlockTimer?.Dispose();
        session.UnlockTimer = null;
    }

    /// <summary>
    /// CAP-03-BR-06, CAP-05-BR-10: an ended or reset session's draw goes with its landing and unlock
    /// timers and its wins (pre-build review Phase 3, m2).
    /// </summary>
    private static void DiscardDrawLocked(RaffleSession session)
    {
        session.LandingTimer?.Dispose();
        session.LandingTimer = null;
        ClearLockoutLocked(session);
        session.DrawState = DrawState.Ready;
        session.RevealEndsAt = null;
        session.ShownWinId = null;
        session.Wins.Clear();
    }

    private void NotifyEntry(EntrySubscriber[] subscribers, EntryState state, string sessionId)
    {
        foreach (var subscriber in subscribers)
        {
            try
            {
                subscriber.OnChanged(state);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An entrant subscriber failed on a landing in {SessionId}", sessionId);
            }
        }
    }

    /// <summary>
    /// The Development test endpoint's view of a session's draw (pre-build review Phase 3, m5). Null
    /// when unknown or ended. The remaining lockout is read from the clock here, for reporting only.
    /// </summary>
    public DrawTestState? GetDrawTestState(string? sessionId)
    {
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return null;
        }

        lock (_store.Gate)
        {
            var session = _store.Find(sessionId!);
            if (session is null)
            {
                return null;
            }

            var now = _time.GetTimestamp();
            var shown = session.ShownWinId is null ? null : session.Wins.Find(w => w.WinId == session.ShownWinId);
            var revealing = session.DrawState == DrawState.Revealing ? session.Wins.Find(w => w.DrawNumber == session.DrawCount) : null;
            var state = session.DrawState == DrawState.Revealing ? "Revealing"
                : session.LockoutDrawNumber is not null ? "Locked"
                : "Ready";
            long? sinceLanding = shown?.LandedAt is { } landedAt ? (long)_time.GetElapsedTime(landedAt, now).TotalMilliseconds : null;
            long? lockoutRemaining = session.LockedUntil is { } until
                ? Math.Max(0, (long)_time.GetElapsedTime(now, until).TotalMilliseconds)
                : null;
            return new DrawTestState(session.DrawCount, state, session.CanDraw, session.PoolRound, shown?.EntrantId,
                revealing?.EntrantId, sinceLanding, lockoutRemaining);
        }
    }
}
