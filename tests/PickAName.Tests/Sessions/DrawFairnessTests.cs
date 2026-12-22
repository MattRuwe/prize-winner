using PickAName.Core.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>AC-05-03, CAP-05-BR-03: the real source over the pure pool (pre-build review Phase 3, m6).</summary>
[TestClass]
public class DrawFairnessTests
{
    // AC-05-03 (plan Spec corrections): 30,000 first draws of a round over Ana, Ben and Cy; each is
    // picked between 9,500 and 10,500 times, about 6.1 standard deviations (sqrt(30,000 x 1/3 x 2/3)
    // = 81.6) either side of 10,000.
    [TestMethod]
    public void AC_05_03_EachOfThreeIsPickedAboutAThird()
    {
        var random = new CryptoDrawRandom();
        var counts = new Dictionary<string, int> { ["Ana"] = 0, ["Ben"] = 0, ["Cy"] = 0 };

        for (var i = 0; i < 30_000; i++)
        {
            counts[DrawPool.Choose(["Ana", "Ben", "Cy"], [], 1, random)!.EntrantId]++;
        }

        Assert.AreEqual(30_000, counts.Values.Sum());
        foreach (var (name, count) in counts)
        {
            Assert.IsInRange(9_500, 10_500, count, name);
        }
    }
}
