using PickAName.UI.Components.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>
/// The remainder a host tab cycles for (CAP-05 plan A10, Phase 4): from now to RevealEndsAt on the
/// server's timestamp clock, in whole milliseconds, never negative (AC-05-12).
/// </summary>
[TestClass]
public class RevealRemainingTests
{
    // TimeProvider.System on Linux and FakeTimeProvider both count 10,000,000 ticks a second.
    private const long Frequency = 10_000_000;

    // AC-05-12: a tab opened at the press gets the whole 3 seconds: 30,000,000 ticks = 3,000 ms.
    [TestMethod]
    public void AC_05_12_AtThePressTheWholeRevealRemains() =>
        Assert.AreEqual(3000, RevealRemaining.Milliseconds(now: 0, revealEndsAt: 30_000_000, Frequency));

    // AC-05-12: a tab opened 2.5 s in gets the last 500 ms: (30,000,000 - 25,000,000) / 10,000 = 500.
    [TestMethod]
    public void AC_05_12_MidRevealOnlyTheRemainderRemains() =>
        Assert.AreEqual(500, RevealRemaining.Milliseconds(now: 25_000_000, revealEndsAt: 30_000_000, Frequency));

    // Whole milliseconds, rounded down: 15,000 ticks = 1.5 ms -> 1.
    [TestMethod]
    public void APartMillisecondRoundsDown() =>
        Assert.AreEqual(1, RevealRemaining.Milliseconds(now: 29_985_000, revealEndsAt: 30_000_000, Frequency));

    // AC-05-12: at and after the end, nothing remains; never negative.
    [TestMethod]
    public void AC_05_12_AtOrAfterTheEndNothingRemains()
    {
        Assert.AreEqual(0, RevealRemaining.Milliseconds(now: 30_000_000, revealEndsAt: 30_000_000, Frequency), "At the end");
        Assert.AreEqual(0, RevealRemaining.Milliseconds(now: 30_000_001, revealEndsAt: 30_000_000, Frequency), "One tick after");
        Assert.AreEqual(0, RevealRemaining.Milliseconds(now: 90_000_000, revealEndsAt: 30_000_000, Frequency), "Long after");
    }

    // While Ready the draw view has no end: nothing to cycle.
    [TestMethod]
    public void NoRevealLeavesNothing() =>
        Assert.AreEqual(0, RevealRemaining.Milliseconds(now: 0, revealEndsAt: null, Frequency));

    // AC-05-25: a 6-second reveal (CAP-05-CFG-01 = 6) at a 1,000-tick clock: 6,000 ticks = 6,000 ms.
    [TestMethod]
    public void AC_05_25_ASixSecondRevealRemainsSixSecondsOnAnyClock() =>
        Assert.AreEqual(6000, RevealRemaining.Milliseconds(now: 1_000, revealEndsAt: 7_000, timestampFrequency: 1_000));
}
