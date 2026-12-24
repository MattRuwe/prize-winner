namespace PickAName.Core.Sessions;

/// <summary>The messages the session engine returns, in the spec's words where the spec has them.</summary>
public static class SessionMessages
{
    /// <summary>CAP-03-WARN-01, with the configured CAP-03-CFG-03 value.</summary>
    public static string NameTooLong(int maxNameLength) => $"Session names can be up to {maxNameLength} characters.";

    /// <summary>CAP-03-WARN-04.</summary>
    public const string SessionEnded = "This session has ended.";

    /// <summary>CAP-03-WARN-06 (CAP-03-UC-06).</summary>
    public const string LinkCopied = "Link copied.";

    /// <summary>CAP-03-WARN-07, followed by the join link (CAP-03-UC-06 2.exc.1).</summary>
    public const string CopyFailed = "Couldn't copy the link. Select it here and copy it:";

    /// <summary>Not shown by any screen (only the host screen offers End); CAP-03-BR-03.</summary>
    public const string NotTheHost = "Only the browser that created this session can end it.";
}

/// <summary>CAP-04-WARN-01 to WARN-05 and WARN-07 to WARN-09, in the spec's words, with the configured numbers.</summary>
public static class EntryMessages
{
    /// <summary>CAP-04-WARN-01.</summary>
    public const string NameEmpty = "Enter your name to join.";

    /// <summary>CAP-04-WARN-02, with the configured CAP-04-CFG-02 value.</summary>
    public static string NameTooLong(int maxEntrantNameLength) => $"Names can be up to {maxEntrantNameLength} characters.";

    /// <summary>CAP-04-WARN-03.</summary>
    public const string NameTaken = "Someone here is already using that name. Try adding an initial or a nickname.";

    /// <summary>CAP-04-WARN-04 (CAP-04-BR-04, CAP-03-BR-11).</summary>
    public const string SessionFull =
        "This session is full, so no more entries can be accepted. You can try again later in case a place opens up.";

    /// <summary>CAP-04-WARN-05, with the configured CAP-04-CFG-01 value (plan A15).</summary>
    public static string Removed(int removalDelaySeconds) =>
        $"You were removed from the drawing because your phone was disconnected for more than {RemovalDelayText.Format(removalDelaySeconds)}. Enter your name to join again.";

    /// <summary>CAP-04-WARN-07 (CAP-04-BR-14).</summary>
    public const string CodeInvalid = "Enter the 6-digit code shown on the host's screen.";

    /// <summary>CAP-04-WARN-08 (CAP-04-BR-15).</summary>
    public const string CodeNotFound = "No session is using that code. Check the code and try again.";

    /// <summary>CAP-04-WARN-09, with the configured CAP-04-CFG-04 value (CAP-04-BR-16).</summary>
    public static string TooManyWrongCodes(int windowSeconds) =>
        $"Too many wrong codes from this network. Scan the QR code instead, or try again in {RemovalDelayText.Format(windowSeconds)}.";

    /// <summary>Not shown by any screen: the host screen never offers the form (CAP-04-BR-09).</summary>
    public const string HostCannotEnter = "The host browser can't enter its own session.";
}

/// <summary>CAP-06-WARN-01 to WARN-04, in the spec's words.</summary>
public static class ManageMessages
{
    /// <summary>CAP-06-WARN-01: the question.</summary>
    public static string RemoveQuestion(string name) => $"Remove {name}?";

    /// <summary>CAP-06-WARN-01: what each choice does.</summary>
    public const string RemoveChoices =
        "Remove lets them join again. Remove and block keeps their phone out until this session ends or you unblock them.";

    /// <summary>CAP-06-WARN-01: only when they have a landed win.</summary>
    public const string WinWillBeCleared = "Their win will be cleared.";

    /// <summary>CAP-06-WARN-02 (CAP-06-BR-06).</summary>
    public const string RemovedByHost = "The host removed you from this drawing. Enter your name to join again.";

    /// <summary>CAP-06-WARN-03 (CAP-06-BR-07).</summary>
    public const string Blocked = "The host removed you from this drawing, and you can't join again.";

    /// <summary>CAP-06-WARN-04 (CAP-06-BR-03).</summary>
    public static string AlreadyLeft(string name) => $"{name} has already left the drawing.";
}

