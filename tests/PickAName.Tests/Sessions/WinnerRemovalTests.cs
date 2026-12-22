using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>
/// CAP-05-BR-11, UC-03, UC-01 5.exc.2: a removed entrant's wins go, and the overlay or the reveal with
/// them (plan A13), in sessions that don't keep disconnected entrants.
/// </summary>
[TestClass]
public class WinnerRemovalTests
{

    // AC-05-17, CAP-05-BR-11, UC-03 steps 1 and 2
    [TestMethod]
    public void AC_05_17_RemovingTheShownWinnerClearsTheOverlay()
    {
        var f = new SessionFixture();
        var s = f.Create(keepDisconnectedEntrants: false);
        f.Shrink(s.SessionId);
        f.Enter(s.SessionId, "Ana");
        var sam = f.Enter(s.SessionId, "Sam", circuitId: "sam-tab");
        f.Picks.Next(1);
        f.Draw(s.SessionId);
        f.LandAndUnlock();
        Assert.AreEqual("Sam", f.DrawView(s.SessionId).ShownWinnerName, "fixture: Sam's overlay");
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, host.Add, _ => { });
        f.Service.EntrantCircuitDown(s.SessionId, sam.EntrantId!, "sam-tab");

        // CAP-04-CFG-01: removed 2 minutes after the disconnect.
        f.Time.Advance(TimeSpan.FromMinutes(2));

