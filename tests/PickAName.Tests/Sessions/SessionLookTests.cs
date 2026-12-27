using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-07: the look a session is created with, and what it leaves alone (session-looks plan A1, A3).</summary>
[TestClass]
public class SessionLookTests
{
    // AC-07-09, CAP-07-BR-01, CAP-07-UC-01 4.exc.1. 4 and -1 are the values just outside the four looks.
    [TestMethod]
    [DataRow(4)]
    [DataRow(-1)]
    [DataRow(null)]
    public void AC_07_09_UnknownOrMissingLookBecomesNameStickers(int? requested)
    {
        var f = new SessionFixture();

        var result = requested is { } value
            ? f.Service.Create(SessionFixture.BrowserA, "Holiday Party 2026", look: (SessionLook)value)
            : f.Service.Create(SessionFixture.BrowserA, "Holiday Party 2026");

        Assert.AreEqual(CreateOutcome.Created, result.Outcome);
        Assert.AreEqual(SessionLook.NameStickers, result.Session!.Look);
        Assert.AreEqual(SessionLook.NameStickers, f.Service.Find(result.Session.SessionId)!.Look);
        Assert.AreEqual(SessionLook.NameStickers, f.Service.LookOf(result.Session.SessionId));
    }

    // AC-07-03, AC-07-04, CAP-07-BR-03, BR-04
    [TestMethod]
    [DataRow(SessionLook.NameStickers)]
    [DataRow(SessionLook.GameShow)]
    [DataRow(SessionLook.PrizeBalls)]
    [DataRow(SessionLook.Classic)]
    public void AC_07_03_SessionKeepsThePickedLook(SessionLook look)
    {
        var f = new SessionFixture();
        var heard = new List<RaffleSessionSnapshot>();

        var id = f.Create(look: look).SessionId;

        // A tab opened now, in the enlarged QR view.
        var opened = f.Service.Subscribe(id, heard.Add, _ => { }).Snapshot!;
        Assert.IsTrue(opened.QrEnlarged);
        Assert.AreEqual(look, opened.Look);
        Assert.AreEqual(look, f.Service.LookOf(id));

        // The same look through the switch to the standard view, an entry, a draw and its landing.
        f.Shrink(id);
        f.Enter(id, "Ana");
        f.Picks.Next(0);
        f.Draw(id);
        f.LandAndUnlock();

        // Shrunk, entered, pressed, landed, unlocked.
        CollectionAssert.AreEqual(new[] { look, look, look, look, look }, heard.Select(s => s.Look).ToArray());
        Assert.IsFalse(heard[^1].QrEnlarged);
        Assert.AreEqual(look, f.Service.FindForHost(SessionFixture.BrowserA)!.Look);
        Assert.AreEqual(look, f.Service.LookOf(id));
    }

    // AC-07-10, CAP-07-BR-05: the same people, wins and expected values for every look. The reveal lasts
    // CAP-05-CFG-01 (3 seconds) and the button is held CFG-02 (2 seconds) more.
    [TestMethod]
    [DataRow(SessionLook.NameStickers)]
    [DataRow(SessionLook.GameShow)]
    [DataRow(SessionLook.PrizeBalls)]
    [DataRow(SessionLook.Classic)]
    public void AC_07_10_LookChangesNoEligibilityOrRevealLength(SessionLook look)
    {
        var f = new SessionFixture();
        var id = f.Create(look: look).SessionId;
        f.Shrink(id);
        f.Enter(id, "Ana");
        f.Enter(id, "Ben");
        f.Enter(id, "Cy");

        // All three are eligible; Ben wins.
        f.Picks.Next(1);
        f.Draw(id);
        f.LandAndUnlock();
        Assert.AreEqual(new DrawView(DrawState.Ready, 1, null, "Ben", CanDraw: true, EveryoneHasWon: false), f.DrawView(id));

        // Ben is out of this round, which leaves Ana and Cy; the second of them is Cy.
        var pressedAt = f.Time.GetTimestamp();
        f.Picks.Next(1);
        f.Draw(id);
        CollectionAssert.AreEqual(new[] { 3, 2 }, f.Picks.Counts.ToArray());

        f.Time.Advance(TimeSpan.FromMilliseconds(2_999));
        Assert.AreEqual(
            new DrawView(DrawState.Revealing, 2, pressedAt + (3 * f.Time.TimestampFrequency), null, CanDraw: false, EveryoneHasWon: false),
            f.DrawView(id));

        f.Time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.AreEqual(new DrawView(DrawState.Ready, 2, null, "Cy", CanDraw: false, EveryoneHasWon: false), f.DrawView(id));

        f.Time.Advance(TimeSpan.FromMilliseconds(1_999));
        Assert.IsFalse(f.DrawView(id).CanDraw);

        f.Time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.AreEqual(new DrawView(DrawState.Ready, 2, null, "Cy", CanDraw: true, EveryoneHasWon: false), f.DrawView(id));
    }

    // AC-07-06, CAP-07-BR-03
    [TestMethod]
    public void LookOf_UnknownOrEndedSession_IsNull()
    {
        var f = new SessionFixture();
        var id = f.Create(look: SessionLook.GameShow).SessionId;
        Assert.AreEqual(SessionLook.GameShow, f.Service.LookOf(id));

        Assert.IsNull(f.Service.LookOf("k7Qm2xVt9LpR"), "well formed, never created");
        Assert.IsNull(f.Service.LookOf("nope"), "malformed");
        Assert.IsNull(f.Service.LookOf(""));
        Assert.IsNull(f.Service.LookOf(null));

        f.Service.End(id, SessionFixture.BrowserA);
        Assert.IsNull(f.Service.LookOf(id), "ended");
    }
}
