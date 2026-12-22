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

    /// <summary>CAP-03-AE-01 (Create).</summary>
    public void Created(RaffleSessionSnapshot session, bool replacedPreviousSession) =>
        recorder.Record(CreatedAction, "Create", ActivityOutcome.Success,
        [
            new("sessionId", session.SessionId),
            new("hasName", session.Name is not null),
            new("keepDisconnectedEntrants", session.KeepDisconnectedEntrants),
            new("replacedPreviousSession", replacedPreviousSession),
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

    /// <summary>CAP-03-AE-03 (SessionLifecycle).</summary>
    public void Expired(string sessionId, int entrantCount, int winCount) =>
        recorder.Record(ExpiredAction, "SessionLifecycle", ActivityOutcome.Success,
        [
            new("sessionId", sessionId),
            new("entrantCount", entrantCount),
            new("winCount", winCount),
        ]);
}