/// <summary>CAP-05-WARN-01, in the spec's words.</summary>
public static class DrawMessages
{
    /// <summary>CAP-05-WARN-01 (CAP-05-BR-05): everyone has won in the current round.</summary>
    public const string EveryoneHasWon = "Everyone has won once. The next draw includes everyone again.";
}

public enum CreateOutcome
{
    Created,
    /// <summary>CAP-03-BR-01, CAP-03-WARN-01.</summary>
    NameTooLong,
    /// <summary>CAP-03-BR-04, UC-01 5.alt.1: the browser hosts another live session (plan A22).</summary>
    AlreadyHosting,
}

/// <summary>What <see cref="RaffleSessionService.Create"/> did (PR-ARCH-05).</summary>
public sealed record CreateSessionResult(
    CreateOutcome Outcome,
    string? ErrorMessage,
    RaffleSessionSnapshot? Session,
    string? HostedSessionId,
    string? HostedSessionName)
{
    public bool Success => Outcome == CreateOutcome.Created;

    internal static CreateSessionResult Created(RaffleSessionSnapshot session) =>
        new(CreateOutcome.Created, null, session, null, null);

    internal static CreateSessionResult NameTooLong(int max) =>
        new(CreateOutcome.NameTooLong, SessionMessages.NameTooLong(max), null, null, null);

    internal static CreateSessionResult AlreadyHosting(string sessionId, string? name) =>
        new(CreateOutcome.AlreadyHosting, null, null, sessionId, name);
}

public enum EndOutcome
{
    Ended,
    /// <summary>Unknown, malformed or already ended (CAP-03-BR-07).</summary>
    SessionNotFound,
    /// <summary>Another browser (CAP-03-BR-03).</summary>
    NotTheHost,
}

public sealed record EndSessionResult(EndOutcome Outcome, string? ErrorMessage)
{
    public bool Success => Outcome == EndOutcome.Ended;
}

/// <summary>How an entry attempt ended (CAP-04-UC-01, plan A4).</summary>
public enum EntryOutcome
{
    /// <summary>The device holds an entry: made now (<see cref="EntryResult.Created"/>) or earlier (CAP-04-BR-03).</summary>
    Entered,
    /// <summary>CAP-04-BR-01, WARN-01.</summary>
    Empty,
    /// <summary>CAP-04-BR-01, WARN-02.</summary>
    TooLong,
    /// <summary>CAP-04-BR-02, WARN-03.</summary>
    NameTaken,
    /// <summary>CAP-04-BR-04, WARN-04.</summary>
    Full,
    /// <summary>Unknown, malformed or ended: CAP-04-BR-10, CAP-03-WARN-04.</summary>
    Ended,
    /// <summary>CAP-04-BR-09: the session's own host browser.</summary>
    HostCannotEnter,
    /// <summary>CAP-06-BR-07, CAP-06-WARN-03: the host blocked the device.</summary>
    Blocked,
}

/// <summary>
/// What <see cref="RaffleSessionService.TryEnter"/> did (PR-ARCH-05). On <see cref="EntryOutcome.Entered"/>
/// the tab's circuit is attached to the entry and subscribed to it; dispose <see cref="Subscription"/>
/// when the view goes (plan A5).
/// </summary>
public sealed record EntryResult(
    EntryOutcome Outcome,
    string? ErrorMessage,
    bool Created,
    string? EntrantId,
    EntryState? State,
    IDisposable? Subscription)
{
    public bool Success => Outcome == EntryOutcome.Entered;

    internal static EntryResult Refused(EntryOutcome outcome, string message) => new(outcome, message, false, null, null, null);
}

/// <summary>How a typed join code was answered (CAP-04-UC-04 step 3; join-code plan A3).</summary>
public enum JoinByCodeOutcome
{
    /// <summary>A live session has the code (CAP-04-BR-15).</summary>
    Found,
    /// <summary>Not 6 digits: CAP-04-BR-14, WARN-07. Not counted.</summary>
    Invalid,
    /// <summary>No live session has it: CAP-04-BR-15, WARN-08. Counted.</summary>
    NotFound,
    /// <summary>The connection has to wait: CAP-04-BR-16, WARN-09. The code wasn't looked up.</summary>
    Waiting,
}