        var expected = new DrawView(DrawState.Ready, 1, null, null, true, false);
        Assert.AreEqual(expected, f.DrawView(s.SessionId), "no overlay; Show Winner enabled with Ana left");
        Assert.AreEqual(expected, host[^1].Draw);
        CollectionAssert.AreEqual(new[] { "Ana" }, host[^1].EntrantNames.ToArray());
        Assert.IsEmpty(DrawServiceTests.WinsOf(f, s.SessionId), "Sam's win is gone and no other was drawn");
        Assert.AreEqual(0, f.Service.Find(s.SessionId)!.WinCount);
        CollectionAssert.AreEqual(new[] { 2 }, f.Picks.Counts.ToArray());
    }

    // AC-05-18, CAP-05-UC-01 5.exc.2
    [TestMethod]
    public void AC_05_18_RemovingTheRevealingWinnerStopsTheReveal()
    {
        var f = new SessionFixture();
        var s = f.Create(keepDisconnectedEntrants: false);
        f.Shrink(s.SessionId);
        f.Enter(s.SessionId, "Ana");
        var samHeard = new List<EntryState>();
        var sam = f.Enter(s.SessionId, "Sam", circuitId: "sam-tab", onChanged: samHeard.Add);
        f.Service.EntrantCircuitDown(s.SessionId, sam.EntrantId!, "sam-tab");
        f.Picks.Next(1);
        f.Draw(s.SessionId);
        f.Time.Advance(TimeSpan.FromSeconds(1));
        var session = f.SessionObject(s.SessionId);

        Assert.AreEqual(1, f.Service.RemoveDisconnectedNow(s.SessionId));

        var expected = new DrawView(DrawState.Ready, 1, null, null, true, false);
        Assert.AreEqual(expected, f.DrawView(s.SessionId));
        Assert.IsEmpty(DrawServiceTests.WinsOf(f, s.SessionId));
        lock (f.Store.Gate)
        {
            Assert.IsNull(session.LandingTimer);
            Assert.IsNull(session.UnlockTimer);
        }

        // The landing time passes: nothing lands, nothing is raised, nothing is drawn.
        var version = f.Service.Find(s.SessionId)!.Version;
        f.Time.Advance(TimeSpan.FromSeconds(5));
        Assert.AreEqual(version, f.Service.Find(s.SessionId)!.Version);
        Assert.AreEqual(expected, f.DrawView(s.SessionId));
        Assert.IsFalse(samHeard.Any(e => e.HasWon), "Sam's phone never shows a win");
        CollectionAssert.AreEqual(new[] { 2 }, f.Picks.Counts.ToArray());
    }

    // AC-05-28, CAP-05-UC-03 2.alt.1
    [TestMethod]
    public void AC_05_28_RemovingAnEarlierWinnerLeavesTheOverlay()
    {
        var f = new SessionFixture();
        var s = f.Create(keepDisconnectedEntrants: false);
        f.Shrink(s.SessionId);
        var ana = f.Enter(s.SessionId, "Ana", circuitId: "ana-tab");
        var ben = f.Enter(s.SessionId, "Ben");
        f.Picks.Next(0, 0);
        f.Draw(s.SessionId);
        f.LandAndUnlock();
        f.Draw(s.SessionId);
        f.LandAndUnlock();
        Assert.AreEqual("Ben", f.DrawView(s.SessionId).ShownWinnerName, "fixture: Ben's overlay from draw 2");
        f.Service.EntrantCircuitDown(s.SessionId, ana.EntrantId!, "ana-tab");

        f.Service.RemoveDisconnectedNow(s.SessionId);

        // Ben's overlay stays; Ana's win is gone; Ben alone has won round 1, so the notice shows.
        Assert.AreEqual(new DrawView(DrawState.Ready, 2, null, "Ben", true, true), f.DrawView(s.SessionId));
        var wins = DrawServiceTests.WinsOf(f, s.SessionId);
        Assert.HasCount(1, wins);
        Assert.AreEqual(ben.EntrantId, wins[0].EntrantId);
        Assert.AreEqual(2, wins[0].DrawNumber);
    }

    // AC-05-19, CAP-04-BR-07, CAP-05-UC-02 2.alt.1
    [TestMethod]
    public void AC_05_19_AReEnteredWinnerHasNoWinsAndIsEligible()
    {
        var f = new SessionFixture();
        var s = f.Create(keepDisconnectedEntrants: false);
        f.Shrink(s.SessionId);
        f.Enter(s.SessionId, "Ana");
        var samPhone = SessionFixture.NewCredential();
        var sam = f.Enter(s.SessionId, "Sam", samPhone, "sam-tab");
        f.Picks.Next(1);
        f.Draw(s.SessionId);
        f.LandAndUnlock();
        f.Service.EntrantCircuitDown(s.SessionId, sam.EntrantId!, "sam-tab");
        f.Service.RemoveDisconnectedNow(s.SessionId);

        var again = f.Enter(s.SessionId, "Sam", samPhone, "sam-tab-2");

        Assert.AreNotEqual(sam.EntrantId, again.EntrantId);
        Assert.IsFalse(again.State!.HasWon, "the phone shows no win");
        Assert.IsFalse(f.Service.OpenEntry(s.SessionId, samPhone).State!.HasWon);

        // Round 1 still; Ana and the new Sam are both eligible.
        f.Picks.Next(1);
        f.Draw(s.SessionId);
        var win = DrawServiceTests.WinsOf(f, s.SessionId).Single();
        Assert.AreEqual(again.EntrantId, win.EntrantId);
        Assert.AreEqual(1, win.PoolRound);
        CollectionAssert.AreEqual(new[] { 2, 2 }, f.Picks.Counts.ToArray());
    }

    // AC-05-20, CAP-05-BR-05, UC-03 step 3
    [TestMethod]
    public void AC_05_20_RemovingTheLastNonWinnerShowsTheNotice()
    {
        var f = new SessionFixture();
        var s = f.Create(keepDisconnectedEntrants: false);
        f.Shrink(s.SessionId);
        f.Enter(s.SessionId, "Ana");
        var ben = f.Enter(s.SessionId, "Ben", circuitId: "ben-tab");
        f.Picks.Next(0);
        f.Draw(s.SessionId);
        f.LandAndUnlock();
        Assert.IsFalse(f.DrawView(s.SessionId).EveryoneHasWon, "fixture: Ben hasn't won");
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, host.Add, _ => { });
        f.Service.EntrantCircuitDown(s.SessionId, ben.EntrantId!, "ben-tab");

        f.Service.RemoveDisconnectedNow(s.SessionId);

        Assert.AreEqual(new DrawView(DrawState.Ready, 1, null, "Ana", true, true), host[^1].Draw);
        Assert.AreEqual(host[^1].Draw, f.DrawView(s.SessionId));
    }
}
