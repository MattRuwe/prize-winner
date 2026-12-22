using PickAName.Core.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-04 plan A15: how CAP-04-WARN-05 names CAP-04-CFG-01.</summary>
[TestClass]
public class RemovalDelayTextTests
{
    // Plan A15, CAP-04-WARN-05, CAP-04-CFG-01 [30 s, 30 min]
    [TestMethod]
    [DataRow(30, "30 seconds")]
    [DataRow(60, "1 minute")]
    [DataRow(90, "90 seconds")]
    [DataRow(120, "2 minutes")]
    [DataRow(1800, "30 minutes")]
    public void WholeMinutesAreMinutesAndTheRestSeconds(int seconds, string expected)
    {
        Assert.AreEqual(expected, RemovalDelayText.Format(seconds));
    }
}
