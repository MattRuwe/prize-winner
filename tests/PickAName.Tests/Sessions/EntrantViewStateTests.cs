using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;
using PickAName.UI.Components.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>
/// What the entrant's phone shows for each answer of the session engine, and where each message goes
/// (CAP-04 plan Phase 2; the UI table's Entry form and Entered view rows; PR-UI-03). The rules behind
/// the answers are Phase 1's tests. Expected texts are the spec's (CAP-04 Warnings &amp; Notifications,
/// CAP-03-WARN-04), with the default CAP-04-CFG-01 and CFG-02.
/// </summary>
[TestClass]
public class EntrantViewStateTests
{
    private const string HolidayParty = "Holiday Party 2026";

    private const string Warn05TwoMinutes =
        "You were removed from the drawing because your phone was disconnected for more than 2 minutes. Enter your name to join again.";

    /// <summary>CAP-06-WARN-02 and WARN-03.</summary>
    private const string RemovedByHost = "The host removed you from this drawing. Enter your name to join again.";
    private const string BlockedByHost = "The host removed you from this drawing, and you can't join again.";

    private static RemovalNotice Disconnected => new(RemovalCause.Disconnected, EntryMessages.Removed(120));

    private static RemovalNotice Host => new(RemovalCause.Host, ManageMessages.RemovedByHost);

    private static RemovalNotice Blocked => new(RemovalCause.Blocked, ManageMessages.Blocked);

    private static EntrantViewState NamedForm => EntrantViewState.Form(HolidayParty);

    private static EntryResult Refused(EntryOutcome outcome, string message) => new(outcome, message, false, null, null, null);

    private static void AssertForm(EntrantViewState state, string? sessionName, string? nameError, string? entryError,
        string? removedNotice, string? prefill)
    {
        Assert.AreEqual(EntrantScreen.Form, state.Screen);
        Assert.AreEqual(sessionName, state.SessionName);
        Assert.IsNull(state.EntrantName);
        Assert.AreEqual(nameError, state.NameError, "Under the field");
        Assert.AreEqual(entryError, state.EntryError, "Beside Join Session");
        Assert.AreEqual(removedNotice, state.RemovedNotice, "Above the form");
        Assert.AreEqual(prefill, state.Prefill, "The field's text");
        Assert.IsFalse(state.HasWon, "The form never shows a win");
    }

    // AC-04-01: the form shows the session's name.
    [TestMethod]
    public void AC_04_01_TheFormShowsTheSessionName()
    {
        var state = EntrantViewState.FromOpen(new OpenEntryResult(OpenEntryOutcome.Form, HolidayParty, null, null, null));

        AssertForm(state, HolidayParty, null, null, null, null);
    }

    // AC-04-02: no session line when the session has no name.
    [TestMethod]
    public void AC_04_02_AnUnnamedSessionsFormHasNoSessionLine()
    {
        var state = EntrantViewState.FromOpen(new OpenEntryResult(OpenEntryOutcome.Form, null, null, null, null));

        AssertForm(state, null, null, null, null, null);
    }

    // AC-04-03, UC-01 step 6: the entered view with the session's and the entrant's names.
    [TestMethod]
    public void AC_04_03_AnEntryShowsTheEnteredViewWithTheName()
    {
        var entered = new EntryResult(EntryOutcome.Entered, null, true, "e-0042",
            new EntryState(7, HolidayParty, "Sam Lee", false, null), null);

        var state = EntrantViewState.AfterEntry(NamedForm, entered);

        Assert.AreEqual(new EntrantViewState(EntrantScreen.Entered, HolidayParty, "Sam Lee", null, null, null, null), state);
    }

    // AC-04-05, UC-01 4.exc.1: CAP-04-WARN-01 under the field; the form and the typed text stay.
    [TestMethod]
    public void AC_04_05_AnEmptyNameShowsWarn01UnderTheField()
    {
        var state = EntrantViewState.AfterEntry(NamedForm, Refused(EntryOutcome.Empty, EntryMessages.NameEmpty));

        AssertForm(state, HolidayParty, "Enter your name to join.", null, null, null);
    }

