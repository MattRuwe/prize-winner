using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-05-BR-07 to BR-10: the reveal, its landing timer and the winner's phone (plan A10, A12), on a fake clock.</summary>
[TestClass]
public class RevealTests
{
    private static readonly TimeSpan Ms = TimeSpan.FromMilliseconds(1);
    private static readonly TimeSpan Reveal = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan Lockout = TimeSpan.FromSeconds(2);

    private sealed record Room(SessionFixture F, string Id, EntryResult Ana, EntryResult Ben, EntryResult Cy,
        List<EntryState> AnaHeard, List<EntryState> BenHeard, List<EntryState> CyHeard, string AnaPhone, string BenPhone);

    private static Room AnaBenCy(int? revealSeconds = null)
    {
        var f = new SessionFixture(revealSeconds: revealSeconds);
        var s = f.Create();
        f.Shrink(s.SessionId);
        List<EntryState> anaHeard = [], benHeard = [], cyHeard = [];
        var anaPhone = SessionFixture.NewCredential();
        var benPhone = SessionFixture.NewCredential();
        var ana = f.Enter(s.SessionId, "Ana", anaPhone, onChanged: anaHeard.Add);
        var ben = f.Enter(s.SessionId, "Ben", benPhone, onChanged: benHeard.Add);
        var cy = f.Enter(s.SessionId, "Cy", onChanged: cyHeard.Add);
        return new Room(f, s.SessionId, ana, ben, cy, anaHeard, benHeard, cyHeard, anaPhone, benPhone);
    }

    // AC-05-08, CAP-05-BR-07, UC-01 steps 5 and 6
    [TestMethod]
    public void AC_05_08_TheRevealLandsAtThreeSeconds()
    {
        var r = AnaBenCy();
        var f = r.F;
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(r.Id, host.Add, _ => { });
        var pressedAt = f.Time.GetTimestamp();
        f.Picks.Next(1);
        f.Draw(r.Id);

        f.Time.Advance(TimeSpan.FromMilliseconds(2_999));

        Assert.AreEqual(new DrawView(DrawState.Revealing, 1, pressedAt + (3 * f.Time.TimestampFrequency), null, false, false), f.DrawView(r.Id));
        Assert.HasCount(1, host, "only the press so far");
        Assert.IsFalse(DrawServiceTests.WinsOf(f, r.Id).Single().Landed);

        f.Time.Advance(Ms);

        // Landed: Ben on the overlay, Ready, Show Winner held by the lockout (CAP-05-BR-13).
        var landed = new DrawView(DrawState.Ready, 1, null, "Ben", false, false);
        Assert.AreEqual(landed, f.DrawView(r.Id));
        Assert.HasCount(2, host);
        Assert.AreEqual(landed, host[1].Draw);
        Assert.AreEqual(host[0].Version + 1, host[1].Version);
        Assert.AreEqual(1, host[1].WinCount);
        var win = DrawServiceTests.WinsOf(f, r.Id).Single();
        Assert.IsTrue(win.Landed);
        Assert.AreEqual(pressedAt + (3 * f.Time.TimestampFrequency), win.LandedAt);
        lock (f.Store.Gate)
        {
            Assert.IsNull(f.Store.Find(r.Id)!.LandingTimer);
        }
    }

    // Plan A10: like the removal timer, the landing trusts its draw number, not the clock; a stale
    // ticket does nothing.
    [TestMethod]
    public void TheLandingTrustsTheDrawNumberNotTheClock()
    {
        var r = AnaBenCy();
        var f = r.F;
        f.Picks.Next(0);
        f.Draw(r.Id);
        f.Time.Advance(TimeSpan.FromSeconds(1));

        Assert.IsFalse(f.Service.LandIfStillRevealing(new RaffleSessionService.DrawTicket(r.Id, 2)), "a ticket for another draw");
        Assert.AreEqual(DrawState.Revealing, f.DrawView(r.Id).State);

        // The timer firing early, at 1 s, still lands.
        Assert.IsTrue(f.Service.LandIfStillRevealing(new RaffleSessionService.DrawTicket(r.Id, 1)));
        Assert.AreEqual(new DrawView(DrawState.Ready, 1, null, "Ana", false, false), f.DrawView(r.Id));
        Assert.HasCount(1, r.AnaHeard);

        // A second landing of the same draw does nothing, and the disposed timer never fires.
        Assert.IsFalse(f.Service.LandIfStillRevealing(new RaffleSessionService.DrawTicket(r.Id, 1)));
        var version = f.Service.Find(r.Id)!.Version;
        f.Time.Advance(TimeSpan.FromMilliseconds(1_999));
        Assert.AreEqual(version, f.Service.Find(r.Id)!.Version);
        Assert.HasCount(1, r.AnaHeard);
    }

