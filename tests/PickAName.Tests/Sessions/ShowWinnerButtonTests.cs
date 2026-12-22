using PickAName.Core.Sessions;
using PickAName.UI.Components.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>
/// Show Winner's enabled state in a host tab (CAP-05-BR-06, BR-13; plan Phase 4; pre-build review Phase
/// 4, m2): CanDraw from the session, held from the click until a newer snapshot, and let go at once on
/// a refused draw so a lost race never leaves the button dead.
/// </summary>
[TestClass]
public class ShowWinnerButtonTests
{
    // AC-05-01: no entrants (CanDraw false) disables it; one entrant (CanDraw true) enables it.
    [TestMethod]
    public void AC_05_01_TheButtonFollowsCanDraw()
    {
        Assert.IsFalse(ShowWinnerButtonState.Idle.IsEnabled(canDraw: false));
        Assert.IsTrue(ShowWinnerButtonState.Idle.IsEnabled(canDraw: true));
    }

    // AC-05-09, BR-06: disabled from the click until a newer snapshot, even if CanDraw still says yes.
    [TestMethod]
    public void AC_05_09_AStartedDrawHoldsTheButtonUntilANewerSnapshot()
    {
        var pressed = ShowWinnerButtonState.Pressed(versionOnScreen: 5);
        Assert.IsFalse(pressed.IsEnabled(canDraw: true), "From the click");

        var answered = pressed.Answered(DrawOutcome.Started, versionOnScreen: 5);
        Assert.IsFalse(answered.IsEnabled(canDraw: true), "Started, before its snapshot");
        Assert.IsFalse(answered.SnapshotShown(5).IsEnabled(canDraw: true), "The same version again");

        var shown = answered.SnapshotShown(6);
        Assert.AreEqual(ShowWinnerButtonState.Idle, shown);
        Assert.IsFalse(shown.IsEnabled(canDraw: false), "The reveal's snapshot: CanDraw false");
    }

    // AC-05-09: the draw's snapshot already shown before Draw returned lets go at the answer.
    [TestMethod]
    public void AC_05_09_AStartedDrawWhoseSnapshotIsAlreadyShownLetsGo() =>
        Assert.AreEqual(ShowWinnerButtonState.Idle,
            ShowWinnerButtonState.Pressed(versionOnScreen: 5).Answered(DrawOutcome.Started, versionOnScreen: 6));

    // AC-05-10, AC-05-29, BR-06, BR-13: a refused draw leaves the button as CanDraw says.
    [TestMethod]
    [DataRow(DrawOutcome.RevealInProgress, false)]
    [DataRow(DrawOutcome.RevealInProgress, true)]
    [DataRow(DrawOutcome.NoEntrants, false)]
    [DataRow(DrawOutcome.Locked, false)]
    [DataRow(DrawOutcome.Locked, true)]
    [DataRow(DrawOutcome.Ended, false)]
    [DataRow(DrawOutcome.NotHost, true)]
    // CAP-03-BR-14: a stale tab's press while the session is enlarged; CanDraw is false there.
    [DataRow(DrawOutcome.QrEnlarged, false)]
    public void AC_05_10_29_ARefusedDrawLeavesTheButtonAsCanDrawSays(DrawOutcome outcome, bool canDraw)
    {
        var answered = ShowWinnerButtonState.Pressed(versionOnScreen: 5).Answered(outcome, versionOnScreen: 5);

        Assert.AreEqual(ShowWinnerButtonState.Idle, answered);
        Assert.AreEqual(canDraw, answered.IsEnabled(canDraw));
    }

    // A snapshot with nothing pressed changes nothing.
    [TestMethod]
    public void ASnapshotWithNoPressChangesNothing() =>
        Assert.AreEqual(ShowWinnerButtonState.Idle, ShowWinnerButtonState.Idle.SnapshotShown(9));
}