    // AC-04-06, UC-01 4.exc.2: CAP-04-WARN-02 with the configured 30, under the field.
    [TestMethod]
    public void AC_04_06_ALongNameShowsWarn02UnderTheField()
    {
        var state = EntrantViewState.AfterEntry(NamedForm, Refused(EntryOutcome.TooLong, EntryMessages.NameTooLong(30)));

        AssertForm(state, HolidayParty, "Names can be up to 30 characters.", null, null, null);
    }

    // AC-04-07, UC-01 4.exc.3: CAP-04-WARN-03 under the field.
    [TestMethod]
    public void AC_04_07_ATakenNameShowsWarn03UnderTheField()
    {
        var state = EntrantViewState.AfterEntry(NamedForm, Refused(EntryOutcome.NameTaken, EntryMessages.NameTaken));

        AssertForm(state, HolidayParty,
            "Someone here is already using that name. Try adding an initial or a nickname.", null, null, null);
    }

    // AC-04-15, UC-01 4.exc.4: CAP-04-WARN-04 beside the button, and an earlier name error goes.
    [TestMethod]
    public void AC_04_15_AFullSessionShowsWarn04BesideTheButton()
    {
        var afterNameError = EntrantViewState.AfterEntry(NamedForm, Refused(EntryOutcome.NameTaken, EntryMessages.NameTaken));

        var state = EntrantViewState.AfterEntry(afterNameError, Refused(EntryOutcome.Full, EntryMessages.SessionFull));

        AssertForm(state, HolidayParty, null,
            "This session is full, so no more entries can be accepted. You can try again later in case a place opens up.",
            null, null);
    }

    // AC-04-12, UC-02 step 3: a device holding an entry gets the entered view, opening the link and
    // once attached.
    [TestMethod]
    public void AC_04_12_ADeviceWithAnEntryGetsTheEnteredView()
    {
        var entry = new EntryState(9, HolidayParty, "Sam Lee", false, null);
        var expected = new EntrantViewState(EntrantScreen.Entered, HolidayParty, "Sam Lee", null, null, null, null);

        Assert.AreEqual(expected, EntrantViewState.FromOpen(new OpenEntryResult(OpenEntryOutcome.Entered, HolidayParty, entry, null, null)));
        Assert.AreEqual(expected, EntrantViewState.FromAttach(
            new AttachEntryResult(AttachEntryOutcome.Entered, "e-0042", entry, null, null, null), HolidayParty));
    }

    // AC-04-21, CAP-04-BR-07: a removed device opening the link sees WARN-05 above the form, its
    // previous name in the field.
    [TestMethod]
    public void AC_04_21_ARemovedDeviceSeesWarn05AndItsPreviousName()
    {
        var state = EntrantViewState.FromOpen(
            new OpenEntryResult(OpenEntryOutcome.Form, HolidayParty, null, "Sam Lee", Disconnected));

        AssertForm(state, HolidayParty, null, null, Warn05TwoMinutes, "Sam Lee");
    }

    // AC-04-21, plan A5: the entry was removed between opening the link and attaching.
    [TestMethod]
    public void AC_04_21_AnEntryRemovedBeforeAttachingShowsWarn05()
    {
        var state = EntrantViewState.FromAttach(
            new AttachEntryResult(AttachEntryOutcome.Removed, null, null, null, "Sam Lee", Disconnected), HolidayParty);

        AssertForm(state, HolidayParty, null, null, Warn05TwoMinutes, "Sam Lee");
    }

    // AC-04-21, plan A7: an open entered view whose entrant is removed switches to the same form.
    [TestMethod]
    public void AC_04_21_AnOpenEnteredViewWhoseEntryIsRemovedShowsWarn05()
    {
        var state = EntrantViewState.FromChange(new EntryState(12, HolidayParty, "Sam Lee", false, Removed: Disconnected));

        AssertForm(state, HolidayParty, null, null, Warn05TwoMinutes, "Sam Lee");
    }

