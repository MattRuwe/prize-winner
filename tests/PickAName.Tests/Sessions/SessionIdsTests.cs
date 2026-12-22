using System.Text.RegularExpressions;
using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-03-BR-07, plan A6: session ids and the host credential hash.</summary>
[TestClass]
public class SessionIdsTests
{
    // AC-03-20, CAP-03-BR-07
    [TestMethod]
    public void AC_03_20_IdsAreDistinctAndFromTheAlphabet()
    {
        var ids = Enumerable.Range(0, 10_000).Select(_ => SessionIds.NewSessionId()).ToList();

        Assert.HasCount(10_000, ids.Distinct());
        var pattern = new Regex("^[A-Za-z0-9]{12}$");
        foreach (var id in ids)
        {
            Assert.MatchesRegex(pattern, id);
        }

        // All 62 characters turn up in 120,000 draws (about 1,935 each); a smaller alphabet wouldn't.
        Assert.HasCount(62, ids.SelectMany(id => id).Distinct());
    }

    // AC-03-20: two sessions created in a row have different join links.
    [TestMethod]
    public void AC_03_20_TwoSessionsInARowHaveDifferentLinks()
    {
        var f = new SessionFixture();
        var first = f.Create(SessionFixture.BrowserA);
        var second = f.Create(SessionFixture.BrowserB);

        Assert.AreNotEqual(first.JoinLink, second.JoinLink);
    }

    // CAP-03-BR-07
    [TestMethod]
    [DataRow("k7Qm2xVt9LpR", true)]
    [DataRow("k7Qm2xVt9Lp", false)]
    [DataRow("k7Qm2xVt9LpRx", false)]
    [DataRow("k7Qm2x Vt9Lp", false)]
    [DataRow("k7Qm2x/t9LpR", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    public void IsWellFormedAcceptsOnly12AlphabetCharacters(string? id, bool expected)
    {
        Assert.AreEqual(expected, SessionIds.IsWellFormed(id));
    }

    // PR-SEC-10, plan A4: SHA-256 of the credential's UTF-8 bytes.
    [TestMethod]
    public void TheCredentialIsKeptAsItsSha256()
    {
        // SHA-256("abc"), the FIPS 180-2 test vector.
        Assert.AreEqual("BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD", HostCredential.Hash("abc"));
    }
}
