using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>
/// CAP-05-BR-13, CFG-02: Show Winner stays disabled after a landing (plan A10). The unlock timer's
/// callback is authoritative; nothing reads the clock (pre-build review Phase 3, M1).
/// </summary>
[TestClass]
public class LockoutTests
{
    private static readonly TimeSpan Reveal = TimeSpan.FromSeconds(3);

    private static (SessionFixture F, string Id, List<RaffleSessionSnapshot> Host) LandedOnAna(int? lockoutSeconds = null,
        bool keepDisconnectedEntrants = true)
    {
        var f = new SessionFixture(lockoutSeconds: lockoutSeconds);
        var s = f.Create(keepDisconnectedEntrants: keepDisconnectedEntrants);
        f.Shrink(s.SessionId);
        f.Enter(s.SessionId, "Ana", circuitId: "ana-tab");
        f.Enter(s.SessionId, "Ben");
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, host.Add, _ => { });
        f.Picks.Next(0);
        f.Draw(s.SessionId);
        f.Time.Advance(Reveal);
        return (f, s.SessionId, host);
    }

    // AC-05-29, CAP-05-BR-06, BR-13, CFG-02
    [TestMethod]
    public void AC_05_29_ShowWinnerStaysDisabledForTwoSecondsAfterALanding()
    {
        var (f, id, host) = LandedOnAna();
        Assert.AreEqual(new DrawView(DrawState.Ready, 1, null, "Ana", false, false), f.DrawView(id), "landed at 3 s");

        f.Time.Advance(TimeSpan.FromMilliseconds(1_999));

        var version = f.Service.Find(id)!.Version;
        Assert.IsFalse(f.DrawView(id).CanDraw, "at 4.999 s");
        Assert.AreEqual(new DrawResult(DrawOutcome.Locked, null), f.Service.Draw(id, SessionFixture.BrowserA));
        Assert.HasCount(1, DrawServiceTests.WinsOf(f, id), "no win");
        Assert.AreEqual(version, f.Service.Find(id)!.Version, "a refusal changes nothing");
        CollectionAssert.AreEqual(new[] { 2 }, f.Picks.Counts.ToArray());
        Assert.HasCount(1, f.Activity.Named("WinnerDrawn"));

        f.Time.Advance(TimeSpan.FromMilliseconds(1));

        // At 5 s the unlock raises a new version to every host tab with Show Winner enabled.
        var unlocked = new DrawView(DrawState.Ready, 1, null, "Ana", true, false);
        Assert.AreEqual(unlocked, host[^1].Draw);
        Assert.AreEqual(version + 1, host[^1].Version);
        Assert.AreEqual(unlocked, f.DrawView(id));
        lock (f.Store.Gate)
        {
            Assert.IsNull(f.Store.Find(id)!.UnlockTimer);
        }

        f.Picks.Next(0);
        Assert.AreEqual(new DrawResult(DrawOutcome.Started, 2), f.Service.Draw(id, SessionFixture.BrowserA));
    }

    // AC-05-29: CAP-05-CFG-02 set to 0 enables Show Winner at the landing.
    [TestMethod]
    public void AC_05_29_ALockoutOfZeroUnlocksAtTheLanding()
    {
        var (f, id, host) = LandedOnAna(lockoutSeconds: 0);

        Assert.AreEqual(new DrawView(DrawState.Ready, 1, null, "Ana", true, false), f.DrawView(id));
        Assert.AreEqual(f.DrawView(id), host[^1].Draw);
        lock (f.Store.Gate)
        {
            Assert.IsNull(f.Store.Find(id)!.UnlockTimer);
            Assert.IsNull(f.Store.Find(id)!.LockedUntil);
        }

        f.Picks.Next(0);
        Assert.AreEqual(new DrawResult(DrawOutcome.Started, 2), f.Service.Draw(id, SessionFixture.BrowserA));
    }

    // Pre-build review Phase 3, M1: the unlock callback decides, not the clock. Fired early, at 3.5 s,
    // it unlocks; a stale or repeated ticket does nothing; the disposed timer never fires.
    [TestMethod]
    public void TheUnlockTimerDecidesEvenWhenItFiresEarly()
    {
        var (f, id, host) = LandedOnAna();
        f.Time.Advance(TimeSpan.FromMilliseconds(500));
        Assert.IsFalse(f.Service.UnlockIfStillLocked(new RaffleSessionService.DrawTicket(id, 7)), "a ticket for another draw");
        Assert.IsFalse(f.DrawView(id).CanDraw);
        var raised = host.Count;

        Assert.IsTrue(f.Service.UnlockIfStillLocked(new RaffleSessionService.DrawTicket(id, 1)));

        Assert.IsTrue(f.DrawView(id).CanDraw, "the clock says 1.5 s remain; the callback is authoritative");
        Assert.HasCount(raised + 1, host);
        Assert.IsTrue(host[^1].Draw.CanDraw);
        Assert.IsFalse(f.Service.UnlockIfStillLocked(new RaffleSessionService.DrawTicket(id, 1)), "already unlocked");
        f.Time.Advance(TimeSpan.FromSeconds(2));
        Assert.HasCount(raised + 1, host, "the disposed timer never fires");

        f.Picks.Next(0);
        Assert.AreEqual(DrawOutcome.Started, f.Service.Draw(id, SessionFixture.BrowserA).Outcome);
    }

    // Pre-build review Phase 3, m3, CAP-05-BR-10: ending during the lockout disposes the unlock timer
    // and nothing is raised after the end.
    [TestMethod]
    public void EndingDuringTheLockoutDisposesTheUnlockTimer()
    {
        var (f, id, host) = LandedOnAna();
        var session = f.SessionObject(id);
        lock (f.Store.Gate)
        {
            Assert.IsNotNull(session.UnlockTimer, "fixture: the lockout is running");
        }

        var raised = host.Count;
        f.Time.Advance(TimeSpan.FromSeconds(1));
        f.Service.End(id, SessionFixture.BrowserA);
        f.Time.Advance(TimeSpan.FromSeconds(5));

        Assert.HasCount(raised, host);
        Assert.IsFalse(f.Service.UnlockIfStillLocked(new RaffleSessionService.DrawTicket(id, 1)));
        lock (f.Store.Gate)
        {
            Assert.IsNull(session.UnlockTimer);
            Assert.IsNull(session.LockoutDrawNumber);
            Assert.IsNull(session.LockedUntil);
        }

        Assert.AreEqual(1, f.Activity.Named("RaffleSessionEnded").Single().Properties["winCount"], "Ana's win landed");
    }

    // Pre-build review Phase 3, m4, CAP-05-BR-11: removing the shown winner during the lockout cancels
    // it, so Show Winner is enabled at once.
    [TestMethod]
    public void RemovingTheShownWinnerDuringTheLockoutCancelsIt()
    {
        var (f, id, host) = LandedOnAna(keepDisconnectedEntrants: false);
        var ana = f.Service.Find(id)!.Entrants.Single(e => e.Name == "Ana");
        f.Time.Advance(TimeSpan.FromMilliseconds(500));
        f.Service.EntrantCircuitDown(id, ana.EntrantId, "ana-tab");
        Assert.IsFalse(f.DrawView(id).CanDraw, "fixture: still locked");

        f.Service.RemoveDisconnectedNow(id);

        Assert.AreEqual(new DrawView(DrawState.Ready, 1, null, null, true, false), f.DrawView(id));
        Assert.AreEqual(f.DrawView(id), host[^1].Draw);
        lock (f.Store.Gate)
        {
            Assert.IsNull(f.Store.Find(id)!.UnlockTimer);
        }

        f.Picks.Next(0);
        Assert.AreEqual(DrawOutcome.Started, f.Service.Draw(id, SessionFixture.BrowserA).Outcome);
    }
}
