using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>
/// CAP-04 Entrant state transitions, BR-05, BR-06, UC-03: an entrant's connection from its tabs'
/// circuits, and the 2-minute removal in a session that doesn't keep disconnected entrants (plan A5,
/// A6), on a fake clock.
/// </summary>
[TestClass]
public class EntrantPresenceTests
{
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);

    // CAP-04-WARN-05 with CAP-04-CFG-01's default.
    private const string Warn05 = "You were removed from the drawing because your phone was disconnected for more than 2 minutes. Enter your name to join again.";

    private static (SessionFixture F, string SessionId, string Phone, string EntrantId) KeepOffWithSam(int? removalDelaySeconds = null,
        DateTimeOffset? start = null)
    {
        var f = new SessionFixture(removalDelaySeconds: removalDelaySeconds, start: start);
        var s = f.Create(keepDisconnectedEntrants: false);
        var phone = SessionFixture.NewCredential();
        var sam = f.Enter(s.SessionId, "Sam", phone, "sam-tab");
        return (f, s.SessionId, phone, sam.EntrantId!);
    }

    private static bool IsEntered(SessionFixture f, string sessionId, string entrantId) =>
        f.Service.Find(sessionId)!.Entrants.Any(e => e.EntrantId == entrantId);

    // AC-04-18, CAP-04-BR-05, CAP-04-UC-03 1.alt.1
    [TestMethod]
    public void AC_04_18_AKeepOnSessionNeverRemoves()
    {
        var f = new SessionFixture();
        var s = f.Create(keepDisconnectedEntrants: true);
        var phone = SessionFixture.NewCredential();
        var sam = f.Enter(s.SessionId, "Sam", phone, "sam-tab");
        f.Service.EntrantCircuitDown(s.SessionId, sam.EntrantId!, "sam-tab");

        f.Time.Advance(TimeSpan.FromHours(1));

        var read = f.Service.Find(s.SessionId)!;
        Assert.AreEqual(1, read.EntrantCount);
        CollectionAssert.AreEqual(new[] { "Sam" }, read.EntrantNames.ToArray());
        Assert.IsFalse(read.Entrants.Single().IsConnected);
        Assert.AreEqual(0, f.Service.RemoveDisconnectedNow(s.SessionId), "a keep-on session removes no one");

        var back = f.Service.AttachEntry(s.SessionId, phone, "sam-tab-2", _ => { }, _ => { });
        Assert.AreEqual(AttachEntryOutcome.Entered, back.Outcome);
        Assert.AreEqual(sam.EntrantId, back.EntrantId);
        Assert.IsTrue(f.Service.Find(s.SessionId)!.Entrants.Single().IsConnected);
    }

    // AC-04-19, CAP-04-BR-06, CAP-04-UC-03 1.alt.2
    [TestMethod]
    public void AC_04_19_AReconnectAt1m59KeepsTheEntrantAndRestartsTheTimer()
    {
        var (f, id, _, sam) = KeepOffWithSam();

        f.Service.EntrantCircuitDown(id, sam, "sam-tab");
        f.Time.Advance(Minute + 59 * Second);
        f.Service.EntrantCircuitUp(id, sam, "sam-tab");
        f.Service.EntrantCircuitDown(id, sam, "sam-tab");
        f.Time.Advance(Minute + 59 * Second);

        // 3:58 since the first drop, 1:59 since the second: still entered.
        Assert.IsTrue(IsEntered(f, id, sam));

        f.Time.Advance(Second);
        Assert.IsFalse(IsEntered(f, id, sam), "2:00 after the second drop");
    }

    // AC-04-20, CAP-04-BR-06, BR-11, BR-02
    [TestMethod]
    public void AC_04_20_TwoMinutesDisconnectedRemovesAndFreesTheName()
    {
        var (f, id, _, sam) = KeepOffWithSam();
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(id, host.Add, _ => { });
        f.Service.EntrantCircuitDown(id, sam, "sam-tab");
        Assert.HasCount(1, host, "the disconnect");

        f.Time.Advance(TimeSpan.FromMilliseconds(119_999));
        Assert.IsTrue(IsEntered(f, id, sam), "present at 1:59.999");
        Assert.HasCount(1, host);

        f.Time.Advance(TimeSpan.FromMilliseconds(1));

        var read = f.Service.Find(id)!;
        Assert.AreEqual(0, read.EntrantCount);
        Assert.IsEmpty(read.EntrantNames);
        Assert.HasCount(2, host, "the removal reached the host tab");
        Assert.AreEqual(0, host[1].EntrantCount);
        Assert.AreEqual(read.Version, host[1].Version);
        Assert.AreEqual(0, f.EntrantCircuitCount());

        var other = f.TryEnter(id, "Sam");
        Assert.AreEqual(EntryOutcome.Entered, other.Outcome);
        Assert.IsTrue(other.Created);
        Assert.AreNotEqual(sam, other.EntrantId);
    }

    // AC-04-21, CAP-04-BR-07, CAP-04-UC-01 1.alt.2, AC-04-30
    [TestMethod]
    public void AC_04_21_ARemovedDeviceSeesItsNameAndReentersAsNew()
    {
        var (f, id, phone, sam) = KeepOffWithSam();
        f.Service.EntrantCircuitClosed(id, sam, "sam-tab");
        f.Time.Advance(2 * Minute);
        Assert.IsFalse(IsEntered(f, id, sam), "fixture: removed");

        var opened = f.Service.OpenEntry(id, phone);

        Assert.AreEqual(OpenEntryOutcome.Form, opened.Outcome);
        Assert.AreEqual("Sam", opened.RemovedPreviousName);
        Assert.AreEqual(new RemovalNotice(RemovalCause.Disconnected, Warn05), opened.Removed);
        Assert.IsNull(opened.State);

        var again = f.TryEnter(id, "Sam", phone);

        Assert.AreEqual(EntryOutcome.Entered, again.Outcome);
        Assert.IsTrue(again.Created);
        Assert.AreNotEqual(sam, again.EntrantId);
        Assert.IsFalse(again.State!.HasWon);
        var joined = f.Activity.Named("EntrantJoined");
        Assert.HasCount(2, joined);
        Assert.IsFalse((bool)joined[0].Properties["reentry"]!);
        Assert.IsTrue((bool)joined[1].Properties["reentry"]!);

        // The record is forgotten once the device enters again.
        var reopened = f.Service.OpenEntry(id, phone);
        Assert.AreEqual(OpenEntryOutcome.Entered, reopened.Outcome);
        Assert.IsNull(reopened.RemovedPreviousName);
        Assert.IsNull(reopened.Removed);
    }

    // AC-04-31, CAP-04-CFG-01
    [TestMethod]
    public void AC_04_31_TheDelayFollowsConfiguration()
    {
        var (f, id, phone, sam) = KeepOffWithSam(removalDelaySeconds: 300);

        f.Service.EntrantCircuitDown(id, sam, "sam-tab");
        f.Time.Advance(4 * Minute);
        f.Service.EntrantCircuitUp(id, sam, "sam-tab");
        f.Time.Advance(10 * Minute);
        Assert.IsTrue(IsEntered(f, id, sam), "back at 4:00: still entered");

        f.Service.EntrantCircuitDown(id, sam, "sam-tab");
        f.Time.Advance(5 * Minute - Second);
        Assert.IsTrue(IsEntered(f, id, sam));
        f.Time.Advance(Second);
        Assert.IsFalse(IsEntered(f, id, sam));

        Assert.AreEqual(
            "You were removed from the drawing because your phone was disconnected for more than 5 minutes. Enter your name to join again.",
            f.Service.OpenEntry(id, phone).Removed!.Message);
    }

    // CAP-04 Entrant state transitions: connected while any tab is (plan A5).
    [TestMethod]
    public void OneConnectedTabKeepsTheEntrantConnected()
    {
        var (f, id, phone, sam) = KeepOffWithSam();
        f.Service.AttachEntry(id, phone, "sam-tab-2", _ => { }, _ => { });

        f.Service.EntrantCircuitDown(id, sam, "sam-tab");
        f.Time.Advance(10 * Minute);

        Assert.IsTrue(IsEntered(f, id, sam));
        Assert.IsTrue(f.Service.Find(id)!.Entrants.Single().IsConnected);

        // Once the other tab drops too, the 2 minutes start then.
        f.Service.EntrantCircuitDown(id, sam, "sam-tab-2");
        Assert.IsFalse(f.Service.Find(id)!.Entrants.Single().IsConnected);
        f.Time.Advance(2 * Minute);
        Assert.IsFalse(IsEntered(f, id, sam));
    }

    // CAP-04 Entrant state transitions: a tab that left the entered view no longer counts (plan A5).
    [TestMethod]
    public void LeavingTheEnteredViewCountsAsADisconnect()
    {
        var (f, id, _, sam) = KeepOffWithSam();

        f.Service.EntrantDetached(id, sam, "sam-tab");

        Assert.IsFalse(f.Service.Find(id)!.Entrants.Single().IsConnected);
        Assert.AreEqual(0, f.EntrantCircuitCount());
        f.Service.EntrantCircuitUp(id, sam, "sam-tab"); // a detached circuit can't bring it back
        Assert.IsFalse(f.Service.Find(id)!.Entrants.Single().IsConnected);
        f.Time.Advance(2 * Minute);
        Assert.IsFalse(IsEntered(f, id, sam));
    }

    // CAP-04-BR-06, PR-TEST-04: America/Chicago falls back at 02:00 CDT on 2026-11-01 (07:00 UTC).
    [TestMethod]
    public void AcrossTheFallBackHourTheDelayIsStillTwoMinutes()
    {
        // 06:59 UTC is 01:59 CDT; two minutes later is 07:01 UTC, 01:01 CST.
        var (f, id, _, sam) = KeepOffWithSam(start: new DateTimeOffset(2026, 11, 1, 6, 59, 0, TimeSpan.Zero));
        f.Time.SetLocalTimeZone(TimeZoneInfo.FindSystemTimeZoneById("America/Chicago"));
        f.Service.EntrantCircuitDown(id, sam, "sam-tab");

        f.Time.Advance(TimeSpan.FromMilliseconds(119_999));
        Assert.IsTrue(IsEntered(f, id, sam));
        f.Time.Advance(TimeSpan.FromMilliseconds(1));

        Assert.AreEqual(new DateTime(2026, 11, 1, 1, 1, 0), f.Time.GetLocalNow().DateTime, "fixture: the clock fell back");
        Assert.IsFalse(IsEntered(f, id, sam));
    }

    // Plan A6, CAP-04-BR-06
    [TestMethod]
    public void TheRemovalTrustsTheGenerationNotTheClock()
    {
        // A timer firing 10 ms early, with the current generation, removes the entrant.
        var (early, id, _, sam) = KeepOffWithSam();
        early.Service.EntrantCircuitDown(id, sam, "sam-tab");
        early.Time.Advance(TimeSpan.FromMilliseconds(119_990));
        var current = early.Generation(id, sam);
        Assert.IsTrue(early.Service.RemoveIfStillDisconnected(new RaffleSessionService.RemovalTicket(id, sam, current)));
        Assert.IsFalse(IsEntered(early, id, sam));

        // An earlier generation does nothing.
        var (stale, id2, _, sam2) = KeepOffWithSam();
        stale.Service.EntrantCircuitDown(id2, sam2, "sam-tab");
        var generation = stale.Generation(id2, sam2);
        Assert.IsFalse(stale.Service.RemoveIfStillDisconnected(new RaffleSessionService.RemovalTicket(id2, sam2, generation - 1)));
        Assert.IsTrue(IsEntered(stale, id2, sam2));

        // After a reconnect, the ticket of that disconnect does nothing.
        stale.Service.EntrantCircuitUp(id2, sam2, "sam-tab");
        Assert.IsFalse(stale.Service.RemoveIfStillDisconnected(new RaffleSessionService.RemovalTicket(id2, sam2, generation)));
        Assert.IsTrue(IsEntered(stale, id2, sam2));
    }

    // Plan A6, CAP-03-BR-06
    [TestMethod]
    public void EndingTheSessionDisposesRemovalTimers()
    {
        var (f, id, _, sam) = KeepOffWithSam();
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(id, host.Add, _ => { });
        f.Service.EntrantCircuitDown(id, sam, "sam-tab");
        var entrant = f.SessionObject(id).Entrants.Single();
        Assert.IsNotNull(entrant.RemovalTimer, "fixture: a timer is running");

        f.Service.End(id, SessionFixture.BrowserA);
        f.Time.Advance(5 * Minute);

        Assert.IsNull(entrant.RemovalTimer);
        Assert.HasCount(1, host, "only the disconnect; nothing after the end");
        CollectionAssert.AreEqual(new[] { "RaffleSessionCreated", "EntrantJoined", "RaffleSessionEnded" },
            f.Activity.Events.Select(e => e.Action).ToArray());
    }

    // CAP-03-BR-06, pre-build review M2: nothing about an ended or reset session's entrants is left.
    // CAP-05-BR-10, CAP-05 pre-build review Phase 3, m2: nor its draw, with a reveal's landing timer
    // or a lockout's unlock timer running.
    [TestMethod]
    [DataRow("host end", "revealing")]
    [DataRow("replace", "revealing")]
    [DataRow("expiry", "revealing")]
    [DataRow("reset", "revealing")]
    [DataRow("host end", "locked")]
    [DataRow("replace", "locked")]
    [DataRow("expiry", "locked")]
    [DataRow("reset", "locked")]
    public void AnEndedOrResetSessionLeavesNoEntrantStateBehind(string how, string draw)
    {
        var (f, id, _, sam) = KeepOffWithSam();
        var ben = f.Enter(id, "Ben", circuitId: "ben-tab");
        var cy = f.Enter(id, "Cy", circuitId: "cy-tab");
        f.Service.EntrantCircuitDown(id, sam, "sam-tab");                 // a running timer
        f.Service.EntrantCircuitClosed(id, ben.EntrantId!, "ben-tab");
        f.Service.RemoveDisconnectedNow(id);                               // a removed entry (and Sam's)
        f.Service.EntrantCircuitDown(id, cy.EntrantId!, "cy-tab");
        f.Service.EntrantCircuitUp(id, cy.EntrantId!, "cy-tab");
        f.Enter(id, "Di", circuitId: "di-tab");
        f.Service.EntrantCircuitDown(id, f.Service.Find(id)!.Entrants.Single(e => e.Name == "Di").EntrantId, "di-tab");
        f.Picks.Next(0);
        f.Shrink(id);
        f.Draw(id);
        if (draw == "locked")
        {
            f.Time.Advance(TimeSpan.FromSeconds(3));
        }

        var session = f.SessionObject(id);
        var entrants = session.Entrants.ToList();
        Assert.IsNotNull(draw == "locked" ? session.UnlockTimer : session.LandingTimer, "fixture: a " + draw + " timer");
        Assert.IsNotEmpty(session.Wins, "fixture: a win");
        Assert.IsNotEmpty(session.RemovedEntries, "fixture: removed entries");
        Assert.IsTrue(entrants.Any(e => e.RemovalTimer is not null), "fixture: a removal timer");
        Assert.AreEqual(2, f.EntrantCircuitCount(), "fixture: Cy's and Di's circuits");

        switch (how)
        {
            case "host end": f.Service.End(id, SessionFixture.BrowserA); break;
            case "replace": f.Create(name: "Next", replaceSessionId: id); break;
            case "expiry": f.Service.ExpireNow(id); break;
            case "reset": f.Service.ResetAll(); break;
        }

        Assert.AreEqual(0, f.EntrantCircuitCount());
        Assert.IsEmpty(session.RemovedEntries);
        Assert.IsEmpty(session.Entrants);
        Assert.IsEmpty(session.EntrantsByNameKey);
        Assert.IsEmpty(session.EntrantsByDeviceKey);
        Assert.IsNull(session.LandingTimer);
        Assert.IsNull(session.UnlockTimer);
        Assert.IsNull(session.LockoutDrawNumber);
        Assert.IsNull(session.ShownWinId);
        Assert.IsEmpty(session.Wins);
        foreach (var entrant in entrants)
        {
            Assert.IsNull(entrant.RemovalTimer, entrant.Name);
            Assert.IsEmpty(entrant.Circuits, entrant.Name);
            Assert.IsEmpty(entrant.Subscribers, entrant.Name);
        }

        // Timers that would have fired do nothing.
        f.Time.Advance(5 * Minute);
    }

    // Pre-build review M2: host presence never touches an entrant circuit, and the reverse.
    [TestMethod]
    public void HostCircuitCallsIgnoreEntrantCircuits()
    {
        var (f, id, _, sam) = KeepOffWithSam();
        f.Service.HostAttached(id, "host-tab");

        f.Service.HostDisconnected("sam-tab");
        f.Service.HostCircuitClosed("sam-tab");

        Assert.IsTrue(f.Service.Find(id)!.Entrants.Single().IsConnected);
        Assert.AreEqual(1, f.EntrantCircuitCount());
        Assert.AreEqual((1, 1, 1, 1), f.StoreCounts());

        f.Service.EntrantCircuitDown(id, sam, "host-tab");
        f.Service.EntrantCircuitClosed(id, sam, "host-tab");
        f.Service.EntrantDetached(id, sam, "host-tab");

        Assert.AreEqual((1, 1, 1, 1), f.StoreCounts(), "the host tab is still attached");
        Assert.IsTrue(f.Service.Find(id)!.Entrants.Single().IsConnected);
        f.Time.Advance(30 * Minute);
        Assert.AreEqual(0, f.Service.ExpireAbsentSessions(), "the host tab still holds the session open");
    }
}
