namespace PickAName.Core.Sessions;

/// <summary>Why a device's entry is gone (CAP-04-BR-07, CAP-06-BR-06 to BR-08; manage-entrants plan A2).</summary>
public enum RemovalCause
{
    /// <summary>Disconnected too long: CAP-04-BR-06, CAP-04-WARN-05.</summary>
    Disconnected,
    /// <summary>The host removed it and it may enter again: CAP-06-BR-06, CAP-06-WARN-02.</summary>
    Host,
    /// <summary>The host removed and blocked it: CAP-06-BR-07, CAP-06-WARN-03.</summary>
    Blocked,
    /// <summary>The host lifted the block: the plain form, and entering is still a re-entry (CAP-06-BR-08).</summary>
    Unblocked,
}

/// <summary>Why an entry was removed, with the words its phone shows (manage-entrants plan A4).</summary>
public sealed record RemovalNotice(RemovalCause Cause, string Message);

/// <summary>
/// What an entrant's phone shows (plan A7): the session's version, so a view can drop a stale one
/// (<c>SnapshotSequencer.Accept(long)</c>), the session name, the entrant's name, whether they have won
/// (CAP-05-BR-09; false until CAP-05 Phase 3) and, once the entry is removed (CAP-04-UC-03,
/// CAP-06-UC-01), why; the name is then the previous name.
/// </summary>
public sealed record EntryState(long Version, string? SessionName, string EntrantName, bool HasWon, RemovalNotice? Removed);

/// <summary>An entrant as the Development test endpoint reports it (plan A17, pre-build review M1).</summary>
public sealed record EntrantTestRow(string EntrantId, string Name, bool Connected, bool HasWon);
