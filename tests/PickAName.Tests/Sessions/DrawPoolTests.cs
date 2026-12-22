using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-05-CALC-01 and CALC-02 over the pure pool (plan A9), with scripted picks.</summary>
[TestClass]
public class DrawPoolTests
{
    private static PoolWin Won(string entrant, int round) => new(entrant, round);

    // CAP-05-CALC-01, its worked example: Ana, Ben and Cy; Ben, Cy, then Ana as the only eligible;
    // Dee enters and wins; draw 5 starts round 2 with four eligible.
    [TestMethod]
    public void CALC_01_TheWorkedExample()
    {
        var random = new ScriptedDrawRandom().Next(1, 1, 0, 0, 2);
        string[] three = ["Ana", "Ben", "Cy"];
        string[] four = ["Ana", "Ben", "Cy", "Dee"];
        var wins = new List<PoolWin>();

        // Draw 1: {Ana, Ben, Cy}, each 1/3; index 1 is Ben.
        var d1 = DrawPool.Choose(three, wins, 1, random);
        Assert.AreEqual(new DrawChoice("Ben", 1, false, 3), d1);
        wins.Add(Won("Ben", 1));

        // Draw 2: {Ana, Cy}, each 1/2; index 1 is Cy.
        Assert.AreEqual(new DrawChoice("Cy", 1, false, 2), DrawPool.Choose(three, wins, 1, random));
        wins.Add(Won("Cy", 1));

        // Draw 3: {Ana}, Ana with certainty; CAP-05-WARN-01 shows.
        Assert.AreEqual(new DrawChoice("Ana", 1, false, 1), DrawPool.Choose(three, wins, 1, random));
        wins.Add(Won("Ana", 1));
        Assert.IsTrue(DrawPool.EveryoneHasWon(three, wins, 1));

        // Dee enters: the notice clears. Draw 4: {Dee}; the notice shows again.
        Assert.IsFalse(DrawPool.EveryoneHasWon(four, wins, 1));
        Assert.AreEqual(new DrawChoice("Dee", 1, false, 1), DrawPool.Choose(four, wins, 1, random));
        wins.Add(Won("Dee", 1));
        Assert.IsTrue(DrawPool.EveryoneHasWon(four, wins, 1));

        // Draw 5: round 2 starts; {Ana, Ben, Cy, Dee}, each 1/4; index 2 is Cy.
        Assert.AreEqual(new DrawChoice("Cy", 2, true, 4), DrawPool.Choose(four, wins, 1, random));

        CollectionAssert.AreEqual(new[] { 3, 2, 1, 1, 4 }, random.Counts.ToArray());
    }

    // CAP-05-CALC-01, the worked example's last line: a single entrant wins every draw, a new round each time.
    [TestMethod]
    public void CALC_01_ASingleEntrantWinsEveryDraw()
    {
        var random = new ScriptedDrawRandom().Next(0, 0, 0);
        string[] sam = ["Sam"];
        var wins = new List<PoolWin>();

        Assert.AreEqual(new DrawChoice("Sam", 1, false, 1), DrawPool.Choose(sam, wins, 1, random));
        wins.Add(Won("Sam", 1));
        Assert.IsTrue(DrawPool.EveryoneHasWon(sam, wins, 1));
        Assert.AreEqual(new DrawChoice("Sam", 2, true, 1), DrawPool.Choose(sam, wins, 1, random));
        wins.Add(Won("Sam", 2));
        Assert.IsTrue(DrawPool.EveryoneHasWon(sam, wins, 2));
        Assert.AreEqual(new DrawChoice("Sam", 3, true, 1), DrawPool.Choose(sam, wins, 2, random));
    }

    // CAP-05-CALC-01 step 2: no entrants, no draw, and the source isn't asked.
    [TestMethod]
    public void CALC_01_NoEntrantsMeansNoDraw()
    {
        var random = new ScriptedDrawRandom();

        Assert.IsNull(DrawPool.Choose([], [], 1, random));
        Assert.IsEmpty(random.Counts);
    }

    // CAP-05-CALC-01 step 3: a win in an earlier round doesn't keep anyone out of this one.
    [TestMethod]
    public void CALC_01_AnEarlierRoundsWinDoesNotCount()
    {
        var random = new ScriptedDrawRandom().Next(0);

        var choice = DrawPool.Choose(["Ana", "Ben"], [Won("Ana", 1), Won("Ben", 1), Won("Ana", 2)], 2, random);

        Assert.AreEqual(new DrawChoice("Ben", 2, false, 1), choice);
    }

    // CAP-05-CALC-02, its worked example.
    [TestMethod]
    public void CALC_02_TheWorkedExample()
    {
        // Round 1, Ana (won) and Ben (won): true.
        Assert.IsTrue(DrawPool.EveryoneHasWon(["Ana", "Ben"], [Won("Ana", 1), Won("Ben", 1)], 1));

        // Ben is removed after a disconnect, with his win: still true (Ana has won).
        Assert.IsTrue(DrawPool.EveryoneHasWon(["Ana"], [Won("Ana", 1)], 1));

        // Cy enters: false.
        Assert.IsFalse(DrawPool.EveryoneHasWon(["Ana", "Cy"], [Won("Ana", 1)], 1));

        // No entrants: false.
        Assert.IsFalse(DrawPool.EveryoneHasWon([], [], 1));

        // Only the current round counts.
        Assert.IsFalse(DrawPool.EveryoneHasWon(["Ana"], [Won("Ana", 1)], 2));
    }

    // CAP-05-BR-03: indices 0 to n - 1 map to n different eligible entrants, in join order.
    [TestMethod]
    [DataRow(1)]
    [DataRow(3)]
    [DataRow(500)]
    public void EachIndexPicksADistinctEligibleEntrant(int n)
    {
        var entrants = Enumerable.Range(0, n).Select(i => "e" + i).ToArray();
        var random = new ScriptedDrawRandom().Next(Enumerable.Range(0, n).ToArray());

        var picked = Enumerable.Range(0, n).Select(_ => DrawPool.Choose(entrants, [], 1, random)!.EntrantId).ToArray();

        CollectionAssert.AreEqual(entrants, picked);
    }

    // CAP-05-BR-02: with e1 won, indices 0 and 1 are e0 and e2.
    [TestMethod]
    public void IndicesSkipEntrantsWhoWonThisRound()
    {
        var random = new ScriptedDrawRandom().Next(0, 1);

        Assert.AreEqual("e0", DrawPool.Choose(["e0", "e1", "e2"], [Won("e1", 1)], 1, random)!.EntrantId);
        Assert.AreEqual("e2", DrawPool.Choose(["e0", "e1", "e2"], [Won("e1", 1)], 1, random)!.EntrantId);
        CollectionAssert.AreEqual(new[] { 2, 2 }, random.Counts.ToArray());
    }
}
