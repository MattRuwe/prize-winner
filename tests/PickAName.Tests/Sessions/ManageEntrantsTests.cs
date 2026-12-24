using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>
/// CAP-06 Manage Entrants through the session engine (manage-entrants plan A1 to A7): the host removes a
/// person with or without a block, and unblocks them. BrowserA hosts. The activity event is in
/// <see cref="SessionActivityTests"/>, the phone's screens in <see cref="EntrantViewStateTests"/>.
/// </summary>
[TestClass]
public class ManageEntrantsTests
{
    /// <summary>CAP-06-WARN-02 and WARN-03.</summary>
    private const string Warn02 = "The host removed you from this drawing. Enter your name to join again.";
    private const string Warn03 = "The host removed you from this drawing, and you can't join again.";

    private static readonly RemovalNotice RemovedByHost = new(RemovalCause.Host, Warn02);
    private static readonly RemovalNotice BlockedByHost = new(RemovalCause.Blocked, Warn03);

    private static RemovePersonOutcome Remove(SessionFixture f, string sessionId, string entrantId, bool block = false,
        string? credential = SessionFixture.BrowserA) =>
        f.Service.RemoveByHost(sessionId, credential, entrantId, block).Outcome;

    private static UnblockOutcome Unblock(SessionFixture f, string sessionId, string blockId,
        string? credential = SessionFixture.BrowserA) =>
        f.Service.Unblock(sessionId, credential, blockId).Outcome;

    private static string[] BlockedNames(SessionFixture f, string sessionId) =>
        f.Service.Find(sessionId)!.Blocked.Select(b => b.Name).ToArray();

    // CAP-06-WARN-01 and WARN-04, the messages that carry a name. The rest of WARN-01 is constant text, checked
    // on the screen (E2E ManageEntrantsTests).
    [TestMethod]
    public void AC_06_05_19_TheMessagesNameThePerson()
    {
        Assert.AreEqual("Remove Sam?", ManageMessages.RemoveQuestion("Sam"));
        Assert.AreEqual("Sam has already left the drawing.", ManageMessages.AlreadyLeft("Sam"));
    }

    // AC-06-06, AC-06-07, CAP-06-BR-04, BR-06: in a session that keeps disconnected entrants too.
    [TestMethod]
    public void AC_06_06_RemovingTellsEveryHostTabAndThePhone()
    {
        var f = new SessionFixture();
        var s = f.Create(keepDisconnectedEntrants: true);
        var phone = SessionFixture.NewCredential();
        var samHeard = new List<EntryState>();
        var anaHeard = new List<EntryState>();
        var sam = f.Enter(s.SessionId, "Sam", phone, "sam-tab", samHeard.Add);
        var ana = f.Enter(s.SessionId, "Ana", onChanged: anaHeard.Add);
        var tab1 = new List<RaffleSessionSnapshot>();
        var tab2 = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, tab1.Add, _ => { });
        f.Service.Subscribe(s.SessionId, tab2.Add, _ => { });

        Assert.AreEqual(RemovePersonOutcome.Removed, Remove(f, s.SessionId, sam.EntrantId!));

        // Created 1, Sam 2, Ana 3, the removal 4.
        foreach (var tab in new[] { tab1, tab2 })
        {
            Assert.HasCount(1, tab);
            Assert.AreEqual(4L, tab[0].Version);
            Assert.AreEqual(new EntrantSnapshot(ana.EntrantId!, "Ana", true, false), tab[0].Entrants.Single());
            Assert.IsEmpty(tab[0].Blocked);
        }

        Assert.AreEqual(1, f.Service.Find(s.SessionId)!.EntrantCount);
        Assert.HasCount(1, samHeard);
        Assert.AreEqual(new EntryState(4, "Holiday Party 2026", "Sam", HasWon: false, RemovedByHost), samHeard[0]);
        Assert.IsEmpty(anaHeard);
        Assert.AreEqual(1, f.EntrantCircuitCount(), "Ana's circuit only");

