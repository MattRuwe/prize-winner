using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PickAName.Core;
using PickAName.Core.Sessions;

namespace PickAName.Tests.TestHelpers;

/// <summary>
/// A session service over a fresh store, a fake clock at a fixed instant and a fake activity recorder.
/// Defaults are the spec's: CAP-03-CFG-01 30 minutes, CFG-02 500 entrants, CFG-03 60 characters;
/// CAP-04-CFG-01 and CFG-02 default to the options' own defaults (2 minutes, 30 characters;
/// pre-build review m2), and so do CAP-05-CFG-01 and CFG-02 (3 seconds, 2 seconds) and CAP-04-CFG-03 and CFG-04 (30 wrong
/// codes, 60 seconds). Join codes are random unless a test passes a source. Draws pick from
/// <see cref="Picks"/>, a scripted source, unless a test passes its own (CAP-05 plan A9).
/// </summary>
public sealed class SessionFixture
{
    /// <summary>Two browsers' credentials (43 base64url characters, as the cookie carries).</summary>
    public const string BrowserA = "browserAbrowserAbrowserAbrowserAbrowserA123";
    public const string BrowserB = "browserBbrowserBbrowserBbrowserBbrowserB123";

    public const string BaseUrl = "https://www.picka.name";

    public SessionFixture(int absenceMinutes = 30, int maxEntrants = 500, int maxNameLength = 60,
        DateTimeOffset? start = null, int? removalDelaySeconds = null, int? maxEntrantNameLength = null,
        int? revealSeconds = null, int? lockoutSeconds = null, IDrawRandom? random = null,
        int? maxWrongCodes = null, int? wrongCodeWindowSeconds = null, Func<string>? joinCodes = null,
        DateOnly? seasonDay = null)
    {
        var defaults = new RaffleSessionOptions();
        RevealSeconds = revealSeconds ?? defaults.RevealDurationSeconds;
        LockoutSeconds = lockoutSeconds ?? defaults.PostLandingLockoutSeconds;
        Time = new FakeTimeProvider(start ?? new DateTimeOffset(2026, 12, 21, 18, 0, 0, TimeSpan.Zero));
        Looks = new LookCalendar(Time, Options.Create(defaults));
        Looks.PinDay(seasonDay ?? OutOfSeason);
        Service = new RaffleSessionService(
            Store,
            Options.Create(new RaffleSessionOptions
            {
                HostAbsenceLimitMinutes = absenceMinutes,
                MaxEntrants = maxEntrants,
                MaxNameLength = maxNameLength,
                EntrantRemovalDelaySeconds = removalDelaySeconds ?? defaults.EntrantRemovalDelaySeconds,
                MaxEntrantNameLength = maxEntrantNameLength ?? defaults.MaxEntrantNameLength,
                MaxWrongCodes = maxWrongCodes ?? defaults.MaxWrongCodes,
                WrongCodeWindowSeconds = wrongCodeWindowSeconds ?? defaults.WrongCodeWindowSeconds,
                RevealDurationSeconds = revealSeconds ?? defaults.RevealDurationSeconds,
                PostLandingLockoutSeconds = lockoutSeconds ?? defaults.PostLandingLockoutSeconds,
            }),
            Options.Create(new AppOptions { BaseUrl = BaseUrl }),
            Time,
            Activity,
            random ?? Picks,
            Looks,
            NullLogger<RaffleSessionService>.Instance,
            joinCodes ?? JoinCodes.NewCode);
    }

    /// <summary>The day seasons go by unless a test names one: no look is in season (more-looks plan B4).</summary>
    public static readonly DateOnly OutOfSeason = new(2026, 3, 15);

    public FakeTimeProvider Time { get; }

    /// <summary>Its day is pinned, so it doesn't follow <see cref="Time"/>.</summary>
    public LookCalendar Looks { get; }

    public RaffleSessionStore Store { get; } = new();

    public FakeActivityRecorder Activity { get; } = new();

    public RaffleSessionService Service { get; }

    /// <summary>The scripted draw source the service uses unless the test passed its own.</summary>
    public ScriptedDrawRandom Picks { get; } = new();

    /// <summary>A draw by the host browser (BrowserA unless given) that must start; returns its draw number.</summary>
    public int Draw(string sessionId, string credential = BrowserA)
    {
        var result = Service.Draw(sessionId, credential);
        Assert.AreEqual(DrawOutcome.Started, result.Outcome, "Fixture draw failed");
        return result.DrawNumber!.Value;
    }