/// <summary>What <see cref="RaffleSessionService.JoinByCode"/> answered (PR-ARCH-05). <see cref="SessionId"/> only when found.</summary>
public sealed record JoinByCodeResult(JoinByCodeOutcome Outcome, string? ErrorMessage, string? SessionId)
{
    public bool Success => Outcome == JoinByCodeOutcome.Found;

    internal static JoinByCodeResult Refused(JoinByCodeOutcome outcome, string message) => new(outcome, message, null);
}

/// <summary>What a join link shows this browser (CAP-04-UC-01 1.alt.1 to 1.alt.3, 1.exc.1; UC-02; plan A4).</summary>
public enum OpenEntryOutcome
{
    /// <summary>CAP-03-WARN-04.</summary>
    Ended,
    /// <summary>The session's host browser: the host screen (CAP-04-BR-09).</summary>
    Host,
    /// <summary>The device's entry: the entered view (CAP-04-BR-03).</summary>
    Entered,
    /// <summary>
    /// The entry form; after a removal, with CAP-04-WARN-05 and the previous name (CAP-04-BR-07) or
    /// CAP-06-WARN-02 and no name (CAP-06-BR-06).
    /// </summary>
    Form,
    /// <summary>The host blocked the device: CAP-06-WARN-03 and no form (CAP-06-BR-07).</summary>
    Blocked,
}

/// <summary>
/// The answer to <see cref="RaffleSessionService.OpenEntry"/>. Read-only: nothing is attached or
/// subscribed (plan A5). <see cref="Removed"/> says why the device is out and what its phone shows;
/// <see cref="RemovedPreviousName"/> is set only after a disconnect (CAP-04-BR-07, CAP-06-BR-06).
/// </summary>
public sealed record OpenEntryResult(
    OpenEntryOutcome Outcome,
    string? SessionName,
    EntryState? State,
    string? RemovedPreviousName,
    RemovalNotice? Removed);

/// <summary>How <see cref="RaffleSessionService.AttachEntry"/> ended (plan A5).</summary>
public enum AttachEntryOutcome
{
    /// <summary>Attached and subscribed.</summary>
    Entered,
    /// <summary>The entry was removed in between: the form with CAP-04-WARN-05 or CAP-06-WARN-02. Nothing attached.</summary>
    Removed,
    /// <summary>The device was blocked in between: CAP-06-WARN-03 and no form. Nothing attached.</summary>
    Blocked,
    /// <summary>The device holds no entry and has nothing to be told: the plain form. Nothing attached.</summary>
    NoEntry,
    /// <summary>CAP-03-WARN-04. Nothing attached.</summary>
    Ended,
}

public sealed record AttachEntryResult(
    AttachEntryOutcome Outcome,
    string? EntrantId,
    EntryState? State,
    IDisposable? Subscription,
    string? RemovedPreviousName,
    RemovalNotice? Removed);

/// <summary>How a removal by the host ended (CAP-06-UC-01; manage-entrants plan A1). Every refusal changes nothing.</summary>
public enum RemovePersonOutcome
{
    /// <summary>Removed, and blocked when asked (CAP-06-UC-01 steps 7 and 6.alt.1).</summary>
    Removed,
    /// <summary>Unknown, malformed or ended (CAP-06-UC-01 6.exc.4).</summary>
    SessionNotFound,
    /// <summary>Not the session's host browser, or no credential (CAP-06-BR-01).</summary>
    NotTheHost,
    /// <summary>CAP-06-BR-05, UC-01 6.exc.2.</summary>
    RevealInProgress,
    /// <summary>The entry picked is gone (CAP-06-BR-03); the panel shows CAP-06-WARN-04 with the name it picked.</summary>
    AlreadyGone,
}

/// <summary>What <see cref="RaffleSessionService.RemoveByHost"/> did (PR-ARCH-05).</summary>
public sealed record RemovePersonResult(RemovePersonOutcome Outcome)
{
    public bool Success => Outcome == RemovePersonOutcome.Removed;
}

/// <summary>How an unblock ended (CAP-06-UC-02; manage-entrants plan A1).</summary>
public enum UnblockOutcome
{
    Unblocked,
    /// <summary>Unknown, or already lifted in another host tab: nothing changes, and it's no error (CAP-06-UC-02 2.alt.1).</summary>
    NotBlocked,
    /// <summary>Unknown, malformed or ended.</summary>
    SessionNotFound,
    /// <summary>Not the session's host browser, or no credential (CAP-06-BR-01).</summary>
    NotTheHost,
}

