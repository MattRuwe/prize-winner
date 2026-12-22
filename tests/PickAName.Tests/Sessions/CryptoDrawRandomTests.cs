using PickAName.Core.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>Plan A9: the production draw source stays in range.</summary>
[TestClass]
public class CryptoDrawRandomTests
{
    // Plan A9, CAP-05-BR-03: n = 1 always gives 0; n = 7 over 10,000 calls gives only 0 to 6, each of
    // them (a value missing would happen with probability 7 x (6/7)^10,000, effectively never).
    [TestMethod]
    public void ValuesAreInRange()
    {
        var random = new CryptoDrawRandom();

        for (var i = 0; i < 1_000; i++)
        {
            Assert.AreEqual(0, random.NextIndex(1));
        }

        var seen = Enumerable.Range(0, 10_000).Select(_ => random.NextIndex(7)).ToList();
        Assert.IsTrue(seen.All(v => v is >= 0 and <= 6), string.Join(",", seen.Distinct()));
        CollectionAssert.AreEquivalent(Enumerable.Range(0, 7).ToArray(), seen.Distinct().ToArray());
    }

    [TestMethod]
    public void AnEmptyPoolIsAProgrammerError()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CryptoDrawRandom().NextIndex(0));
    }
}
