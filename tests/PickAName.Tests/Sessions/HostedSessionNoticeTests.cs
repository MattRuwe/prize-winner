using PickAName.UI.Components.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>The returning host's CAP-03-WARN-04 on the home page (plan A10; CAP-03-UC-02 2.alt.1).</summary>
[TestClass]
public class HostedSessionNoticeTests
{
    private const string Stored = "k7Qm2xVt9LpR";

    // AC-03-17, AC-03-18: the session this browser hosted expired or was lost in a restart.
    [TestMethod]
    public void AC_03_17_18_AStoredSessionThatIsNoLongerLiveShowsEndedAndIsForgotten()
    {
        Assert.AreEqual(new HostedSessionDecision(ShowEnded: true, ClearStoredId: true),
            HostedSessionNotice.Decide(Stored, storedSessionIsLive: false, browserHostsALiveSession: false));
    }

    // The session is still live and this browser hosts it: no notice; it stays remembered.
    [TestMethod]
    public void AStoredSessionThisBrowserStillHostsShowsNothing()
    {
        Assert.AreEqual(new HostedSessionDecision(ShowEnded: false, ClearStoredId: false),
            HostedSessionNotice.Decide(Stored, storedSessionIsLive: true, browserHostsALiveSession: true));
    }

    [TestMethod]
    public void NoStoredSessionShowsNothing()
    {
        Assert.AreEqual(new HostedSessionDecision(ShowEnded: false, ClearStoredId: false),
            HostedSessionNotice.Decide(null, storedSessionIsLive: false, browserHostsALiveSession: false));
        Assert.AreEqual(new HostedSessionDecision(ShowEnded: false, ClearStoredId: false),
            HostedSessionNotice.Decide("", storedSessionIsLive: false, browserHostsALiveSession: true));
    }

    // AC-03-12: the browser hosts a newer live session than the one stored, so CAP-03-WARN-03's rules
    // apply and WARN-04 does not show; the stale id is forgotten.
    [TestMethod]
    public void AC_03_12_AStaleStoredSessionWhileHostingAnotherShowsNoEndedNotice()
    {
        Assert.AreEqual(new HostedSessionDecision(ShowEnded: false, ClearStoredId: true),
            HostedSessionNotice.Decide(Stored, storedSessionIsLive: false, browserHostsALiveSession: true));
    }

    // A live session this browser doesn't host (its cookie was cleared) was never this browser's to
    // report: no notice, and the id is forgotten.
    [TestMethod]
    public void ALiveStoredSessionThisBrowserDoesNotHostIsForgottenQuietly()
    {
        Assert.AreEqual(new HostedSessionDecision(ShowEnded: false, ClearStoredId: true),
            HostedSessionNotice.Decide(Stored, storedSessionIsLive: true, browserHostsALiveSession: false));
    }
}
