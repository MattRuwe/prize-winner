using PickAName.Core.Telemetry;

namespace PickAName.Core.Sessions;

/// <summary>
/// CAP-03-AE-01 to AE-03 (plan A14). Success only (CAP-03-DEC-14). Each carries the session id and
/// the spec's counts and flags, never the session name, an entrant name or the host credential
/// (AC-03-24, PR-SEC-12).
/// </summary>
internal sealed class SessionActivity(IActivityRecorder recorder)
{
    public const string CreatedAction = "RaffleSessionCreated";
    public const string EndedAction = "RaffleSessionEnded";
    public const string ExpiredAction = "RaffleSessionExpired";
    public const string EntrantJoinedAction = "EntrantJoined";
    public const string WinnerDrawnAction = "WinnerDrawn";
    public const string EntrantRemovedByHostAction = "EntrantRemovedByHost";

    /// <summary>CAP-03-AE-01 (Create). The look as text, so the logs show which ones get used (CAP-07-DEC-09).</summary>
    public void Created(RaffleSessionSnapshot session, bool replacedPreviousSession) =>
        recorder.Record(CreatedAction, "Create", ActivityOutcome.Success,
        [
            new("sessionId", session.SessionId),
            new("hasName", session.Name is not null),
            new("keepDisconnectedEntrants", session.KeepDisconnectedEntrants),
            new("replacedPreviousSession", replacedPreviousSession),
            new("look", session.Look.ToString()),
        ]);

    /// <summary>CAP-03-AE-02 (Delete): ended by the host, or replaced.</summary>
    public void Ended(string sessionId, int entrantCount, int winCount, EndReason reason) =>
        recorder.Record(EndedAction, "Delete", ActivityOutcome.Success,
        [
            new("sessionId", sessionId),
            new("entrantCount", entrantCount),
            new("winCount", winCount),
            new("endReason", reason.ToString()),
        ]);

    /// <summary>
    /// CAP-04-AE-01 (Create): a new entrant only, never a return to an entry; reentry is true for a
    /// device whose earlier entry was removed (CAP-04-DEC-13, CAP-04 plan A14). No entrant name.
    /// </summary>
    public void EntrantJoined(string sessionId, int entrantCount, bool reentry) =>
        recorder.Record(EntrantJoinedAction, "Create", ActivityOutcome.Success,
        [
            new("sessionId", sessionId),
            new("entrantCount", entrantCount),
            new("reentry", reentry),
        ]);

    /// <summary>
    /// CAP-05-AE-01 (Create): a successful draw only, at the press (CAP-05-DEC-14). roundNumber keeps the
    /// spec's name for the pool round (plan A9). No entrant name.
    /// </summary>
    public void WinnerDrawn(string sessionId, int roundNumber, int drawNumber, int eligibleCount, int entrantCount,
        bool startedNewRound) =>
        recorder.Record(WinnerDrawnAction, "Create", ActivityOutcome.Success,
        [
            new("sessionId", sessionId),
            new("roundNumber", roundNumber),
            new("drawNumber", drawNumber),
            new("eligibleCount", eligibleCount),
            new("entrantCount", entrantCount),
            new("startedNewRound", startedNewRound),
        ]);

    /// <summary>
    /// CAP-06-AE-01 (Delete): the host removed someone, blocked or not (CAP-06-DEC-11). entrantCount is
    /// after the removal. No entrant name.
    /// </summary>
    public void EntrantRemovedByHost(string sessionId, int entrantCount, bool blocked, bool hadWon) =>
        recorder.Record(EntrantRemovedByHostAction, "Delete", ActivityOutcome.Success,
        [
            new("sessionId", sessionId),
            new("entrantCount", entrantCount),
            new("blocked", blocked),
            new("hadWon", hadWon),
        ]);

    /// <summary>CAP-03-AE-03 (SessionLifecycle).</summary>
    public void Expired(string sessionId, int entrantCount, int winCount) =>
        recorder.Record(ExpiredAction, "SessionLifecycle", ActivityOutcome.Success,
        [
            new("sessionId", sessionId),
            new("entrantCount", entrantCount),
            new("winCount", winCount),
        ]);
}
