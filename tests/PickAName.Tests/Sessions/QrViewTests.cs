using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>
/// CAP-03-UC-05: the enlarged QR view and the standard view, the session's state that every host tab
/// renders (CAP-03-BR-13, BR-14; big-qr plan A1 to A3), on a fake clock with scripted picks.
/// </summary>
[TestClass]
public class QrViewTests
{
    private static readonly TimeSpan Reveal = TimeSpan.FromSeconds(3);

    // AC-03-28, CAP-03-BR-13, BR-14, CAP-05-BR-06: a new session is enlarged, Show Winner is off even
    // with an entrant, and a draw requested for it is refused and changes nothing.
    [TestMethod]
    public void AC_03_28_ANewSessionStartsEnlargedAndCannotDraw()
    {
        var f = new SessionFixture();
        var created = f.Create();
        Assert.IsTrue(created.QrEnlarged, "the created snapshot");

        f.Enter(created.SessionId, "Ana");
        var before = f.Service.Find(created.SessionId)!;
        Assert.IsTrue(before.QrEnlarged);
        Assert.IsFalse(before.Draw.CanDraw, "Show Winner is not offered while enlarged");

        var result = f.Service.Draw(created.SessionId, SessionFixture.BrowserA);

        Assert.AreEqual(new DrawResult(DrawOutcome.QrEnlarged, null), result);
        var after = f.Service.Find(created.SessionId)!;
        // Version 1 at creation, 2 after Ana's entry; the refused draw adds nothing.
        Assert.AreEqual(2L, after.Version);
        Assert.AreEqual(new DrawView(DrawState.Ready, 0, null, null, false, false), after.Draw);
        Assert.IsEmpty(DrawServiceTests.WinsOf(f, created.SessionId));
        Assert.IsEmpty(f.Picks.Counts);
        Assert.IsEmpty(f.Activity.Named("WinnerDrawn"));
    }

