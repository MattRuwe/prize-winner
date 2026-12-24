using PickAName.Core.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>Join codes as text (CAP-03-BR-15, BR-16; CAP-04-CALC-02).</summary>
[TestClass]
public class JoinCodesTests
{
    // CAP-04-CALC-02's examples, then the characters its step 1 names and the near misses.
    [TestMethod]
    [DataRow("482913", "482913")]
    [DataRow("482 913", "482913")]
    [DataRow("482-913", "482913")]
    [DataRow(" 482913 ", "482913")]
    [DataRow("004271", "004271")]
    [DataRow("4271", null)]
    [DataRow("48291", null)]
    [DataRow("4829134", null)]
    [DataRow("48291O", null)]
    [DataRow("482\x00A0913", "482913")]           // a non-breaking space
    [DataRow("482\x2013913", "482913")]           // an en dash
    [DataRow("482\x2014913", "482913")]           // an em dash
    [DataRow("\t4 8-2 9\x20111 3\n", "482913")]   // anywhere, a non-breaking hyphen included
    [DataRow("", null)]
    [DataRow("   ", null)]
    [DataRow(" - ", null)]
    [DataRow(null, null)]
    [DataRow("48291\x0663", null)]                // an Arabic-Indic digit 3
    [DataRow("482.913", null)]
    public void AC_04_32_33_34_PreparingACode(string? typed, string? expected) =>
        Assert.AreEqual(expected, JoinCodes.Prepare(typed));

    [TestMethod]
    [DataRow("004271", "004 271")]
    [DataRow("482913", "482 913")]
    public void AC_03_37_CodesShowAsTwoGroupsOfThree(string code, string expected) =>
        Assert.AreEqual(expected, JoinCodes.Display(code));

    // CAP-03-BR-15: exactly 6 digits, leading zeros kept. A tenth of all codes start with 0, so 2,000 codes
    // with none (0.9^2000, about 1 in 10^91) means zeros are lost or never drawn.
    [TestMethod]
    public void AC_03_36_NewCodesAreSixDigits()
    {
        var codes = Enumerable.Range(0, 2000).Select(_ => JoinCodes.NewCode()).ToArray();

        foreach (var code in codes)
        {
            Assert.AreEqual(6, code.Length, code);
            Assert.IsTrue(code.All(c => "0123456789".Contains(c)), code);
        }

        foreach (var first in "0123456789")
        {
            Assert.IsTrue(codes.Any(c => c[0] == first), $"No code starts with {first}.");
        }
    }
}
