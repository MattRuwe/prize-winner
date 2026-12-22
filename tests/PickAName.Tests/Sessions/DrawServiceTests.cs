using Microsoft.Extensions.Options;
using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-05-UC-01: who may draw, who is eligible, and rounds (plan A9), on a fake clock with scripted picks.</summary>
[TestClass]
public class DrawServiceTests
{
    private static readonly TimeSpan Reveal = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan Lockout = TimeSpan.FromSeconds(2);

    /// <summary>The reveal lands (CAP-05-CFG-01, 3 s) and the lockout passes (CFG-02, 2 s).</summary>
    private static void LandAndUnlock(SessionFixture f) => f.LandAndUnlock();

    internal static List<Win> WinsOf(SessionFixture f, string sessionId)
    {
        lock (f.Store.Gate)
        {
            return f.Store.Find(sessionId)!.Wins.ToList();
        }
    }

    // AC-05-01, CAP-05-BR-06, UC-01 1.exc.1
    [TestMethod]
    public void AC_05_01_NoEntrantsMeansNoDraw()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, host.Add, _ => { });
        Assert.IsFalse(f.DrawView(s.SessionId).CanDraw);

        var result = f.Service.Draw(s.SessionId, SessionFixture.BrowserA);

        Assert.AreEqual(new DrawResult(DrawOutcome.NoEntrants, null), result);
        Assert.IsFalse(result.Success);
        var read = f.Service.Find(s.SessionId)!;
        // Version 1 at creation, 2 after the shrink (CAP-03-UC-05); the refused draw adds nothing.
        Assert.AreEqual(2L, read.Version, "a refusal changes nothing");
        Assert.AreEqual(new DrawView(DrawState.Ready, 0, null, null, false, false), read.Draw);
        Assert.AreEqual(0, read.WinCount);
        Assert.IsEmpty(WinsOf(f, s.SessionId));
        Assert.IsEmpty(host);
        Assert.IsEmpty(f.Picks.Counts);
        Assert.IsEmpty(f.Activity.Named("WinnerDrawn"));

        f.Enter(s.SessionId, "Ana");

        Assert.IsTrue(f.DrawView(s.SessionId).CanDraw);
    }

    // AC-05-02, CAP-05-BR-02, BR-03, PR-TEST-02
    [TestMethod]
    public void AC_05_02_ADrawRecordsOneWinInRoundOne()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        f.Enter(s.SessionId, "Ana");
        var ben = f.Enter(s.SessionId, "Ben");
        f.Enter(s.SessionId, "Cy");
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, host.Add, _ => { });
        var versionBefore = f.Service.Find(s.SessionId)!.Version;
        var pressedAt = f.Time.GetTimestamp();
        f.Picks.Next(1);

        var result = f.Service.Draw(s.SessionId, SessionFixture.BrowserA);

        Assert.AreEqual(new DrawResult(DrawOutcome.Started, 1), result);
        Assert.IsTrue(result.Success);

        // The one Win, every field from hand: Ben (index 1 of three, join order), round 1, draw 1,
        // drawn at the press, not landed.
        var win = WinsOf(f, s.SessionId).Single();
        Assert.AreEqual(ben.EntrantId, win.EntrantId);
        Assert.AreEqual(1, win.PoolRound);
        Assert.AreEqual(1, win.DrawNumber);
        Assert.AreEqual(pressedAt, win.DrawnAt);
        Assert.IsFalse(win.Landed);
        Assert.IsNull(win.LandedAt);
        Assert.MatchesRegex(new System.Text.RegularExpressions.Regex("^[0-9a-f]{32}$"), win.WinId);
        CollectionAssert.AreEqual(new[] { 3 }, f.Picks.Counts.ToArray(), "three eligible");

        // Revealing, ending 3 s after the press; no winner name anywhere in the host's view.
        var expected = new DrawView(DrawState.Revealing, 1, pressedAt + (3 * f.Time.TimestampFrequency), null, false, false);
        var read = f.Service.Find(s.SessionId)!;
        Assert.AreEqual(expected, read.Draw);
        Assert.AreEqual(versionBefore + 1, read.Version);
        Assert.AreEqual(0, read.WinCount, "winCount counts landed wins only");
        Assert.HasCount(1, host);
        Assert.AreEqual(expected, host[0].Draw);
        Assert.AreEqual(read.Version, host[0].Version);
        lock (f.Store.Gate)
        {
            var session = f.Store.Find(s.SessionId)!;
            Assert.AreEqual(1, session.PoolRound);
            Assert.AreEqual(1, session.DrawCount);
            Assert.IsNotNull(session.LandingTimer);
        }
    }

    // AC-05-04, CAP-05-BR-02
    [TestMethod]
    public void AC_05_04_TheLastEligibleEntrantWins()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        var ana = f.Enter(s.SessionId, "Ana");
        var ben = f.Enter(s.SessionId, "Ben");
        var cy = f.Enter(s.SessionId, "Cy");

        // Ben (index 1 of Ana, Ben, Cy), then Cy (index 1 of Ana, Cy), then the only one left.
        f.Picks.Next(1, 1, 0);
        f.Draw(s.SessionId);
        f.LandAndUnlock();
        f.Draw(s.SessionId);
        f.LandAndUnlock();
        f.Draw(s.SessionId);

        CollectionAssert.AreEqual(new[] { ben.EntrantId, cy.EntrantId, ana.EntrantId },
            WinsOf(f, s.SessionId).Select(w => w.EntrantId).ToArray());
        CollectionAssert.AreEqual(new[] { 1, 1, 1 }, WinsOf(f, s.SessionId).Select(w => w.PoolRound).ToArray());
        CollectionAssert.AreEqual(new[] { 3, 2, 1 }, f.Picks.Counts.ToArray());
    }

    // AC-05-05, AC-05-27, CAP-05-BR-04, BR-05
    [TestMethod]
    public void AC_05_05_27_EveryoneWonThenANewRound()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        var ana = f.Enter(s.SessionId, "Ana");
        var ben = f.Enter(s.SessionId, "Ben");
        f.Picks.Next(0, 0, 1);

        f.Draw(s.SessionId);
        f.Time.Advance(Reveal);
        Assert.IsFalse(f.DrawView(s.SessionId).EveryoneHasWon, "Ben hasn't won");
        f.Time.Advance(Lockout);
        f.Draw(s.SessionId);
        Assert.IsFalse(f.DrawView(s.SessionId).EveryoneHasWon, "no notice while a reveal plays (BR-05)");
        f.Time.Advance(Reveal);

        // AC-05-05: everyone has won in round 1: the notice.
        Assert.IsTrue(f.DrawView(s.SessionId).EveryoneHasWon);
        f.Time.Advance(Lockout);

        // The next draw starts round 2; both are eligible, and the notice clears.
        f.Draw(s.SessionId);
        Assert.IsFalse(f.DrawView(s.SessionId).EveryoneHasWon);
        f.Time.Advance(Reveal);
        Assert.IsFalse(f.DrawView(s.SessionId).EveryoneHasWon, "only Ben has won in round 2");

        var wins = WinsOf(f, s.SessionId);
        CollectionAssert.AreEqual(new[] { ana.EntrantId, ben.EntrantId, ben.EntrantId }, wins.Select(w => w.EntrantId).ToArray());
        CollectionAssert.AreEqual(new[] { 1, 1, 2 }, wins.Select(w => w.PoolRound).ToArray());
        CollectionAssert.AreEqual(new[] { 2, 1, 2 }, f.Picks.Counts.ToArray());
        CollectionAssert.AreEqual(new object?[] { false, false, true },
            f.Activity.Named("WinnerDrawn").Select(e => e.Properties["startedNewRound"]).ToArray());
        lock (f.Store.Gate)
        {
            Assert.AreEqual(2, f.Store.Find(s.SessionId)!.PoolRound);
        }

        // AC-05-27: a single entrant drawn twice wins both times, the notice after each landing, and
        // the second draw starts round 2.
        var g = new SessionFixture();
        var solo = g.Create();
        g.Shrink(solo.SessionId);
        var sam = g.Enter(solo.SessionId, "Sam");
        g.Picks.Next(0, 0);
        g.Draw(solo.SessionId);
        g.Time.Advance(Reveal);
        Assert.IsTrue(g.DrawView(solo.SessionId).EveryoneHasWon);
        Assert.AreEqual("Sam", g.DrawView(solo.SessionId).ShownWinnerName);
        g.Time.Advance(Lockout);
        g.Draw(solo.SessionId);
        g.Time.Advance(Reveal);
        Assert.IsTrue(g.DrawView(solo.SessionId).EveryoneHasWon);
        Assert.AreEqual("Sam", g.DrawView(solo.SessionId).ShownWinnerName);
        var soloWins = WinsOf(g, solo.SessionId);
        CollectionAssert.AreEqual(new[] { sam.EntrantId, sam.EntrantId }, soloWins.Select(w => w.EntrantId).ToArray());
        CollectionAssert.AreEqual(new[] { 1, 2 }, soloWins.Select(w => w.PoolRound).ToArray());
        CollectionAssert.AreEqual(new object?[] { false, true },
            g.Activity.Named("WinnerDrawn").Select(e => e.Properties["startedNewRound"]).ToArray());
    }

    // AC-05-06, CAP-05-BR-05
    [TestMethod]
    public void AC_05_06_ANewEntrantClearsTheNoticeAndIsPickedNext()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        f.Enter(s.SessionId, "Ana");
        f.Picks.Next(0, 0);
        f.Draw(s.SessionId);
        f.LandAndUnlock();
        Assert.IsTrue(f.DrawView(s.SessionId).EveryoneHasWon, "fixture: the notice shows");
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, host.Add, _ => { });

        var dee = f.Enter(s.SessionId, "Dee");

        Assert.HasCount(1, host);
        Assert.IsFalse(host[0].Draw.EveryoneHasWon, "the entry clears the notice on every host tab");
        Assert.IsTrue(host[0].Draw.CanDraw);

        f.Draw(s.SessionId);

        var win = WinsOf(f, s.SessionId).Last();
        Assert.AreEqual(dee.EntrantId, win.EntrantId);
        Assert.AreEqual(1, win.PoolRound);
        CollectionAssert.AreEqual(new[] { 1, 1 }, f.Picks.Counts.ToArray(), "Dee alone was eligible");
    }

    // AC-05-07, CAP-05-DEC-02, UC-01 8.alt.1
    [TestMethod]
    public void AC_05_07_AKeptDisconnectedEntrantCanWinAndSeesItOnReturn()
    {
        var f = new SessionFixture();
        var s = f.Create(keepDisconnectedEntrants: true);
        f.Shrink(s.SessionId);
        var phone = SessionFixture.NewCredential();
        var sam = f.Enter(s.SessionId, "Sam", phone, "sam-tab");
        f.Service.EntrantCircuitClosed(s.SessionId, sam.EntrantId!, "sam-tab");
        Assert.IsFalse(f.Service.Find(s.SessionId)!.Entrants.Single().IsConnected, "fixture: Sam is disconnected");
        f.Picks.Next(0);

        f.Draw(s.SessionId);
        f.Time.Advance(Reveal);

        Assert.AreEqual(sam.EntrantId, WinsOf(f, s.SessionId).Single().EntrantId);
        var open = f.Service.OpenEntry(s.SessionId, phone);
        Assert.AreEqual(OpenEntryOutcome.Entered, open.Outcome);
        Assert.AreEqual(new EntryState(open.State!.Version, "Holiday Party 2026", "Sam", HasWon: true, Removed: false), open.State);
        var back = f.Service.AttachEntry(s.SessionId, phone, "sam-tab-2", _ => { }, _ => { });
        Assert.AreEqual(AttachEntryOutcome.Entered, back.Outcome);
        Assert.IsTrue(back.State!.HasWon);
    }

    // CAP-03-BR-14, CAP-05-BR-06, big-qr plan A3: no draw while the session is in the enlarged QR view,
    // whatever else allows it; refused before anything is picked, so nothing changes. Shrinking allows it.
    [TestMethod]
    public void DrawIsRefusedWhileEnlarged()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Enter(s.SessionId, "Ana");
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, host.Add, _ => { });

        Assert.AreEqual(new DrawResult(DrawOutcome.QrEnlarged, null), f.Service.Draw(s.SessionId, SessionFixture.BrowserA));
        // Version 1, 2 after Ana's entry; the refused draw adds nothing.
        Assert.AreEqual(2L, f.Service.Find(s.SessionId)!.Version);
        Assert.IsFalse(f.DrawView(s.SessionId).CanDraw);
        Assert.IsEmpty(WinsOf(f, s.SessionId));
        Assert.IsEmpty(host);
        Assert.IsEmpty(f.Picks.Counts);
        Assert.IsEmpty(f.Activity.Named("WinnerDrawn"));

        f.Shrink(s.SessionId);
        Assert.IsTrue(f.DrawView(s.SessionId).CanDraw);
        f.Service.SetQrEnlarged(s.SessionId, SessionFixture.BrowserA, enlarged: true);
        Assert.IsFalse(f.DrawView(s.SessionId).CanDraw, "enlarged again");
        Assert.AreEqual(DrawOutcome.QrEnlarged, f.Service.Draw(s.SessionId, SessionFixture.BrowserA).Outcome);
        Assert.IsEmpty(WinsOf(f, s.SessionId));
    }

    // AC-05-22, CAP-05-BR-01; pre-build review Phase 3, m4: no credential is never the host's.
    [TestMethod]
    public void AC_05_22_OnlyTheHostCanDraw()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        var anaPhone = SessionFixture.NewCredential();
        f.Enter(s.SessionId, "Ana", anaPhone);
        var version = f.Service.Find(s.SessionId)!.Version;

        foreach (var credential in new[] { SessionFixture.BrowserB, anaPhone, "", null })
        {
            Assert.AreEqual(new DrawResult(DrawOutcome.NotHost, null), f.Service.Draw(s.SessionId, credential), credential ?? "null");
        }

        Assert.IsEmpty(WinsOf(f, s.SessionId));
        Assert.AreEqual(version, f.Service.Find(s.SessionId)!.Version);
        Assert.AreEqual(new DrawView(DrawState.Ready, 0, null, null, true, false), f.DrawView(s.SessionId));
        Assert.IsEmpty(f.Picks.Counts);
        Assert.IsEmpty(f.Activity.Named("WinnerDrawn"));
    }

    // CAP-05-BR-10 (pre-build review Phase 3, m3): after a session ends no draw is accepted; an
    // unknown or malformed id is the same.
    [TestMethod]
    public void ADrawOnAnEndedSessionIsRefused()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        f.Enter(s.SessionId, "Ana");
        f.Service.End(s.SessionId, SessionFixture.BrowserA);

        Assert.AreEqual(new DrawResult(DrawOutcome.Ended, null), f.Service.Draw(s.SessionId, SessionFixture.BrowserA));
        Assert.AreEqual(new DrawResult(DrawOutcome.Ended, null), f.Service.Draw("k7Qm2xVt9LpR", SessionFixture.BrowserA));
        Assert.AreEqual(new DrawResult(DrawOutcome.Ended, null), f.Service.Draw("not an id", SessionFixture.BrowserA));
        Assert.AreEqual(new DrawResult(DrawOutcome.Ended, null), f.Service.Draw(null, SessionFixture.BrowserA));
        Assert.IsEmpty(f.Picks.Counts);
        Assert.IsEmpty(f.Activity.Named("WinnerDrawn"));
    }

    // Plan A9 (pre-build review Phase 3, m3): production draws use the cryptographic source, one instance.
    [TestMethod]
    public void AddCoreServicesResolvesTheCryptoDrawRandom()
    {
        using var provider = CoreServices.Build(new Dictionary<string, string?> { ["App:BaseUrl"] = "https://www.picka.name" });

        var random = provider.GetRequiredService<IDrawRandom>();

        Assert.IsInstanceOfType<CryptoDrawRandom>(random);
        Assert.AreSame(random, provider.GetRequiredService<IDrawRandom>());
        Assert.IsNotNull(provider.GetRequiredService<RaffleSessionService>());
    }
}
