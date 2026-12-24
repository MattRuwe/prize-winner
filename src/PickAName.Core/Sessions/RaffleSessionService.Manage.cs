namespace PickAName.Core.Sessions;

/// <summary>
/// CAP-06 Manage Entrants (manage-entrants plan A1): the host removes a person, with or without a block
/// (UC-01), and unblocks them (UC-02). Every check and the change it decides share the store's one lock;
/// subscribers, watchers and activity events are called after it is released.
/// </summary>
public sealed partial class RaffleSessionService
{
    /// <summary>
    /// CAP-06-UC-01 steps 6 to 9: removes the exact entry the host picked, by its id, so a later entry
    /// under the same name is never touched (CAP-06-BR-03). Refused, changing nothing, for an unknown or
    /// ended session, any other browser (BR-01), a reveal in progress (BR-05) and an entry already gone,
    /// in that order. The removal is the disconnect removal with another cause (BR-04, plan A3): the name,
    /// the place and the wins go, and the host tabs and the person's phone are told.
    /// </summary>
    public RemovePersonResult RemoveByHost(string? sessionId, string? hostCredential, string entrantId, bool block)
    {
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return new RemovePersonResult(RemovePersonOutcome.SessionNotFound);
        }

        var hostHash = string.IsNullOrEmpty(hostCredential) ? null : HostCredential.Hash(hostCredential);
        Removal removal;
        int entrantCount;
        bool hadWon;
        lock (_store.Gate)
        {
            var session = _store.Find(sessionId!);
            if (session is null)
            {
                return new RemovePersonResult(RemovePersonOutcome.SessionNotFound);
            }

            if (hostHash is null || !IsHostLocked(session, hostHash))
            {
                return new RemovePersonResult(RemovePersonOutcome.NotTheHost);
            }

            if (session.DrawState == DrawState.Revealing)
            {
                return new RemovePersonResult(RemovePersonOutcome.RevealInProgress);
            }

            var entrant = session.Entrants.Find(e => e.EntrantId == entrantId);
            if (entrant is null)
            {
                return new RemovePersonResult(RemovePersonOutcome.AlreadyGone);
            }

            hadWon = HasWonLocked(session, entrant);
            removal = RemoveLocked(session, [entrant], block ? RemovalCause.Blocked : RemovalCause.Host);
            entrantCount = session.Entrants.Count;
        }

        Publish(removal);

        // CAP-06-AE-01, CAP-06-DEC-11: a successful removal only.
        _activity.EntrantRemovedByHost(sessionId!, entrantCount, block, hadWon);
        return new RemovePersonResult(RemovePersonOutcome.Removed);
    }

    /// <summary>
    /// CAP-06-UC-02 steps 2 to 4: lifts one block, at any time, a reveal included (CAP-06-BR-05). The
    /// device keeps its record, as Unblocked, so entering again is still a re-entry (BR-08). A block
    /// already lifted in another host tab changes nothing and is no error (2.alt.1). No activity event
    /// (CAP-06-DEC-11).
    /// </summary>
    public UnblockResult Unblock(string? sessionId, string? hostCredential, string blockId)
    {
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return new UnblockResult(UnblockOutcome.SessionNotFound);
        }

        var hostHash = string.IsNullOrEmpty(hostCredential) ? null : HostCredential.Hash(hostCredential);
        Change change;
        List<BlockWatcher>? watchers;
        lock (_store.Gate)
        {
            var session = _store.Find(sessionId!);
            if (session is null)
            {
                return new UnblockResult(UnblockOutcome.SessionNotFound);
            }

            if (hostHash is null || !IsHostLocked(session, hostHash))
            {
                return new UnblockResult(UnblockOutcome.NotTheHost);
            }

            var (deviceKey, blocked) = session.RemovedEntries
                .FirstOrDefault(r => r.Value.Cause == RemovalCause.Blocked && r.Value.BlockId == blockId);
            if (blocked is null)
            {
                return new UnblockResult(UnblockOutcome.NotBlocked);
            }

            session.RemovedEntries[deviceKey] = new RemovedEntry(blocked.Name, RemovalCause.Unblocked);
            session.BlockWatchers.Remove(deviceKey, out watchers);
            change = ChangedLocked(session);
        }

        Publish(change);
        foreach (var watcher in watchers ?? [])
        {
            try
            {
                watcher.OnUnblocked();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "A blocked phone failed on an unblock in {SessionId}", sessionId);
            }
        }

        return new UnblockResult(UnblockOutcome.Unblocked);
    }

    /// <summary>
    /// For a tab showing CAP-06-WARN-03: calls <paramref name="onUnblocked"/> once when the host unblocks
    /// this device (CAP-06-UC-02 step 4). Null when the device isn't blocked any more, or the session has
    /// ended; decided under the lock, so an unblock can't fall in between (manage-entrants plan A6).
    /// Dispose it when the tab stops showing the message.
    /// </summary>
    public IDisposable? WatchBlock(string? sessionId, string browserCredential, Action onUnblocked)
    {
        ArgumentException.ThrowIfNullOrEmpty(browserCredential);
        ArgumentNullException.ThrowIfNull(onUnblocked);
        if (!SessionIds.IsWellFormed(sessionId))
        {
            return null;
        }

        var deviceKey = DeviceEntryKey.For(sessionId!, browserCredential);
        lock (_store.Gate)
        {
            var session = _store.Find(sessionId!);
            if (session?.RemovedEntries.GetValueOrDefault(deviceKey)?.Cause != RemovalCause.Blocked)
            {
                return null;
            }

            if (!session.BlockWatchers.TryGetValue(deviceKey, out var watchers))
            {
                session.BlockWatchers[deviceKey] = watchers = [];
            }

            var watcher = new BlockWatcher(onUnblocked);
            watchers.Add(watcher);
            return new BlockWatch(_store, session, deviceKey, watcher);
        }
    }

    private sealed class BlockWatch(RaffleSessionStore store, RaffleSession session, string deviceKey, BlockWatcher watcher)
        : IDisposable
    {
        public void Dispose()
        {
            lock (store.Gate)
            {
                // By reference: two tabs' watchers are never the same one.
                if (session.BlockWatchers.TryGetValue(deviceKey, out var watchers)
                    && watchers.RemoveAll(w => ReferenceEquals(w, watcher)) > 0
                    && watchers.Count == 0)
                {
                    session.BlockWatchers.Remove(deviceKey);
                }
            }
        }
    }
}