    // AC-05-09, CAP-05-BR-06, UC-01 1.exc.2
    [TestMethod]
    public void AC_05_09_ADrawDuringTheRevealChangesNothing()
    {
        var r = AnaBenCy();
        var f = r.F;
        f.Picks.Next(1);
        f.Draw(r.Id);
        f.Time.Advance(TimeSpan.FromSeconds(1));
        var before = f.Service.Find(r.Id)!;

        var second = f.Service.Draw(r.Id, SessionFixture.BrowserA);

        Assert.AreEqual(new DrawResult(DrawOutcome.RevealInProgress, null), second);
        Assert.IsFalse(f.DrawView(r.Id).CanDraw);
        Assert.AreEqual(before.Version, f.Service.Find(r.Id)!.Version);
        Assert.AreEqual(before.Draw, f.DrawView(r.Id));
        Assert.HasCount(1, DrawServiceTests.WinsOf(f, r.Id));
        CollectionAssert.AreEqual(new[] { 3 }, f.Picks.Counts.ToArray());
        Assert.HasCount(1, f.Activity.Named("WinnerDrawn"));
    }

    // AC-05-12, CAP-05-DEC-12, UC-01 4.alt.1
    [TestMethod]
    public void AC_05_12_ALateSubscriberGetsTheSameEndTime()
    {
        var r = AnaBenCy();
        var f = r.F;
        f.Picks.Next(1);
        f.Draw(r.Id);
        f.Time.Advance(TimeSpan.FromMilliseconds(1_200));

        var late = new List<RaffleSessionSnapshot>();
        var subscribed = f.Service.Subscribe(r.Id, late.Add, _ => { });

        var view = subscribed.Snapshot!.Draw;
        Assert.AreEqual(DrawState.Revealing, view.State);
        Assert.IsNull(view.ShownWinnerName);
        Assert.AreEqual(TimeSpan.FromMilliseconds(1_800), f.Time.GetElapsedTime(f.Time.GetTimestamp(), view.RevealEndsAt!.Value));

        f.Time.Advance(TimeSpan.FromMilliseconds(1_800));

        Assert.HasCount(1, late);
        Assert.AreEqual("Ben", late[0].Draw.ShownWinnerName, "the late tab lands with the others");

        // After the landing, a new tab (or a refresh) gets the overlay.
        Assert.AreEqual("Ben", f.Service.Subscribe(r.Id, _ => { }, _ => { }).Snapshot!.Draw.ShownWinnerName);
    }

    // AC-05-13, CAP-05-UC-01 step 4
    [TestMethod]
    public void AC_05_13_ANewDrawClearsTheShownWinner()
    {
        var r = AnaBenCy();
        var f = r.F;
        f.Picks.Next(1, 0);
        f.Draw(r.Id);
        f.LandAndUnlock();
        Assert.AreEqual("Ben", f.DrawView(r.Id).ShownWinnerName, "fixture: Ben's overlay");
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(r.Id, host.Add, _ => { });

        f.Draw(r.Id);

        Assert.HasCount(1, host);
        Assert.AreEqual(DrawState.Revealing, host[0].Draw.State);
        Assert.AreEqual(2, host[0].Draw.DrawNumber);
        Assert.IsNull(host[0].Draw.ShownWinnerName, "the overlay clears as the reveal starts");

        f.Time.Advance(Reveal);

        Assert.AreEqual("Ana", f.DrawView(r.Id).ShownWinnerName);
        Assert.AreEqual("Ana", host[1].Draw.ShownWinnerName);
    }

    // AC-05-14, CAP-05-BR-09, DEC-09
    [TestMethod]
    public void AC_05_14_OnlyTheWinnersViewChangesAndOnlyAtTheLanding()
    {
        var r = AnaBenCy();
        var f = r.F;
        f.Picks.Next(1);

        f.Draw(r.Id);
        f.Time.Advance(TimeSpan.FromMilliseconds(2_999));

        Assert.IsEmpty(r.AnaHeard);
        Assert.IsEmpty(r.BenHeard, "nothing reaches the winner's phone before the landing");
        Assert.IsEmpty(r.CyHeard);
        Assert.IsFalse(f.Service.OpenEntry(r.Id, r.BenPhone).State!.HasWon, "not even on a refresh");

        f.Time.Advance(Ms);

        var version = f.Service.Find(r.Id)!.Version;
        Assert.HasCount(1, r.BenHeard);
        Assert.AreEqual(new EntryState(version, "Holiday Party 2026", "Ben", HasWon: true, Removed: false), r.BenHeard[0]);
        Assert.IsEmpty(r.AnaHeard);
        Assert.IsEmpty(r.CyHeard);

        // The lockout ending tells host tabs, not phones.
        f.Time.Advance(Lockout);
        Assert.HasCount(1, r.BenHeard);
        Assert.IsEmpty(r.AnaHeard);
        Assert.IsEmpty(r.CyHeard);
    }

