namespace PickAName.Core.Sessions;

/// <summary>
/// What an entrant's phone shows (plan A7): the session's version, so a view can drop a stale one
/// (<c>SnapshotSequencer.Accept(long)</c>), the session name, the entrant's name, whether they have won
/// (CAP-05-BR-09; false until CAP-05 Phase 3) and whether the entry was removed (CAP-04-UC-03; the
/// name is then the previous name, for CAP-04-WARN-05).
/// </summary>
public sealed record EntryState(long Version, string? SessionName, string EntrantName, bool HasWon, bool Removed);

/// <summary>An entrant as the Development test endpoint reports it (plan A17, pre-build review M1).</summary>
public sealed record EntrantTestRow(string EntrantId, string Name, bool Connected, bool HasWon);
