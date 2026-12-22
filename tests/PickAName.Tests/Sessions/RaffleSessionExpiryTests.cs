using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>
/// CAP-03-BR-05, CAP-03-UC-04: a session ends after CAP-03-CFG-01 (30 minutes) with no host tab
/// connected. The sweep is called directly on a fake clock (pre-build review m5); the timer that calls
/// it is in <see cref="SessionExpiryServiceTests"/>.
/// </summary>
[TestClass]
public class RaffleSessionExpiryTests
{
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    // AC-03-15, CAP-03-BR-05
    [TestMethod]
    public void AC_03_15_ReconnectingAt29MinutesResetsTheTimer()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Service.HostAttached(s.SessionId, "tab-1");
        f.Service.HostDisconnected("tab-1");

        f.Time.Advance(29 * Minute);
        Assert.AreEqual(0, f.Service.ExpireAbsentSessions());
        f.Service.HostConnected("tab-1");
        f.Service.HostDisconnected("tab-1");

        // 29 + 29 = 58 minutes after the first drop, 29 after the second: still live.
        f.Time.Advance(29 * Minute);
        Assert.AreEqual(0, f.Service.ExpireAbsentSessions());
        Assert.IsNotNull(f.Service.Find(s.SessionId));

        // 30 minutes after the second drop it ends: the timer restarted at the reconnect.
        f.Time.Advance(Minute);
        Assert.AreEqual(1, f.Service.ExpireAbsentSessions());
        Assert.IsNull(f.Service.Find(s.SessionId));
    }

    // AC-03-16, CAP-03-UC-04, AC-03-24
    [TestMethod]
    public void AC_03_16_ThirtyMinutesAbsentEndsIt()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Service.TryAddEntrant(s.SessionId, "Ana");
        f.Service.HostAttached(s.SessionId, "tab-1");
        var ended = new List<SessionEnded>();
        f.Service.SubscribeEnded(s.SessionId, ended.Add);
        f.Service.HostDisconnected("tab-1");

        f.Time.Advance(29 * Minute + 59 * Second);
        Assert.AreEqual(0, f.Service.ExpireAbsentSessions());
        Assert.IsNotNull(f.Service.Find(s.SessionId), "live at 29:59");

        f.Time.Advance(Second);
        Assert.AreEqual(1, f.Service.ExpireAbsentSessions());

        Assert.IsNull(f.Service.Find(s.SessionId), "ended at 30:00");
        Assert.HasCount(1, ended);
        // Version 1 at creation, 2 after Ana; the end is 3.
        Assert.AreEqual(new SessionEnded(s.SessionId, EndReason.Expired, 3), ended[0]);
        var expired = f.Activity.Named("RaffleSessionExpired");
        Assert.HasCount(1, expired);
        Assert.AreEqual(s.SessionId, expired[0].Properties["sessionId"]);
        Assert.AreEqual(1, expired[0].Properties["entrantCount"]);
        Assert.IsEmpty(f.Activity.Named("RaffleSessionEnded"));

        // A later sweep finds nothing more.
        f.Time.Advance(15 * Second);
        Assert.AreEqual(0, f.Service.ExpireAbsentSessions());
        Assert.HasCount(1, f.Activity.Named("RaffleSessionExpired"));
    }

    // CAP-03-BR-05: any one connected host tab keeps it live.
    [TestMethod]
    public void OneTabStillConnectedKeepsItLive()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Service.HostAttached(s.SessionId, "projector");
        f.Service.HostAttached(s.SessionId, "laptop");
        f.Service.HostDisconnected("laptop");

        f.Time.Advance(31 * Minute);
        Assert.AreEqual(0, f.Service.ExpireAbsentSessions());
        Assert.IsNotNull(f.Service.Find(s.SessionId));

        // Once the last one drops, the 30 minutes start then.
        f.Service.HostDisconnected("projector");
        f.Time.Advance(29 * Minute + 59 * Second);
        Assert.AreEqual(0, f.Service.ExpireAbsentSessions());
        f.Time.Advance(Second);
        Assert.AreEqual(1, f.Service.ExpireAbsentSessions());
    }

    // CAP-03-BR-05, plan A8: a tab on the home page doesn't hold the session open.
    [TestMethod]
    public void ATabThatLeftTheHostScreenNoLongerHoldsItOpen()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Service.HostAttached(s.SessionId, "tab-1");
        f.Time.Advance(10 * Minute);

        // The tab goes home; its connection stays up.
        f.Service.HostDetached(s.SessionId, "tab-1");

        f.Time.Advance(29 * Minute + 59 * Second);
        Assert.AreEqual(0, f.Service.ExpireAbsentSessions());
        f.Time.Advance(Second);
        Assert.AreEqual(1, f.Service.ExpireAbsentSessions());
        Assert.AreEqual((0, 0, 0), f.StoreCounts());
    }

    // Plan A8
    [TestMethod]
    public void AClosedCircuitIsDroppedAndAReconnectAfterDetachDoesNotReattach()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Service.HostAttached(s.SessionId, "tab-1");
        f.Service.HostAttached(s.SessionId, "tab-2");
        Assert.AreEqual((1, 1, 2), f.StoreCounts());

        f.Service.HostCircuitClosed("tab-1");
        Assert.AreEqual((1, 1, 1), f.StoreCounts());
        f.Service.HostConnected("tab-1"); // a closed circuit can't come back

        f.Service.HostDetached(s.SessionId, "tab-2");
        Assert.AreEqual((1, 1, 0), f.StoreCounts());
        f.Service.HostConnected("tab-2"); // still connected, but no longer on the host screen

        f.Time.Advance(30 * Minute);
        Assert.AreEqual(1, f.Service.ExpireAbsentSessions(), "neither tab held it open");
    }

    // A circuit shows one host screen at a time.
    [TestMethod]
    public void AttachingToAnotherSessionLeavesTheFirst()
    {
        var f = new SessionFixture();
        var first = f.Create();
        var other = f.Create(SessionFixture.BrowserB);
        f.Service.HostAttached(first.SessionId, "tab-1");

        f.Service.HostAttached(other.SessionId, "tab-1");

        f.Time.Advance(30 * Minute);
        Assert.AreEqual(1, f.Service.ExpireAbsentSessions());
        Assert.IsNull(f.Service.Find(first.SessionId));
        Assert.IsNotNull(f.Service.Find(other.SessionId));
    }

    // Data entity RaffleSession.hostAbsentSince: set at creation (plan A8).
    [TestMethod]
    public void ANewSessionStartsAbsent()
    {
        var f = new SessionFixture();
        var s = f.Create();

        f.Time.Advance(29 * Minute + 59 * Second);
        Assert.AreEqual(0, f.Service.ExpireAbsentSessions());
        f.Time.Advance(Second);
        Assert.AreEqual(1, f.Service.ExpireAbsentSessions());
        Assert.IsNull(f.Service.Find(s.SessionId));
    }

    // CAP-03-CFG-01: 5 to 720 minutes.
    [TestMethod]
    [DataRow(5)]
    [DataRow(720)]
    public void TheLimitFollowsConfiguration(int minutes)
    {
        var f = new SessionFixture(absenceMinutes: minutes);
        var s = f.Create();

        f.Time.Advance(TimeSpan.FromMinutes(minutes) - Second);
        Assert.AreEqual(0, f.Service.ExpireAbsentSessions());
        f.Time.Advance(Second);
        Assert.AreEqual(1, f.Service.ExpireAbsentSessions());
        Assert.IsNull(f.Service.Find(s.SessionId));
    }

    // CAP-03-BR-05, PR-TEST-04: America/Chicago falls back at 02:00 CDT on 2026-11-01 (07:00 UTC).
    [TestMethod]
    public void AcrossTheFallBackHourTheLimitIsStill30Minutes()
    {
        var chicago = TimeZoneInfo.FindSystemTimeZoneById("America/Chicago");
        // 06:45 UTC is 01:45 CDT; 30 minutes later is 07:15 UTC, 01:15 CST: the local clock reads 30
        // minutes earlier than at the start.
        var f = new SessionFixture(start: new DateTimeOffset(2026, 11, 1, 6, 45, 0, TimeSpan.Zero));
        f.Time.SetLocalTimeZone(chicago);
        var s = f.Create();
        f.Service.HostAttached(s.SessionId, "tab-1");
        f.Service.HostDisconnected("tab-1");

        f.Time.Advance(29 * Minute + 59 * Second);
        Assert.AreEqual(0, f.Service.ExpireAbsentSessions());
        f.Time.Advance(Second);

        Assert.AreEqual(new DateTime(2026, 11, 1, 1, 15, 0), f.Time.GetLocalNow().DateTime, "fixture: the clock fell back");
        Assert.AreEqual(1, f.Service.ExpireAbsentSessions());
        Assert.IsNull(f.Service.Find(s.SessionId));
    }

    // CAP-03-UC-04 via the test endpoint (pre-build review m2).
    [TestMethod]
    public void ExpireNowEndsItAsExpired()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Service.HostAttached(s.SessionId, "tab-1");
        var ended = new List<SessionEnded>();
        f.Service.SubscribeEnded(s.SessionId, ended.Add);

        Assert.IsTrue(f.Service.ExpireNow(s.SessionId));

        Assert.AreEqual(new SessionEnded(s.SessionId, EndReason.Expired, 2), ended.Single());
        Assert.HasCount(1, f.Activity.Named("RaffleSessionExpired"));
        Assert.AreEqual((0, 0, 0), f.StoreCounts());

        Assert.IsFalse(f.Service.ExpireNow(s.SessionId));
        Assert.IsFalse(f.Service.ExpireNow("k7Qm2xVt9LpR"));
        Assert.HasCount(1, f.Activity.Named("RaffleSessionExpired"));
    }
}