    // Plan A7: any other change to the entry re-renders the entered view.
    [TestMethod]
    public void AChangeThatIsNotARemovalKeepsTheEnteredView()
    {
        var state = EntrantViewState.FromChange(new EntryState(12, HolidayParty, "Sam Lee", false, null));

        Assert.AreEqual(new EntrantViewState(EntrantScreen.Entered, HolidayParty, "Sam Lee", null, null, null, null), state);
    }

    // AC-05-14, CAP-05-BR-09: the landing reaches the winner's entered view, which shows the win.
    [TestMethod]
    public void AC_05_14_ALandedWinShowsTheWinnerMessage()
    {
        var state = EntrantViewState.FromChange(new EntryState(13, HolidayParty, "Sam Lee", HasWon: true, Removed: null));

        Assert.AreEqual(new EntrantViewState(EntrantScreen.Entered, HolidayParty, "Sam Lee", null, null, null, null, HasWon: true), state);
    }

    // AC-05-14, CAP-05-BR-09: an entrant who hasn't won sees no change.
    [TestMethod]
    public void AC_05_14_NoWinShowsNoWinnerMessage()
    {
        var state = EntrantViewState.FromChange(new EntryState(13, HolidayParty, "Ben", HasWon: false, Removed: null));

        Assert.AreEqual(EntrantScreen.Entered, state.Screen);
        Assert.IsFalse(state.HasWon);
    }

    // AC-05-07, AC-05-15, CAP-05-BR-09: a winner opening the link again, after a refresh or a return,
    // sees the win; a new entry has none.
    [TestMethod]
    public void AC_05_07_15_AWinnerReturningSeesTheWin()
    {
        var won = new EntryState(21, HolidayParty, "Sam Lee", HasWon: true, Removed: null);
        var expected = new EntrantViewState(EntrantScreen.Entered, HolidayParty, "Sam Lee", null, null, null, null, HasWon: true);

        Assert.AreEqual(expected, EntrantViewState.FromOpen(new OpenEntryResult(OpenEntryOutcome.Entered, HolidayParty, won, null, null)));
        Assert.AreEqual(expected, EntrantViewState.FromAttach(
            new AttachEntryResult(AttachEntryOutcome.Entered, "e-0042", won, null, null, null), HolidayParty));
        Assert.IsFalse(EntrantViewState.AfterEntry(NamedForm, new EntryResult(EntryOutcome.Entered, null, true, "e-0043",
            new EntryState(22, HolidayParty, "Dee", false, null), null)).HasWon);
    }

    // AC-05-19, CAP-05-BR-11: a removed winner is back at the form with WARN-05, and no win.
    [TestMethod]
    public void AC_05_19_ARemovedWinnerSeesTheFormWithoutTheWin()
    {
        var state = EntrantViewState.FromChange(new EntryState(14, HolidayParty, "Sam Lee", HasWon: true, Removed: Disconnected));

        AssertForm(state, HolidayParty, null, null, Warn05TwoMinutes, "Sam Lee");
    }

    // Pre-build review Phase 2: an entry gone with no removal on record shows the plain form.
    [TestMethod]
    public void AnEntryGoneWithoutARemovalShowsThePlainForm()
    {
        var state = EntrantViewState.FromAttach(
            new AttachEntryResult(AttachEntryOutcome.NoEntry, null, null, null, null, null), HolidayParty);

        AssertForm(state, HolidayParty, null, null, null, null);
    }

    // AC-04-23, CAP-04-BR-09: the session's own host browser never gets the form.
    [TestMethod]
    public void AC_04_23_TheHostBrowserGetsNoForm()
    {
        var state = EntrantViewState.FromOpen(new OpenEntryResult(OpenEntryOutcome.Host, HolidayParty, null, null, null));

        Assert.AreEqual(EntrantScreen.Host, state.Screen);
    }

    // AC-04-25, AC-04-26, CAP-04-BR-10: CAP-03-WARN-04 in place of the form, on opening the link, on
    // attaching and on Join Session after the end.
    [TestMethod]
    public void AC_04_25_26_AnEndedSessionShowsEndedInPlaceOfTheForm()
    {
        Assert.AreEqual(EntrantScreen.Ended, EntrantViewState.FromOpen(new OpenEntryResult(OpenEntryOutcome.Ended, null, null, null, null)).Screen);
        Assert.AreEqual(EntrantScreen.Ended, EntrantViewState.FromAttach(
            new AttachEntryResult(AttachEntryOutcome.Ended, null, null, null, null, null), HolidayParty).Screen);
        Assert.AreEqual(EntrantViewState.Ended,
            EntrantViewState.AfterEntry(NamedForm, Refused(EntryOutcome.Ended, SessionMessages.SessionEnded)));
    }