/// <summary>What <see cref="RaffleSessionService.Unblock"/> did (PR-ARCH-05). Success: the device isn't blocked now.</summary>
public sealed record UnblockResult(UnblockOutcome Outcome)
{
    public bool Success => Outcome is UnblockOutcome.Unblocked or UnblockOutcome.NotBlocked;
}

/// <summary>How a draw request ended (CAP-05-UC-01, plan A9). Every refusal changes nothing.</summary>
public enum DrawOutcome
{
    /// <summary>A win is recorded and the reveal started (CAP-05-UC-01 steps 2 to 4).</summary>
    Started,
    /// <summary>Not the session's host browser, or no credential (CAP-05-BR-01).</summary>
    NotHost,
    /// <summary>CAP-05-BR-06, UC-01 1.exc.1 and 2.exc.1.</summary>
    NoEntrants,
    /// <summary>CAP-05-BR-06, UC-01 1.exc.2.</summary>
    RevealInProgress,
    /// <summary>The post-landing lockout is in force (CAP-05-BR-13).</summary>
    Locked,
    /// <summary>Unknown, malformed or ended (CAP-05-BR-10).</summary>
    Ended,
    /// <summary>The session is in the enlarged QR view (CAP-03-BR-14, CAP-05-BR-06; big-qr plan A3).</summary>
    QrEnlarged,
}

/// <summary>How a switch between the enlarged QR view and the standard view ended (CAP-03-UC-05; big-qr plan A2).</summary>
public enum QrViewOutcome
{
    /// <summary>The session is in the requested view now, switched or already there.</summary>
    Applied,
    /// <summary>Unknown, malformed or ended (CAP-03-BR-07).</summary>
    SessionNotFound,
    /// <summary>Not the session's host browser, or no credential (CAP-03-BR-03).</summary>
    NotTheHost,
    /// <summary>Enlarge while a reveal plays (CAP-03-UC-05 5.alt.1, CAP-05-BR-07).</summary>
    RevealInProgress,
}

/// <summary>What <see cref="RaffleSessionService.SetQrEnlarged"/> did (PR-ARCH-05). A refusal changes nothing and shows no message.</summary>
public sealed record QrViewResult(QrViewOutcome Outcome)
{
    public bool Success => Outcome == QrViewOutcome.Applied;
}

/// <summary>What <see cref="RaffleSessionService.Draw"/> did (PR-ARCH-05). The winner isn't in it (CAP-05-BR-07).</summary>
public sealed record DrawResult(DrawOutcome Outcome, int? DrawNumber)
{
    public bool Success => Outcome == DrawOutcome.Started;
}

/// <summary>
/// A session's draw as the Development test endpoint reports it (pre-build review Phase 3, m5). State
/// is "Ready", "Revealing" or "Locked" (Ready inside the post-landing lockout).
/// </summary>
public sealed record DrawTestState(
    int DrawNumber,
    string State,
    bool CanDraw,
    int PoolRound,
    string? LandedWinnerEntrantId,
    string? RevealingEntrantId,
    long? MsSinceLanding,
    long? LockoutRemainingMs);

/// <summary>What a page shows for a join link (CAP-03-BR-03, BR-07, BR-12; plan A6).</summary>
public enum ViewerRole
{
    Host,
    Entrant,
    /// <summary>Unknown, malformed or ended: CAP-03-WARN-04.</summary>
    Ended,
}

/// <summary>The answer to a host tab attaching to presence (plan A8, pre-build review m3).</summary>
public enum HostAttachResult
{
    Attached,
    /// <summary>The session is gone; nothing was attached, and the tab should show CAP-03-WARN-04.</summary>
    SessionEnded,
}

/// <summary>
/// The answer to <see cref="RaffleSessionService.Subscribe"/>: the current snapshot and a subscription
/// to dispose, or, when the session has already ended, neither (plan A7).
/// </summary>
public sealed record SubscribeResult(RaffleSessionSnapshot? Snapshot, IDisposable? Subscription)
{
    public bool IsEnded => Snapshot is null;

    internal static readonly SubscribeResult Ended = new(null, null);
}
