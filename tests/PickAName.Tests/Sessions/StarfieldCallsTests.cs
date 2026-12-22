using PickAName.Core.Sessions;
using PickAName.UI.Components.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>
/// The host screen's starfield calls (CAP-05 plan A11; pre-build review Phase 4, M3): from what the
/// starfield last applied to what the newest snapshot says, first match wins. Null "applied" is a tab's
/// first render, or a starfield whose state is unknown after a restart or a reconnect (M1). Snapshots
/// older than the one on screen never reach the mapping (SnapshotSequencerTests).
/// </summary>
[TestClass]
public class StarfieldCallsTests
{
    private static StarfieldDrawState Ready(int drawNumber, string? shown = null) => new(DrawState.Ready, drawNumber, shown);

    private static StarfieldDrawState Revealing(int drawNumber) => new(DrawState.Revealing, drawNumber, null);

    private static StarfieldCall StartReveal(int drawNumber) => new(StarfieldCallKind.StartReveal, drawNumber);

    private static StarfieldCall Land(int drawNumber, string name) => new(StarfieldCallKind.Land, drawNumber, name);

    private static StarfieldCall StopReveal(int drawNumber) => new(StarfieldCallKind.StopReveal, drawNumber);

    private static StarfieldCall ClearWinner(int drawNumber) => new(StarfieldCallKind.ClearWinner, drawNumber);

    // AC-05-08, CAP-05-UC-01 steps 4-5: the first press starts the reveal.
    [TestMethod]
    public void AC_05_08_TheFirstDrawStartsTheReveal() =>
        Assert.AreEqual(StartReveal(1), StarfieldCalls.Between(Ready(0), Revealing(1)));

    // AC-05-08, UC-01 step 6: the reveal lands on the winner.
    [TestMethod]
    public void AC_05_08_TheRevealLandsOnTheWinner() =>
        Assert.AreEqual(Land(1, "Ana"), StarfieldCalls.Between(Revealing(1), Ready(1, "Ana")));

    // AC-05-13: a draw after a landing starts a new reveal; the reveal's clear takes the old highlight.
    [TestMethod]
    public void AC_05_13_ADrawAfterALandingStartsANewReveal() =>
        Assert.AreEqual(StartReveal(2), StarfieldCalls.Between(Ready(1, "Ana"), Revealing(2)));

    // AC-05-12, UC-01 4.alt.1: a tab opened mid-reveal plays the remainder.
    [TestMethod]
    public void AC_05_12_AFirstRenderMidRevealStartsTheReveal() =>
        Assert.AreEqual(StartReveal(3), StarfieldCalls.Between(null, Revealing(3)));

    // AC-05-12, UC-01 step 9: a tab opened after the landing shows the winner.
    [TestMethod]
    public void AC_05_12_AFirstRenderAfterALandingLands() =>
        Assert.AreEqual(Land(3, "Ana"), StarfieldCalls.Between(null, Ready(3, "Ana")));

    // AC-05-12: a tab that missed the landing and the next press goes straight to the new reveal.
    [TestMethod]
    public void AC_05_12_ANewerRevealReplacesOneStillPlaying() =>
        Assert.AreEqual(StartReveal(2), StarfieldCalls.Between(Revealing(1), Revealing(2)));

    // M3: a tab that missed snapshots between a reveal and a later landing lands on the later winner.
    [TestMethod]
    public void AC_05_12_ARevealThenALaterLandingLandsOnTheLaterWinner() =>
        Assert.AreEqual(Land(4, "Ben"), StarfieldCalls.Between(Revealing(2), Ready(4, "Ben")));

    // M3: a tab that missed a whole reveal lands on the new winner.
    [TestMethod]
    public void AC_05_13_OneLandingThenAnotherLandsOnTheNewWinner() =>
        Assert.AreEqual(Land(5, "Ben"), StarfieldCalls.Between(Ready(4, "Ana"), Ready(5, "Ben")));

    // AC-05-27: a single entrant wins again; the same name in a new draw lands again.
    [TestMethod]
    public void AC_05_27_TheSameNameWinningANewDrawLandsAgain() =>
        Assert.AreEqual(Land(2, "Ana"), StarfieldCalls.Between(Ready(1, "Ana"), Ready(2, "Ana")));

    // AC-05-18, UC-01 5.exc.2: the revealing winner was removed; the reveal stops without landing.
    [TestMethod]
    public void AC_05_18_RemovingTheRevealingWinnerStopsTheReveal() =>
        Assert.AreEqual(StopReveal(2), StarfieldCalls.Between(Revealing(2), Ready(2)));

    // AC-05-18: the same, seen by a tab that missed snapshots in between.
    [TestMethod]
    public void AC_05_18_ARevealThenALaterDrawWithNoWinnerStops() =>
        Assert.AreEqual(StopReveal(3), StarfieldCalls.Between(Revealing(2), Ready(3)));

    // AC-05-17, UC-03 step 2: the shown winner was removed; the highlight clears.
    [TestMethod]
    public void AC_05_17_RemovingTheShownWinnerClearsTheHighlight() =>
        Assert.AreEqual(ClearWinner(2), StarfieldCalls.Between(Ready(2, "Sam"), Ready(2)));

    // AC-05-28, UC-03 2.alt.1: an earlier winner's removal changes a newer version, not the draw state.
    [TestMethod]
    public void AC_05_28_RemovingAnEarlierWinnerCallsNothing() =>
        Assert.IsNull(StarfieldCalls.Between(Ready(2, "Ben"), Ready(2, "Ben")));

    // AC-05-21, plan A11: a join (a newer version, the same draw state) calls nothing, in every state.
    [TestMethod]
    public void AC_05_21_ANewerVersionWithTheSameDrawStateCallsNothing()
    {
        Assert.IsNull(StarfieldCalls.Between(Ready(0), Ready(0)), "Before any draw");
        Assert.IsNull(StarfieldCalls.Between(Revealing(1), Revealing(1)), "During a reveal");
        Assert.IsNull(StarfieldCalls.Between(Ready(1, "Ana"), Ready(1, "Ana")), "After a landing");
        Assert.IsNull(StarfieldCalls.Between(Ready(2), Ready(2)), "After a removed winner");
    }

    // Plan A11: a fresh session's first render has nothing to call.
    [TestMethod]
    public void AFirstRenderBeforeAnyDrawCallsNothing() =>
        Assert.IsNull(StarfieldCalls.Between(null, Ready(0)));

    // M1, CAP-05-BR-11: after a reconnect the starfield may still show a winner removed meanwhile, or a
    // reveal stopped meanwhile; with no winner to show, it is told to stop. A fresh starfield ignores it.
    [TestMethod]
    public void AC_05_17_18_AFirstRenderAfterADrawWithNoWinnerStops() =>
        Assert.AreEqual(StopReveal(2), StarfieldCalls.Between(null, Ready(2)));

    // AC-05-13: a draw after a removed winner starts a new reveal.
    [TestMethod]
    public void AC_05_13_ADrawAfterARemovedWinnerStartsANewReveal() =>
        Assert.AreEqual(StartReveal(3), StarfieldCalls.Between(Ready(2), Revealing(3)));

    // The snapshot's draw view maps to the starfield's state field for field.
    [TestMethod]
    public void TheStarfieldStateComesFromTheDrawView() =>
        Assert.AreEqual(new StarfieldDrawState(DrawState.Ready, 7, "Sam Lee"),
            StarfieldDrawState.From(new DrawView(DrawState.Ready, 7, null, "Sam Lee", CanDraw: false, EveryoneHasWon: true)));
}
