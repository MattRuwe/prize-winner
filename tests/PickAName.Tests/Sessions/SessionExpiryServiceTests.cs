using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>
/// CAP-03-UC-04, plan A9: the hosted service that runs the sweep every 15 seconds on the injected
/// clock (pre-build review m4, m5).
/// </summary>
[TestClass]
public class SessionExpiryServiceTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    // CAP-03-UC-04, AC-03-16: the timer's sweep ends a session absent for 30 minutes, at most 15
    // seconds late.
    [TestMethod]
    public async Task TheTimerSweepsEvery15Seconds()
    {
        var f = new SessionFixture();
        var s = f.Create();
        using var service = new SessionExpiryService(f.Service, f.Time, NullLogger<SessionExpiryService>.Instance);
        using var sweeps = new SemaphoreSlim(0);
        service.SweepFinished += _ => sweeps.Release();
        await service.StartAsync(CancellationToken.None);
        await service.TimerStarted.WaitAsync(Wait);

        try
        {
            // 29:45 = 119 periods of 15 seconds; the session is not yet due.
            f.Time.Advance(TimeSpan.FromMinutes(29) + TimeSpan.FromSeconds(45));
            Assert.IsTrue(await sweeps.WaitAsync(Wait), "no sweep by 29:45");
            Assert.IsNotNull(f.Service.Find(s.SessionId));

            // The tick at 30:00 ends it.
            f.Time.Advance(TimeSpan.FromSeconds(15));
            Assert.IsTrue(await sweeps.WaitAsync(Wait), "no sweep at 30:00");
            Assert.IsNull(f.Service.Find(s.SessionId));
            Assert.HasCount(1, f.Activity.Named("RaffleSessionExpired"));
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }
    }

    // Pre-build review m4: one failing sweep is logged and the next tick still runs.
    [TestMethod]
    public async Task AFailingSweepIsLoggedAndTheNextTickRunsAnyway()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 21, 18, 0, 0, TimeSpan.Zero));
        var sweep = new FailsOnceSweep();
        var sink = new CapturingLoggerProvider();
        using var factory = LoggerFactory.Create(b => b.AddProvider(sink));
        using var service = new SessionExpiryService(sweep, time, factory.CreateLogger<SessionExpiryService>());
        var outcomes = new List<bool>();
        using var sweeps = new SemaphoreSlim(0);
        service.SweepFinished += ok => { lock (outcomes) { outcomes.Add(ok); } sweeps.Release(); };
        await service.StartAsync(CancellationToken.None);
        await service.TimerStarted.WaitAsync(Wait);

        try
        {
            time.Advance(TimeSpan.FromSeconds(15));
            Assert.IsTrue(await sweeps.WaitAsync(Wait), "no first sweep");
            time.Advance(TimeSpan.FromSeconds(15));
            Assert.IsTrue(await sweeps.WaitAsync(Wait), "no sweep after the failure");
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }

        Assert.AreEqual(2, sweep.Calls);
        lock (outcomes)
        {
            CollectionAssert.AreEqual(new[] { false, true }, outcomes);
        }

        var error = sink.Entries.Single(e => e.Level == LogLevel.Error);
        Assert.AreEqual("The session expiry sweep failed; the next one runs in 00:00:15", error.Message);
        Assert.IsInstanceOfType<InvalidOperationException>(error.Exception);
    }

    private sealed class FailsOnceSweep : ISessionExpirySweep
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public int ExpireAbsentSessions()
        {
            if (Interlocked.Increment(ref _calls) == 1)
            {
                throw new InvalidOperationException("sweep failed");
            }

            return 0;
        }
    }
}
