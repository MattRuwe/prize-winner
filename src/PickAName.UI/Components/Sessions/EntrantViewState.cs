using PickAName.Core.Sessions;

namespace PickAName.UI.Components.Sessions;

/// <summary>Which of the entrant's screens shows (CAP-04 UI table).</summary>
public enum EntrantScreen
{
    /// <summary>Until the session is found (UI table, Loading state).</summary>
    Connecting,
    /// <summary>The entry form (CAP-04-UC-01).</summary>
    Form,
    /// <summary>The entered view (CAP-04-UC-01 step 6, UC-02 step 3).</summary>
    Entered,
    /// <summary>CAP-03-WARN-04 in place of everything (CAP-04-BR-10).</summary>
    Ended,
    /// <summary>CAP-06-WARN-03 and no form: the host blocked the device (CAP-06-BR-07).</summary>
    Blocked,
    /// <summary>The session's own host browser (CAP-04-BR-09): the page reloads into the host screen.</summary>
    Host,
}

/// <summary>
/// What the entrant's phone shows, and where each message goes (CAP-04 plan Phase 2; PR-UI-03): the
/// session engine's answers (<see cref="OpenEntryResult"/>, <see cref="AttachEntryResult"/>,
/// <see cref="EntryResult"/>, <see cref="EntryState"/>) mapped to a screen. Pure, so it is unit-tested
/// without a component; the rules themselves are the engine's.
/// </summary>
/// <param name="SessionName">"Session: &lt;name&gt;" when the session has one (AC-04-01, AC-04-02).</param>
/// <param name="EntrantName">The entered view's name (UC-01 step 6).</param>
/// <param name="NameError">Under the name field: CAP-04-WARN-01 to WARN-03.</param>
/// <param name="EntryError">Beside Join Session: CAP-04-WARN-04.</param>
/// <param name="RemovedNotice">
/// Above the form: CAP-04-WARN-05 (CAP-04-BR-07) or CAP-06-WARN-02 (CAP-06-BR-06). On the Blocked screen:
/// CAP-06-WARN-03.
/// </param>
/// <param name="Prefill">
/// What to put in the field: the previous name after a disconnect removal, or an empty text after a removal
/// by the host (CAP-06-BR-06, BR-08). Null leaves the field as typed.
/// </param>
/// <param name="HasWon">
/// The entered view's "You are the winner!" (CAP-05-BR-09, UC-02; plan A12; pre-build review Phase 4,
/// m3): the entrant has a landed win in this session. Never on the form.
/// </param>
public sealed record EntrantViewState(
    EntrantScreen Screen,
    string? SessionName,
    string? EntrantName,
    string? NameError,
    string? EntryError,
    string? RemovedNotice,
    string? Prefill,
    bool HasWon = false)
{
    public static EntrantViewState Connecting { get; } = new(EntrantScreen.Connecting, null, null, null, null, null, null);

    /// <summary>CAP-03-WARN-04 (CAP-04-BR-10, UC-01 1.exc.1 and 4.exc.5, UC-02 2.alt.2).</summary>
    public static EntrantViewState Ended { get; } = new(EntrantScreen.Ended, null, null, null, null, null, null);

    private static EntrantViewState Host { get; } = new(EntrantScreen.Host, null, null, null, null, null, null);

    /// <summary>The plain entry form (UC-01 step 2).</summary>
    public static EntrantViewState Form(string? sessionName) =>
        new(EntrantScreen.Form, sessionName, null, null, null, null, null);

    /// <summary>
    /// The entered view: the session's name, the entrant's name, no control (CAP-04-BR-08), and the win
    /// once it has landed (CAP-05-BR-09).
    /// </summary>
    public static EntrantViewState Entered(EntryState state) =>
        new(EntrantScreen.Entered, state.SessionName, state.EntrantName, null, null, null, null, state.HasWon);

    /// <summary>
    /// An entry that is gone, by why (CAP-04-UC-01 1.alt.2, 1.alt.4, 1.alt.5): after a disconnect, WARN-05
    /// above the form and the previous name in the field (CAP-04-BR-07); after a removal by the host,
    /// CAP-06-WARN-02 and an empty field (CAP-06-BR-06); blocked, CAP-06-WARN-03 and no form (CAP-06-BR-07).
    /// </summary>
    private static EntrantViewState Removed(string? sessionName, string? previousName, RemovalNotice notice) => notice.Cause switch
    {
        RemovalCause.Blocked => Blocked(sessionName, notice.Message),
        RemovalCause.Disconnected => new(EntrantScreen.Form, sessionName, null, null, null, notice.Message, previousName),
        _ => new(EntrantScreen.Form, sessionName, null, null, null, notice.Message, ""),
    };

    /// <summary>CAP-06-WARN-03. The typed name goes, so the form after an unblock is empty (CAP-06-BR-08).</summary>
    private static EntrantViewState Blocked(string? sessionName, string message) =>
        new(EntrantScreen.Blocked, sessionName, null, null, null, message, "");

    /// <summary>The join link opened (CAP-04-UC-01 steps 1-2 and 1.alt.1 to 1.exc.1, UC-02 step 2).</summary>
    public static EntrantViewState FromOpen(OpenEntryResult open) => open.Outcome switch
    {
        OpenEntryOutcome.Entered => Entered(open.State!),
        OpenEntryOutcome.Form or OpenEntryOutcome.Blocked when open.Removed is not null =>
            Removed(open.SessionName, open.RemovedPreviousName, open.Removed),
        OpenEntryOutcome.Form => Form(open.SessionName),
        OpenEntryOutcome.Host => Host,
        _ => Ended,
    };

    /// <summary>
    /// The entered view attached to its entry (plan A5). The entry may have been removed in between
    /// (WARN-05, CAP-06-WARN-02), blocked (CAP-06-WARN-03) or be gone with nothing to say about it (the plain form, pre-build review Phase 2).
    /// </summary>
    public static EntrantViewState FromAttach(AttachEntryResult attach, string? sessionName) => attach.Outcome switch
    {
        AttachEntryOutcome.Entered => Entered(attach.State!),
        AttachEntryOutcome.Removed or AttachEntryOutcome.Blocked =>
            Removed(sessionName, attach.RemovedPreviousName, attach.Removed!),
        AttachEntryOutcome.NoEntry => Form(sessionName),
        _ => Ended,
    };

    /// <summary>
    /// Join Session answered (CAP-04-UC-01 steps 4-6 and 4.exc.1 to 4.exc.5). A refusal keeps the form
    /// and what was typed (PR-UI-03, NF-ERR-03): a name problem under the field, a full session beside
    /// the button. A blocked device loses the form (CAP-06-BR-07, AC-06-10).
    /// </summary>
    public static EntrantViewState AfterEntry(EntrantViewState form, EntryResult result) => result.Outcome switch
    {
        EntryOutcome.Entered => Entered(result.State!),
        EntryOutcome.Empty or EntryOutcome.TooLong or EntryOutcome.NameTaken =>
            form with { NameError = result.ErrorMessage, EntryError = null, Prefill = null },
        EntryOutcome.Full or EntryOutcome.HostCannotEnter =>
            form with { NameError = null, EntryError = result.ErrorMessage, Prefill = null },
        EntryOutcome.Blocked => Blocked(form.SessionName, result.ErrorMessage!),
        _ => Ended,
    };

    /// <summary>
    /// The entered view's entry changed (plan A7): a removal shows what its cause says (CAP-04-UC-03
    /// step 3, CAP-06-UC-01 step 9 and 6.alt.1.2); anything else re-renders the entered view.
    /// </summary>
    public static EntrantViewState FromChange(EntryState state) =>
        state.Removed is { } notice ? Removed(state.SessionName, state.EntrantName, notice) : Entered(state);
}
