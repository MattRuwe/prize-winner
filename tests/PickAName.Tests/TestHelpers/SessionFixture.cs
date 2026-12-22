using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PickAName.Core;
using PickAName.Core.Sessions;

namespace PickAName.Tests.TestHelpers;

/// <summary>
/// A session service over a fresh store, a fake clock at a fixed instant and a fake activity recorder.
/// Defaults are the spec's: CAP-03-CFG-01 30 minutes, CFG-02 500 entrants, CFG-03 60 characters.
/// </summary>
public sealed class SessionFixture
{
    /// <summary>Two browsers' credentials (43 base64url characters, as the cookie carries).</summary>
    public const string BrowserA = "browserAbrowserAbrowserAbrowserAbrowserA123";
    public const string BrowserB = "browserBbrowserBbrowserBbrowserBbrowserB123";

    public const string BaseUrl = "https://www.picka.name";

    public SessionFixture(int absenceMinutes = 30, int maxEntrants = 500, int maxNameLength = 60,
        DateTimeOffset? start = null)
    {
        Time = new FakeTimeProvider(start ?? new DateTimeOffset(2026, 12, 21, 18, 0, 0, TimeSpan.Zero));
        Service = new RaffleSessionService(
            Store,
            Options.Create(new RaffleSessionOptions
            {
                HostAbsenceLimitMinutes = absenceMinutes,
                MaxEntrants = maxEntrants,
                MaxNameLength = maxNameLength,
            }),
            Options.Create(new AppOptions { BaseUrl = BaseUrl }),
            Time,
            Activity,
            NullLogger<RaffleSessionService>.Instance);
    }

    public FakeTimeProvider Time { get; }

    public RaffleSessionStore Store { get; } = new();

    public FakeActivityRecorder Activity { get; } = new();

    public RaffleSessionService Service { get; }

    /// <summary>Creates a session that must succeed and returns it.</summary>
    public RaffleSessionSnapshot Create(string credential = BrowserA, string? name = "Holiday Party 2026",
        bool keepDisconnectedEntrants = true, string? replaceSessionId = null)
    {
        var result = Service.Create(credential, name, keepDisconnectedEntrants, replaceSessionId);
        Assert.AreEqual(CreateOutcome.Created, result.Outcome, "Fixture create failed: " + result.ErrorMessage);
        return result.Session!;
    }

    /// <summary>The store's three maps, read under its lock (plan A1).</summary>
    public (int Sessions, int HostIndex, int CircuitIndex) StoreCounts()
    {
        lock (Store.Gate)
        {
            return (Store.Count, Store.HostIndexCount, Store.CircuitIndexCount);
        }
    }
}