    // AC-03-31, CAP-03-BR-13: Shrink QR code reaches every host tab as one new snapshot, in the
    // standard view with Show Winner enabled.
    [TestMethod]
    public void AC_03_31_ShrinkPublishesOneNewSnapshotToEveryHostTab()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Enter(s.SessionId, "Ana");
        var tab1 = new List<RaffleSessionSnapshot>();
        var tab2 = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, tab1.Add, _ => { });
        f.Service.Subscribe(s.SessionId, tab2.Add, _ => { });

        var result = f.Service.SetQrEnlarged(s.SessionId, SessionFixture.BrowserA, enlarged: false);

        Assert.AreEqual(new QrViewResult(QrViewOutcome.Applied), result);
        foreach (var tab in new[] { tab1, tab2 })
        {
            Assert.HasCount(1, tab);
            Assert.IsFalse(tab[0].QrEnlarged);
            // Version 1, 2 after Ana's entry, 3 after the shrink.
            Assert.AreEqual(3L, tab[0].Version);
            Assert.IsTrue(tab[0].Draw.CanDraw, "Show Winner in the standard view");
        }
    }

    // AC-03-31, CAP-03-BR-13, UC-05 step 5: Enlarge QR code brings every tab back, any number of times.
    [TestMethod]
    public void AC_03_31_ShrinkThenEnlargeRoundTrips()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var tab1 = new List<RaffleSessionSnapshot>();
        var tab2 = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, tab1.Add, _ => { });
        f.Service.Subscribe(s.SessionId, tab2.Add, _ => { });

        foreach (var enlarged in new[] { false, true, false, true })
        {
            Assert.AreEqual(QrViewOutcome.Applied, f.Service.SetQrEnlarged(s.SessionId, SessionFixture.BrowserA, enlarged).Outcome);
        }

        foreach (var tab in new[] { tab1, tab2 })
        {
            CollectionAssert.AreEqual(new[] { false, true, false, true }, tab.Select(t => t.QrEnlarged).ToArray());
            CollectionAssert.AreEqual(new[] { 2L, 3L, 4L, 5L }, tab.Select(t => t.Version).ToArray());
        }

        Assert.IsTrue(f.Service.Find(s.SessionId)!.QrEnlarged);
    }

    // AC-03-32, UC-05 1.alt.1: a tab that opens, refreshes or reconnects later shows the current view.
    [TestMethod]
    public void AC_03_32_ANewSubscriberGetsTheCurrentView()
    {
        var f = new SessionFixture();
        var s = f.Create();

        f.Shrink(s.SessionId);
        Assert.IsFalse(f.Service.Subscribe(s.SessionId, _ => { }, _ => { }).Snapshot!.QrEnlarged, "standard, on subscribe");
        Assert.IsFalse(f.Service.FindForHost(SessionFixture.BrowserA)!.QrEnlarged, "standard, on open");

        f.Service.SetQrEnlarged(s.SessionId, SessionFixture.BrowserA, enlarged: true);
        Assert.IsTrue(f.Service.Subscribe(s.SessionId, _ => { }, _ => { }).Snapshot!.QrEnlarged, "enlarged, on subscribe");
        Assert.IsTrue(f.Service.FindForHost(SessionFixture.BrowserA)!.QrEnlarged, "enlarged, on open");
    }

    // AC-03-33, UC-05 5.alt.1, CAP-05-BR-07: Enlarge QR code can't be chosen while a reveal plays; once
    // it lands, it can.
    [TestMethod]
    public void AC_03_33_EnlargeIsRefusedDuringAReveal()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        f.Enter(s.SessionId, "Ana");
        f.Picks.Next(0);
        f.Draw(s.SessionId);
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, host.Add, _ => { });
        var version = f.Service.Find(s.SessionId)!.Version;

        var refused = f.Service.SetQrEnlarged(s.SessionId, SessionFixture.BrowserA, enlarged: true);

        Assert.AreEqual(new QrViewResult(QrViewOutcome.RevealInProgress), refused);
        var during = f.Service.Find(s.SessionId)!;
        Assert.IsFalse(during.QrEnlarged);
        Assert.AreEqual(version, during.Version);
        Assert.AreEqual(DrawState.Revealing, during.Draw.State);
        Assert.IsEmpty(host);

        f.Time.Advance(Reveal);

        Assert.AreEqual(QrViewOutcome.Applied, f.Service.SetQrEnlarged(s.SessionId, SessionFixture.BrowserA, enlarged: true).Outcome);
        Assert.IsTrue(f.Service.Find(s.SessionId)!.QrEnlarged);
    }

    // AC-03-33, CAP-03-BR-14: the shown winner stays the session's through Enlarge and Shrink, so the
    // winner overlay, with Ana in it, shows again after shrinking (the host screen hides it while enlarged).
    [TestMethod]
    public void AC_03_33_TheShownWinnerSurvivesEnlargeAndShrink()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Shrink(s.SessionId);
        f.Enter(s.SessionId, "Ana");
        f.Picks.Next(0);
        f.Draw(s.SessionId);
        f.Time.Advance(Reveal);
        Assert.AreEqual("Ana", f.DrawView(s.SessionId).ShownWinnerName, "fixture: Ana's overlay");

        f.Service.SetQrEnlarged(s.SessionId, SessionFixture.BrowserA, enlarged: true);
        var enlarged = f.Service.Find(s.SessionId)!;
        Assert.IsTrue(enlarged.QrEnlarged);
        Assert.AreEqual("Ana", enlarged.Draw.ShownWinnerName);

        f.Shrink(s.SessionId);
        var shrunk = f.Service.Find(s.SessionId)!;
        Assert.IsFalse(shrunk.QrEnlarged);
        Assert.AreEqual("Ana", shrunk.Draw.ShownWinnerName);
        Assert.AreEqual(1, shrunk.WinCount);
    }

    // CAP-03-BR-03: only the creating browser switches the view; another browser, an entrant's phone,
    // an empty credential and none are refused and change nothing.
    [TestMethod]
    public void OnlyTheHostCanSwitch()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var anaPhone = SessionFixture.NewCredential();
        f.Enter(s.SessionId, "Ana", anaPhone);
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, host.Add, _ => { });

        foreach (var credential in new[] { SessionFixture.BrowserB, anaPhone, "", null })
        {
            Assert.AreEqual(new QrViewResult(QrViewOutcome.NotTheHost),
                f.Service.SetQrEnlarged(s.SessionId, credential, enlarged: false), credential ?? "null");
        }

        var read = f.Service.Find(s.SessionId)!;
        Assert.IsTrue(read.QrEnlarged);
        // Version 1, 2 after Ana's entry; nothing since.
        Assert.AreEqual(2L, read.Version);
        Assert.IsEmpty(host);
    }

    // CAP-03-BR-07: an ended, unknown or malformed session refuses a switch.
    [TestMethod]
    public void AnEndedSessionRefusesASwitch()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Service.End(s.SessionId, SessionFixture.BrowserA);

        foreach (var id in new[] { s.SessionId, "k7Qm2xVt9LpR", "not an id", null })
        {
            Assert.AreEqual(new QrViewResult(QrViewOutcome.SessionNotFound),
                f.Service.SetQrEnlarged(id, SessionFixture.BrowserA, enlarged: false), id ?? "null");
        }
    }

    // Big-qr plan A2: asking for the view the session is already in succeeds and changes nothing, so a
    // second tab's late press publishes nothing.
    [TestMethod]
    public void ASwitchToTheCurrentViewChangesNothing()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, host.Add, _ => { });

        Assert.AreEqual(QrViewOutcome.Applied, f.Service.SetQrEnlarged(s.SessionId, SessionFixture.BrowserA, enlarged: true).Outcome);
        Assert.AreEqual(1L, f.Service.Find(s.SessionId)!.Version, "already enlarged");
        Assert.IsEmpty(host);

        f.Shrink(s.SessionId);
        Assert.AreEqual(QrViewOutcome.Applied, f.Service.SetQrEnlarged(s.SessionId, SessionFixture.BrowserA, enlarged: false).Outcome);
        Assert.AreEqual(2L, f.Service.Find(s.SessionId)!.Version, "one shrink, then already standard");
        Assert.HasCount(1, host);
    }

    // AC-03-35, CAP-03-BR-13: entrants' phones hear nothing of a switch, neither the entered view nor a
    // page that only waits for the end.
    [TestMethod]
    public void AC_03_35_ASwitchSendsNothingToEntrants()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var anaHeard = new List<EntryState>();
        var anaEnded = new List<SessionEnded>();
        f.Enter(s.SessionId, "Ana", onChanged: anaHeard.Add, onEnded: anaEnded.Add);
        var waiting = new List<SessionEnded>();
        f.Service.SubscribeEnded(s.SessionId, waiting.Add);

        f.Shrink(s.SessionId);
        f.Service.SetQrEnlarged(s.SessionId, SessionFixture.BrowserA, enlarged: true);

        Assert.IsEmpty(anaHeard);
        Assert.IsEmpty(anaEnded);
        Assert.IsEmpty(waiting);
    }

    // CAP-03-DEC-19, UC-05 Emits: None. A switch records no activity event.
    [TestMethod]
    public void ASwitchEmitsNoActivityEvent()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var before = f.Activity.Events.Count;

        f.Shrink(s.SessionId);
        f.Service.SetQrEnlarged(s.SessionId, SessionFixture.BrowserA, enlarged: true);
        f.Service.SetQrEnlarged(s.SessionId, SessionFixture.BrowserB, enlarged: false);

        Assert.HasCount(before, f.Activity.Events);
    }
}