    // AC-06-07, CAP-06-BR-06: the entered view's entry is removed by the host: WARN-02 above the form and an
    // empty name field, not the previous name.
    [TestMethod]
    public void AC_06_07_ARemovalByTheHostShowsWarn02AndAnEmptyField()
    {
        var state = EntrantViewState.FromChange(new EntryState(12, HolidayParty, "Sam Lee", HasWon: true, Host));

        AssertForm(state, HolidayParty, null, null, RemovedByHost, "");
    }

    // AC-06-08, CAP-06-BR-06: the same when the phone opens the link later, or attaches after the removal.
    [TestMethod]
    public void AC_06_08_OpeningAfterARemovalByTheHostShowsWarn02()
    {
        AssertForm(EntrantViewState.FromOpen(new OpenEntryResult(OpenEntryOutcome.Form, HolidayParty, null, null, Host)),
            HolidayParty, null, null, RemovedByHost, "");
        AssertForm(EntrantViewState.FromAttach(
            new AttachEntryResult(AttachEntryOutcome.Removed, null, null, null, null, Host), HolidayParty),
            HolidayParty, null, null, RemovedByHost, "");
    }

    // AC-06-09, AC-06-10, CAP-06-BR-07: WARN-03 and no form, from the entered view, the join link, the attach
    // and an entry sent from a form in another tab, whatever that form showed.
    [TestMethod]
    public void AC_06_09_10_ABlockedDeviceSeesWarn03AndNoForm()
    {
        var expected = new EntrantViewState(EntrantScreen.Blocked, HolidayParty, null, null, null, BlockedByHost, "");
        var withError = EntrantViewState.AfterEntry(NamedForm, Refused(EntryOutcome.NameTaken, EntryMessages.NameTaken));

        Assert.AreEqual(expected, EntrantViewState.FromChange(new EntryState(12, HolidayParty, "Sam Lee", false, Blocked)));
        Assert.AreEqual(expected, EntrantViewState.FromOpen(new OpenEntryResult(OpenEntryOutcome.Blocked, HolidayParty, null, null, Blocked)));
        Assert.AreEqual(expected, EntrantViewState.FromAttach(
            new AttachEntryResult(AttachEntryOutcome.Blocked, null, null, null, null, Blocked), HolidayParty));
        Assert.AreEqual(expected, EntrantViewState.AfterEntry(withError, Refused(EntryOutcome.Blocked, ManageMessages.Blocked)));
    }

    // AC-06-12, CAP-06-BR-08: after an unblock, the plain form with no message. The Blocked screen has already
    // emptied the field.
    [TestMethod]
    public void AC_06_12_AnUnblockedDeviceSeesThePlainForm()
    {
        var f = new SessionFixture();
        var s = f.Create(name: HolidayParty);
        var phone = SessionFixture.NewCredential();
        var sam = f.Enter(s.SessionId, "Sam Lee", phone);
        f.Service.RemoveByHost(s.SessionId, SessionFixture.BrowserA, sam.EntrantId!, block: true);
        Assert.AreEqual("", EntrantViewState.FromOpen(f.Service.OpenEntry(s.SessionId, phone)).Prefill);
        f.Service.Unblock(s.SessionId, SessionFixture.BrowserA, f.Service.Find(s.SessionId)!.Blocked.Single().BlockId);

        AssertForm(EntrantViewState.FromOpen(f.Service.OpenEntry(s.SessionId, phone)), HolidayParty, null, null, null, null);
        AssertForm(EntrantViewState.FromAttach(
            f.Service.AttachEntry(s.SessionId, phone, "tab-2", _ => { }, _ => { }), HolidayParty), HolidayParty, null, null, null, null);
    }
}
