using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-04 plan A2, data entity Entrant.deviceEntryKey.</summary>
[TestClass]
public class DeviceEntryKeyTests
{
    // Plan A2, CAP-04-BR-03, PR-SEC-10
    [TestMethod]
    public void KeysDifferPerSessionAndNeverContainTheCredential()
    {
        var credential = SessionFixture.BrowserA;

        var inA = DeviceEntryKey.For("k7Qm2xVt9LpR", credential);
        var inB = DeviceEntryKey.For("Zz9Yy8Xx7Ww6", credential);

        // SHA-256 of "k7Qm2xVt9LpR:<credential>", base64url without padding, worked out with the
        // shell (sha256sum, base64, tr), not with this code.
        Assert.AreEqual("6G8CMHHZBgYzpfflsC9DArvkOxHwUFcD0pgwt-K0cjo", inA);
        Assert.AreEqual(inA, DeviceEntryKey.For("k7Qm2xVt9LpR", credential), "the same device in the same session");
        Assert.AreNotEqual(inA, inB);
        Assert.AreNotEqual(inA, DeviceEntryKey.For("k7Qm2xVt9LpR", SessionFixture.BrowserB));
        foreach (var key in new[] { inA, inB })
        {
            Assert.DoesNotContain(credential, key);
            Assert.AreNotEqual(HostCredential.Hash(credential), key);
        }
    }
}