    // AC-05-15, CAP-05-BR-09, DEC-05
    [TestMethod]
    public void AC_05_15_AWinnerKeepsTheWinThroughLaterDrawsAndRounds()
    {
        var r = AnaBenCy();
        var f = r.F;

        // Ana, Ben, Cy win round 1; draw 4 starts round 2 and picks Cy.
        f.Picks.Next(0, 0, 0, 2);
        for (var i = 0; i < 4; i++)
        {
            f.Draw(r.Id);
            f.LandAndUnlock();
        }

        Assert.AreEqual(2, DrawServiceTests.WinsOf(f, r.Id).Last().PoolRound, "fixture: round 2 started");
        Assert.HasCount(1, r.AnaHeard, "Ana heard her own landing only");
        Assert.IsTrue(r.AnaHeard[0].HasWon);

        // Through OpenEntry, as after a refresh, and on the test endpoint's rows.
        Assert.IsTrue(f.Service.OpenEntry(r.Id, r.AnaPhone).State!.HasWon);
        Assert.IsTrue(f.Service.OpenEntry(r.Id, r.BenPhone).State!.HasWon);
        CollectionAssert.AreEqual(new[] { true, true, true }, f.Service.ListEntrants(r.Id)!.Select(e => e.HasWon).ToArray());
    }

    // AC-05-16, CAP-05-BR-10, UC-01 5.exc.1, plan A14
    [TestMethod]
    [DataRow("host end", "RaffleSessionEnded")]
    [DataRow("expiry", "RaffleSessionExpired")]
    public void AC_05_16_EndingMidRevealNeverLands(string how, string action)
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        var heard = new List<EntryState>();
        var ended = new List<SessionEnded>();
        var phone = SessionFixture.NewCredential();
        f.Enter(s.SessionId, "Ana", phone, onChanged: heard.Add, onEnded: ended.Add);
        var host = new List<RaffleSessionSnapshot>();
        var hostEnded = new List<SessionEnded>();
        f.Service.Subscribe(s.SessionId, host.Add, hostEnded.Add);
        f.Picks.Next(0);
        f.Draw(s.SessionId);
        f.Time.Advance(TimeSpan.FromMilliseconds(1_500));
        var session = f.SessionObject(s.SessionId);

        if (how == "host end")
        {
            f.Service.End(s.SessionId, SessionFixture.BrowserA);
        }
        else
        {
            f.Service.ExpireNow(s.SessionId);
        }

        f.Time.Advance(TimeSpan.FromSeconds(5));

        Assert.IsEmpty(heard, "no win ever reaches the phone");
        Assert.HasCount(1, ended);
        Assert.HasCount(1, host, "only the press: nothing after the end");
        Assert.HasCount(1, hostEnded);
        Assert.AreEqual(OpenEntryOutcome.Ended, f.Service.OpenEntry(s.SessionId, phone).Outcome);
        Assert.IsFalse(f.Service.LandIfStillRevealing(new RaffleSessionService.DrawTicket(s.SessionId, 1)));
        lock (f.Store.Gate)
        {
            Assert.IsNull(session.LandingTimer);
            Assert.IsEmpty(session.Wins);
        }

        var last = f.Activity.Events[^1];
        Assert.AreEqual(action, last.Action);
        Assert.AreEqual(0, last.Properties["winCount"], "the reveal never landed");
    }

    // AC-05-21, CAP-05-BR-08
    [TestMethod]
    public void AC_05_21_AnEntrantJoiningMidRevealDoesNotChangeTheWinner()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        f.Enter(s.SessionId, "Ana");
        f.Picks.Next(0);
        f.Draw(s.SessionId);
        f.Time.Advance(TimeSpan.FromSeconds(1));
        var before = f.DrawView(s.SessionId);
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, host.Add, _ => { });

        f.Enter(s.SessionId, "Dee");

        Assert.HasCount(1, host);
        CollectionAssert.AreEqual(new[] { "Ana", "Dee" }, host[0].EntrantNames.ToArray(), "Dee joins the starfield");
        Assert.AreEqual(before, host[0].Draw, "the same reveal");

        f.Time.Advance(TimeSpan.FromSeconds(2));

        Assert.AreEqual("Ana", f.DrawView(s.SessionId).ShownWinnerName);
        CollectionAssert.AreEqual(new[] { 1 }, f.Picks.Counts.ToArray(), "no second pick");
    }

    // AC-05-25, CAP-05-CFG-01
    [TestMethod]
    public void AC_05_25_TheRevealFollowsConfiguration()
    {
        var r = AnaBenCy(revealSeconds: 6);
        var f = r.F;
        var pressedAt = f.Time.GetTimestamp();
        f.Picks.Next(2);
        f.Draw(r.Id);
        Assert.AreEqual(pressedAt + (6 * f.Time.TimestampFrequency), f.DrawView(r.Id).RevealEndsAt);

        f.Time.Advance(TimeSpan.FromMilliseconds(5_999));
        Assert.AreEqual(DrawState.Revealing, f.DrawView(r.Id).State);

        f.Time.Advance(Ms);
        Assert.AreEqual(new DrawView(DrawState.Ready, 1, null, "Cy", false, false), f.DrawView(r.Id));
    }
}