        // AC-06-07: Sam enters again as Sam, a new entrant.
        var again = f.Enter(s.SessionId, "Sam", phone);
        Assert.AreNotEqual(sam.EntrantId, again.EntrantId);
        Assert.IsTrue((bool)f.Activity.Named("EntrantJoined")[^1].Properties["reentry"]!);
    }

    // AC-06-08, CAP-06-BR-06: WARN-02, not CAP-04-WARN-05, and no name to fill in; the disconnect timer that
    // was running is gone.
    [TestMethod]
    public void AC_06_08_ADisconnectedPhoneHearsOfTheRemovalWhenItOpensTheSession()
    {
        var f = new SessionFixture();
        var s = f.Create(keepDisconnectedEntrants: false);
        var phone = SessionFixture.NewCredential();
        var sam = f.Enter(s.SessionId, "Sam", phone, "sam-tab");
        f.Service.EntrantCircuitDown(s.SessionId, sam.EntrantId!, "sam-tab");

        Assert.AreEqual(RemovePersonOutcome.Removed, Remove(f, s.SessionId, sam.EntrantId!));
        f.Time.Advance(TimeSpan.FromMinutes(5));

        Assert.AreEqual(new OpenEntryResult(OpenEntryOutcome.Form, "Holiday Party 2026", null, null, RemovedByHost),
            f.Service.OpenEntry(s.SessionId, phone));
        Assert.AreEqual(new AttachEntryResult(AttachEntryOutcome.Removed, null, null, null, null, RemovedByHost),
            f.Service.AttachEntry(s.SessionId, phone, "sam-tab-2", _ => { }, _ => { }));
    }

    // AC-06-09, CAP-06-BR-07
    [TestMethod]
    public void AC_06_09_BlockingTellsThePhoneAndListsTheName()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var samHeard = new List<EntryState>();
        var sam = f.Enter(s.SessionId, "Sam", onChanged: samHeard.Add);
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, host.Add, _ => { });

        Assert.AreEqual(RemovePersonOutcome.Removed, Remove(f, s.SessionId, sam.EntrantId!, block: true));

        Assert.HasCount(1, host);
        Assert.IsEmpty(host[0].Entrants);
        Assert.AreEqual("Sam", host[0].Blocked.Single().Name);
        Assert.HasCount(1, samHeard);
        Assert.AreEqual(new EntryState(3, "Holiday Party 2026", "Sam", HasWon: false, BlockedByHost), samHeard[0]);
    }

    // AC-06-10, CAP-06-BR-07, plan A5: the join link, the join code (which leads to the link) and a sent entry.
    // The block is answered before any name error.
    [TestMethod]
    public void AC_06_10_ABlockedDeviceIsRefusedEveryWayIn()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var phone = SessionFixture.NewCredential();
        var sam = f.Enter(s.SessionId, "Sam", phone);
        f.Enter(s.SessionId, "Ana");
        Remove(f, s.SessionId, sam.EntrantId!, block: true);
        var before = f.Service.Find(s.SessionId)!;

        var byCode = f.Service.JoinByCode(s.JoinCode, "network-1");
        Assert.AreEqual(s.SessionId, byCode.SessionId);
        Assert.AreEqual(new OpenEntryResult(OpenEntryOutcome.Blocked, "Holiday Party 2026", null, null, BlockedByHost),
            f.Service.OpenEntry(byCode.SessionId, phone));
        Assert.AreEqual(new AttachEntryResult(AttachEntryOutcome.Blocked, null, null, null, null, BlockedByHost),
            f.Service.AttachEntry(s.SessionId, phone, "sam-tab-2", _ => { }, _ => { }));
        foreach (var name in new[] { "Sam", "Someone Else", "Ana", "", new string('x', 31) })
        {
            var entry = f.TryEnter(s.SessionId, name, phone);
            Assert.AreEqual((EntryOutcome.Blocked, Warn03), (entry.Outcome, entry.ErrorMessage), $"entering as '{name}'");
        }

        var after = f.Service.Find(s.SessionId)!;
        Assert.AreEqual(before.Version, after.Version);
        CollectionAssert.AreEqual(new[] { "Ana" }, after.EntrantNames.ToArray());
        CollectionAssert.AreEqual(before.Blocked.ToArray(), after.Blocked.ToArray());
    }

    // AC-06-11, CAP-06-BR-07: the block holds the device in this session only, and not the name.
    [TestMethod]
    public void AC_06_11_TheBlockLeavesTheNameAndOtherSessionsAlone()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var other = f.Create(SessionFixture.BrowserB, "Another Party");
        var phone = SessionFixture.NewCredential();
        var sam = f.Enter(s.SessionId, "Sam", phone);
        Remove(f, s.SessionId, sam.EntrantId!, block: true);

        f.Enter(s.SessionId, "Sam");

        CollectionAssert.AreEqual(new[] { "Sam" }, f.Service.Find(s.SessionId)!.EntrantNames.ToArray());
        Assert.AreEqual(new OpenEntryResult(OpenEntryOutcome.Form, "Another Party", null, null, null),
            f.Service.OpenEntry(other.SessionId, phone));
        f.Enter(other.SessionId, "Sam", phone);
    }

    // AC-06-12, CAP-06-UC-02, BR-08: newest block first; the unblock reaches the host tabs and each of the
    // phone's tabs once; the phone gets the plain form, and entering is a re-entry.
    [TestMethod]
    public void AC_06_12_UnblockingTellsThePhoneAndTheHostTabs()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var samPhone = SessionFixture.NewCredential();
        var benPhone = SessionFixture.NewCredential();
        var sam = f.Enter(s.SessionId, "Sam", samPhone);
        var ben = f.Enter(s.SessionId, "Ben", benPhone);
        Remove(f, s.SessionId, sam.EntrantId!, block: true);
        Remove(f, s.SessionId, ben.EntrantId!, block: true);
        CollectionAssert.AreEqual(new[] { "Ben", "Sam" }, BlockedNames(f, s.SessionId));
        var samTab1 = 0;
        var samTab2 = 0;
        var closedTab = 0;
        var benTab = 0;
        Assert.IsNotNull(f.Service.WatchBlock(s.SessionId, samPhone, () => samTab1++));
        Assert.IsNotNull(f.Service.WatchBlock(s.SessionId, samPhone, () => samTab2++));
        f.Service.WatchBlock(s.SessionId, samPhone, () => closedTab++)!.Dispose();
        Assert.IsNotNull(f.Service.WatchBlock(s.SessionId, benPhone, () => benTab++));
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, host.Add, _ => { });

        Assert.AreEqual(UnblockOutcome.Unblocked, Unblock(f, s.SessionId, f.Service.Find(s.SessionId)!.Blocked[1].BlockId));

        Assert.HasCount(1, host);
        Assert.AreEqual("Ben", host[0].Blocked.Single().Name);
        Assert.AreEqual((1, 1, 0, 0), (samTab1, samTab2, closedTab, benTab));
        Assert.AreEqual(new OpenEntryResult(OpenEntryOutcome.Form, "Holiday Party 2026", null, null, null),
            f.Service.OpenEntry(s.SessionId, samPhone));
        Assert.AreEqual(new AttachEntryResult(AttachEntryOutcome.NoEntry, null, null, null, null, null),
            f.Service.AttachEntry(s.SessionId, samPhone, "sam-tab-2", _ => { }, _ => { }));

        f.Enter(s.SessionId, "Sam", samPhone);
        Assert.IsTrue((bool)f.Activity.Named("EntrantJoined")[^1].Properties["reentry"]!);
    }

    // Plan A6: a tab that asks to watch after the unblock is told so, not left waiting.
    [TestMethod]
    public void AC_06_12_WatchingADeviceThatIsNotBlockedAnswersNull()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var phone = SessionFixture.NewCredential();
        Assert.IsNull(f.Service.WatchBlock(s.SessionId, phone, () => { }), "never entered");
        var sam = f.Enter(s.SessionId, "Sam", phone);
        Remove(f, s.SessionId, sam.EntrantId!);
        Assert.IsNull(f.Service.WatchBlock(s.SessionId, phone, () => { }), "removed without a block");
        var again = f.Enter(s.SessionId, "Sam", phone);
        Remove(f, s.SessionId, again.EntrantId!, block: true);
        Unblock(f, s.SessionId, f.Service.Find(s.SessionId)!.Blocked.Single().BlockId);

        Assert.IsNull(f.Service.WatchBlock(s.SessionId, phone, () => { }), "unblocked");
        Assert.IsNull(f.Service.WatchBlock("k7Qm2xVt9LpR", phone, () => { }), "no such session");
        Assert.IsEmpty(f.SessionObject(s.SessionId).BlockWatchers);
    }

    // AC-06-25, CAP-06-UC-02 2.alt.1
    [TestMethod]
    public void AC_06_25_ASecondUnblockChangesNothingAndIsNoError()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var sam = f.Enter(s.SessionId, "Sam");
        Remove(f, s.SessionId, sam.EntrantId!, block: true);
        var blockId = f.Service.Find(s.SessionId)!.Blocked.Single().BlockId;

        var first = f.Service.Unblock(s.SessionId, SessionFixture.BrowserA, blockId);
        var version = f.Service.Find(s.SessionId)!.Version;
        var second = f.Service.Unblock(s.SessionId, SessionFixture.BrowserA, blockId);

        Assert.AreEqual((UnblockOutcome.Unblocked, true), (first.Outcome, first.Success));
        Assert.AreEqual((UnblockOutcome.NotBlocked, true), (second.Outcome, second.Success));
        Assert.AreEqual(version, f.Service.Find(s.SessionId)!.Version);
    }

    // AC-06-13, CAP-06-BR-08: no win comes back, and Sam is eligible in round 1 beside Ana.
    [TestMethod]
    public void AC_06_13_AnUnblockedWinnerStartsWithNoWin()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        f.Enter(s.SessionId, "Ana");
        var phone = SessionFixture.NewCredential();
        var sam = f.Enter(s.SessionId, "Sam", phone);
        f.Picks.Next(1);
        f.Draw(s.SessionId);
        f.LandAndUnlock();
        Remove(f, s.SessionId, sam.EntrantId!, block: true);
        Unblock(f, s.SessionId, f.Service.Find(s.SessionId)!.Blocked.Single().BlockId);

        var again = f.Enter(s.SessionId, "Sam", phone);

        Assert.IsFalse(again.State!.HasWon);
        f.Picks.Next(1);
        f.Draw(s.SessionId);
        var win = DrawServiceTests.WinsOf(f, s.SessionId).Single();
        Assert.AreEqual((again.EntrantId, 1), (win.EntrantId, win.PoolRound));
        CollectionAssert.AreEqual(new[] { 2, 2 }, f.Picks.Counts.ToArray());
    }

    // AC-06-14, CAP-06-BR-04, CAP-05-BR-11: the overlay clears on every host tab; nothing is redrawn.
    [TestMethod]
    public void AC_06_14_RemovingTheShownWinnerClearsTheOverlay()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        f.Enter(s.SessionId, "Ana");
        var sam = f.Enter(s.SessionId, "Sam");
        f.Picks.Next(1);
        f.Draw(s.SessionId);
        f.Time.Advance(TimeSpan.FromSeconds(3));
        var host = new List<RaffleSessionSnapshot>();
        Assert.AreEqual("Sam", f.Service.Subscribe(s.SessionId, host.Add, _ => { }).Snapshot!.Draw.ShownWinnerName, "fixture: Sam's overlay");

        Assert.AreEqual(RemovePersonOutcome.Removed, Remove(f, s.SessionId, sam.EntrantId!));
        f.Time.Advance(TimeSpan.FromSeconds(10));

        Assert.HasCount(1, host);
        Assert.AreEqual(new DrawView(DrawState.Ready, 1, null, null, true, false), host[0].Draw);
        Assert.AreEqual(host[0].Draw, f.DrawView(s.SessionId));
        Assert.IsEmpty(DrawServiceTests.WinsOf(f, s.SessionId));
        CollectionAssert.AreEqual(new[] { 2 }, f.Picks.Counts.ToArray(), "one draw, no redraw");
    }

    // AC-06-15, CAP-05-UC-03 2.alt.1
    [TestMethod]
    public void AC_06_15_RemovingAnEarlierWinnerLeavesTheOverlay()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        var ana = f.Enter(s.SessionId, "Ana");
        var ben = f.Enter(s.SessionId, "Ben");
        f.Enter(s.SessionId, "Cy");
        f.Picks.Next(0, 0);
        f.Draw(s.SessionId);
        f.LandAndUnlock();
        f.Draw(s.SessionId);
        f.LandAndUnlock();

        Assert.AreEqual(RemovePersonOutcome.Removed, Remove(f, s.SessionId, ana.EntrantId!));

        Assert.AreEqual(new DrawView(DrawState.Ready, 2, null, "Ben", true, false), f.DrawView(s.SessionId));
        Assert.AreEqual(ben.EntrantId, DrawServiceTests.WinsOf(f, s.SessionId).Single().EntrantId);
    }

    // AC-06-16, CAP-05-BR-05, BR-06
    [TestMethod]
    public void AC_06_16_TheNoticeAndShowWinnerFollowTheRemovals()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        var ana = f.Enter(s.SessionId, "Ana");
        var ben = f.Enter(s.SessionId, "Ben");
        f.Picks.Next(0);
        f.Draw(s.SessionId);
        f.LandAndUnlock();
        Assert.IsFalse(f.DrawView(s.SessionId).EveryoneHasWon, "fixture: Ben hasn't won");

        Remove(f, s.SessionId, ben.EntrantId!);
        Assert.AreEqual(new DrawView(DrawState.Ready, 1, null, "Ana", true, true), f.DrawView(s.SessionId));

        Remove(f, s.SessionId, ana.EntrantId!);
        Assert.AreEqual(new DrawView(DrawState.Ready, 1, null, null, false, false), f.DrawView(s.SessionId));
    }

    // AC-06-17, CAP-06-BR-02, BR-05, CAP-05-BR-07: nobody is removed or marked while the reveal plays;
    // unblocking still works.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AC_06_17_NoOneIsRemovedDuringAReveal(bool block)
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        var ana = f.Enter(s.SessionId, "Ana");
        var cy = f.Enter(s.SessionId, "Cy");
        var samHeard = new List<EntryState>();
        var sam = f.Enter(s.SessionId, "Sam", onChanged: samHeard.Add);
        Remove(f, s.SessionId, cy.EntrantId!, block: true);
        f.Picks.Next(1);
        f.Draw(s.SessionId);
        var before = f.Service.Find(s.SessionId)!;

        Assert.AreEqual(RemovePersonOutcome.RevealInProgress, Remove(f, s.SessionId, sam.EntrantId!, block));
        Assert.AreEqual(RemovePersonOutcome.RevealInProgress, Remove(f, s.SessionId, ana.EntrantId!, block));

        var during = f.Service.Find(s.SessionId)!;
        Assert.AreEqual(before.Version, during.Version);
        Assert.AreEqual(DrawState.Revealing, during.Draw.State);
        CollectionAssert.AreEqual(
            new[] { new EntrantSnapshot(ana.EntrantId!, "Ana", true, false), new EntrantSnapshot(sam.EntrantId!, "Sam", true, false) },
            during.Entrants.ToArray());
        CollectionAssert.AreEqual(new[] { "Cy" }, BlockedNames(f, s.SessionId));
        Assert.IsEmpty(samHeard);
        Assert.AreEqual(UnblockOutcome.Unblocked, Unblock(f, s.SessionId, during.Blocked.Single().BlockId));

        f.Time.Advance(TimeSpan.FromSeconds(3));

        CollectionAssert.AreEqual(
            new[] { new EntrantSnapshot(ana.EntrantId!, "Ana", true, false), new EntrantSnapshot(sam.EntrantId!, "Sam", true, true) },
            f.Service.Find(s.SessionId)!.Entrants.ToArray());
        Assert.AreEqual(RemovePersonOutcome.Removed, Remove(f, s.SessionId, sam.EntrantId!, block));
    }

    // AC-06-19, CAP-06-BR-03: the pick is the entry, never the name.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AC_06_19_AStalePickLeavesTheNewEntryAlone(bool block)
    {
        var f = new SessionFixture();
        var s = f.Create();
        var picked = f.Enter(s.SessionId, "Sam").EntrantId!;
        Remove(f, s.SessionId, picked);
        var newPhone = SessionFixture.NewCredential();
        var newSam = f.Enter(s.SessionId, "Sam", newPhone);
        var version = f.Service.Find(s.SessionId)!.Version;

        Assert.AreEqual(RemovePersonOutcome.AlreadyGone, Remove(f, s.SessionId, picked, block));

        var read = f.Service.Find(s.SessionId)!;
        Assert.AreEqual(version, read.Version);
        Assert.AreEqual(new EntrantSnapshot(newSam.EntrantId!, "Sam", true, false), read.Entrants.Single());
        Assert.IsEmpty(read.Blocked);
        Assert.AreEqual(OpenEntryOutcome.Entered, f.Service.OpenEntry(s.SessionId, newPhone).Outcome);
    }

    // AC-06-20, CAP-06-BR-01: another session's host, the entrant's own phone, no credential.
    [TestMethod]
    public void AC_06_20_OnlyTheHostRemovesOrUnblocks()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Create(SessionFixture.BrowserB, "Another Party");
        var phone = SessionFixture.NewCredential();
        var sam = f.Enter(s.SessionId, "Sam", phone);
        var ben = f.Enter(s.SessionId, "Ben");
        Remove(f, s.SessionId, ben.EntrantId!, block: true);
        var before = f.Service.Find(s.SessionId)!;

        foreach (var credential in new[] { SessionFixture.BrowserB, phone, "", null })
        {
            Assert.AreEqual(RemovePersonOutcome.NotTheHost, Remove(f, s.SessionId, sam.EntrantId!, false, credential));
            Assert.AreEqual(RemovePersonOutcome.NotTheHost, Remove(f, s.SessionId, sam.EntrantId!, true, credential));
            Assert.AreEqual(UnblockOutcome.NotTheHost, Unblock(f, s.SessionId, before.Blocked.Single().BlockId, credential));
        }

        var after = f.Service.Find(s.SessionId)!;
        Assert.AreEqual(before.Version, after.Version);
        CollectionAssert.AreEqual(new[] { "Sam" }, after.EntrantNames.ToArray());
        CollectionAssert.AreEqual(new[] { "Ben" }, BlockedNames(f, s.SessionId));
    }

    // AC-06-24, CAP-06-BR-04, CAP-04-BR-04
    [TestMethod]
    public void AC_06_24_RemovingFreesOnePlace()
    {
        var f = new SessionFixture(maxEntrants: 2);
        var s = f.Create();
        var sam = f.Enter(s.SessionId, "Sam");
        f.Enter(s.SessionId, "Ana");
        Assert.AreEqual(EntryOutcome.Full, f.TryEnter(s.SessionId, "Ben").Outcome, "fixture: full");

        Remove(f, s.SessionId, sam.EntrantId!);

        f.Enter(s.SessionId, "Ben");
        var refused = f.TryEnter(s.SessionId, "Cy");
        Assert.AreEqual(EntryOutcome.Full, refused.Outcome);
        Assert.AreEqual(
            "This session is full, so no more entries can be accepted. You can try again later in case a place opens up.",
            refused.ErrorMessage);
    }

    // AC-06-26, AC-06-30, CAP-06-BR-08, CAP-03-BR-06: the blocks and their watchers go with the session, by
    // every way it ends, and nothing more can be removed or unblocked.
    [TestMethod]
    [DataRow("host end")]
    [DataRow("replace")]
    [DataRow("expiry")]
    [DataRow("reset")]
    public void AC_06_26_TheBlocksGoWithTheSession(string how)
    {
        var f = new SessionFixture();
        var s = f.Create();
        var phone = SessionFixture.NewCredential();
        var sam = f.Enter(s.SessionId, "Sam", phone);
        Remove(f, s.SessionId, sam.EntrantId!, block: true);
        var blockId = f.Service.Find(s.SessionId)!.Blocked.Single().BlockId;
        var unblocked = 0;
        var ended = new List<SessionEnded>();
        var watch = f.Service.WatchBlock(s.SessionId, phone, () => unblocked++);
        f.Service.SubscribeEnded(s.SessionId, ended.Add);
        var session = f.SessionObject(s.SessionId);
        Assert.IsNotEmpty(session.BlockWatchers, "fixture: a watcher");

        switch (how)
        {
            case "host end": f.Service.End(s.SessionId, SessionFixture.BrowserA); break;
            case "replace": f.Create(name: "Next", replaceSessionId: s.SessionId); break;
            case "expiry": f.Service.ExpireNow(s.SessionId); break;
            case "reset": f.Service.ResetAll(); break;
        }

        Assert.IsEmpty(session.RemovedEntries);
        Assert.IsEmpty(session.BlockWatchers);
        Assert.AreEqual(0, unblocked);
        Assert.HasCount(how == "reset" ? 0 : 1, ended, "the blocked phone hears the end; a reset stands in for a restart");
        Assert.AreEqual(OpenEntryOutcome.Ended, f.Service.OpenEntry(s.SessionId, phone).Outcome);
        Assert.AreEqual(RemovePersonOutcome.SessionNotFound, Remove(f, s.SessionId, sam.EntrantId!));
        Assert.AreEqual(UnblockOutcome.SessionNotFound, Unblock(f, s.SessionId, blockId));
        watch!.Dispose();
    }

    // CAP-06-BR-07, plan A2, A5: a block, an unblock and entries from the same device race under the one lock.
    // Whatever wins, the device is never both entered and blocked.
    [TestMethod]
    public void AC_06_10_ARaceLeavesTheEntryOrTheBlockNeverBoth()
    {
        for (var i = 0; i < 300; i++)
        {
            var f = new SessionFixture();
            var s = f.Create();
            var phone = SessionFixture.NewCredential();
            var sam = f.Enter(s.SessionId, "Sam", phone);

            // The removal with a block against an entry from another tab of the phone: the entry returns the
            // old entry or is refused, and either way the device ends up blocked.
            var entry = Race(
                () => f.TryEnter(s.SessionId, "Sam", phone),
                () => Assert.AreEqual(RemovePersonOutcome.Removed, Remove(f, s.SessionId, sam.EntrantId!, block: true)));
            Assert.IsTrue(entry.Outcome == EntryOutcome.Blocked || (entry.Outcome == EntryOutcome.Entered && !entry.Created),
                $"iteration {i}: {entry.Outcome}, created {entry.Created}");
            var blocked = f.Service.Find(s.SessionId)!;
            Assert.IsEmpty(blocked.Entrants, $"iteration {i}");
            Assert.HasCount(1, blocked.Blocked, $"iteration {i}");
            Assert.AreEqual(0, f.EntrantCircuitCount(), $"iteration {i}");

            // The unblock against an entry: refused first, or entered after. Never blocked at the end.
            var second = Race(
                () => f.TryEnter(s.SessionId, "Sam", phone),
                () => Assert.AreEqual(UnblockOutcome.Unblocked, Unblock(f, s.SessionId, blocked.Blocked[0].BlockId)));
            var after = f.Service.Find(s.SessionId)!;
            Assert.IsEmpty(after.Blocked, $"iteration {i}");
            Assert.HasCount(second.Outcome == EntryOutcome.Entered ? 1 : 0, after.Entrants, $"iteration {i}: {second.Outcome}");
            Assert.AreEqual(second.Outcome == EntryOutcome.Entered ? OpenEntryOutcome.Entered : OpenEntryOutcome.Form,
                f.Service.OpenEntry(s.SessionId, phone).Outcome, $"iteration {i}");
        }
    }

    private static EntryResult Race(Func<EntryResult> enter, Action host)
    {
        using var start = new Barrier(2);
        var entry = Task.Run(() => { start.SignalAndWait(); return enter(); });
        var other = Task.Run(() => { start.SignalAndWait(); host(); });
        Task.WaitAll(entry, other);
        return entry.Result;
    }
}