    /// <summary>
    /// Lets the reveal land (CAP-05-CFG-01) and then the post-landing lockout pass (CFG-02), in two
    /// steps: one <c>FakeTimeProvider.Advance</c> doesn't fire a timer that a callback created during it.
    /// </summary>
    public void LandAndUnlock()
    {
        Time.Advance(TimeSpan.FromSeconds(RevealSeconds));
        Time.Advance(TimeSpan.FromSeconds(LockoutSeconds));
    }

    public int RevealSeconds { get; }

    public int LockoutSeconds { get; }

    /// <summary>
    /// The host switches the session to the standard view, which must succeed (CAP-03-UC-05 step 3). A new
    /// session starts enlarged (CAP-03-BR-13), where no draw is allowed (BR-14), so a test that draws calls
    /// this after creating. It is never the fixture's default, so a regression of BR-13 still shows.
    /// </summary>
    public void Shrink(string sessionId, string credential = BrowserA) =>
        Assert.AreEqual(QrViewOutcome.Applied, Service.SetQrEnlarged(sessionId, credential, enlarged: false).Outcome, "Fixture shrink failed");

    /// <summary>The host tabs' view of the draw, from a fresh read.</summary>
    public DrawView DrawView(string sessionId) => Service.Find(sessionId)!.Draw;

    /// <summary>Creates a session that must succeed and returns it.</summary>
    public RaffleSessionSnapshot Create(string credential = BrowserA, string? name = "Holiday Party 2026",
        bool keepDisconnectedEntrants = true, string? replaceSessionId = null, SessionLook look = SessionLook.NameStickers)
    {
        var result = Service.Create(credential, name, keepDisconnectedEntrants, replaceSessionId, look);
        Assert.AreEqual(CreateOutcome.Created, result.Outcome, "Fixture create failed: " + result.ErrorMessage);
        return result.Session!;
    }

    private int _circuits;

    /// <summary>A fresh browser credential (256 random bits, base64url, as CAP-03's cookie carries).</summary>
    public static string NewCredential() =>
        Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>A circuit id no other call in this fixture has used.</summary>
    public string NewCircuitId() => "phone-circuit-" + Interlocked.Increment(ref _circuits);

    /// <summary>
    /// TryEnter as a phone would call it (CAP-04 plan A4): a fresh credential and circuit unless given,
    /// and callbacks that do nothing unless given. Returns whatever the service answered.
    /// </summary>
    public EntryResult TryEnter(string sessionId, string? name, string? credential = null, string? circuitId = null,
        Action<EntryState>? onChanged = null, Action<SessionEnded>? onEnded = null) =>
        Service.TryEnter(sessionId, credential ?? NewCredential(), name, circuitId ?? NewCircuitId(),
            onChanged ?? (_ => { }), onEnded ?? (_ => { }));

    /// <summary>Seeds an entrant that must be created (CAP-04 plan Phase 1 reconcile list).</summary>
    public EntryResult Enter(string sessionId, string name, string? credential = null, string? circuitId = null,
        Action<EntryState>? onChanged = null, Action<SessionEnded>? onEnded = null)
    {
        var result = TryEnter(sessionId, name, credential, circuitId, onChanged, onEnded);
        Assert.AreEqual(EntryOutcome.Entered, result.Outcome, "Fixture entry failed: " + result.ErrorMessage);
        Assert.IsTrue(result.Created, "Fixture entry returned an existing entry");
        return result;
    }

    /// <summary>The entrant circuit index's size, read under the store's lock (pre-build review M2).</summary>
    public int EntrantCircuitCount()
    {
        lock (Store.Gate)
        {
            return Store.EntrantCircuitIndexCount;
        }
    }

    /// <summary>The live session object itself, for tests that check what it holds (CAP-03-BR-06).</summary>
    internal RaffleSession SessionObject(string sessionId)
    {
        lock (Store.Gate)
        {
            return Store.Find(sessionId) ?? throw new InvalidOperationException("No live session " + sessionId);
        }
    }

    /// <summary>An entrant's current disconnect generation (plan A6).</summary>
    public long Generation(string sessionId, string entrantId)
    {
        lock (Store.Gate)
        {
            return Store.Find(sessionId)!.Entrants.Single(e => e.EntrantId == entrantId).DisconnectGeneration;
        }
    }

    /// <summary>How many connections have wrong codes counted (CAP-04-BR-16), read under the store's lock.</summary>
    public int WrongCodeConnections()
    {
        lock (Store.Gate)
        {
            return Store.WrongCodes.Count;
        }
    }

    /// <summary>The store's maps, read under its lock (plan A1; the join codes, join-code plan A1).</summary>
    public (int Sessions, int HostIndex, int CircuitIndex, int JoinCodeIndex) StoreCounts()
    {
        lock (Store.Gate)
        {
            return (Store.Count, Store.HostIndexCount, Store.CircuitIndexCount, Store.JoinCodeIndexCount);
        }
    }
}
