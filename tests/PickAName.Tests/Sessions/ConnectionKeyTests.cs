using System.Net;
using PickAName.Core.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>Whose wrong codes these are (data entity WrongCodeCount.connection, CAP-04-BR-16; join-code plan A5).</summary>
[TestClass]
public class ConnectionKeyTests
{
    [TestMethod]
    public void AnIPv4AddressIsItsOwnConnection()
    {
        Assert.AreEqual("203.0.113.7", Key("203.0.113.7"));
        Assert.AreEqual("203.0.113.8", Key("203.0.113.8"));
    }

    [TestMethod]
    public void AMappedIPv4AddressIsTheSameConnection() =>
        Assert.AreEqual("203.0.113.7", Key("::ffff:203.0.113.7"));

    // The first 64 bits: 2001:db8:1:2 here.
    [TestMethod]
    public void AnIPv6ConnectionIsItsFirst64Bits()
    {
        Assert.AreEqual("2001:db8:1:2::/64", Key("2001:db8:1:2:3:4:5:6"));
        Assert.AreEqual("2001:db8:1:2::/64", Key("2001:db8:1:2:ffff:ffff:ffff:ffff"));
        Assert.AreEqual("2001:db8:1:3::/64", Key("2001:db8:1:3:3:4:5:6"));
    }

    [TestMethod]
    public void NoAddressIsOneSharedConnection() => Assert.AreEqual("unknown", ConnectionKey.For(null));

    private static string Key(string address) => ConnectionKey.For(IPAddress.Parse(address));
}
