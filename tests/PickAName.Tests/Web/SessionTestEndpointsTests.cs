using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Web;

/// <summary>
/// The Development test endpoints the E2E suite drives (PR-TEST-11, PR-TEST-14; pre-build review m2),
/// and the startup validation of the configuration the engine needs (plan A6, A15).
/// </summary>
[TestClass]
public class SessionTestEndpointsTests
{
    private static WebApplicationFactory<Program> _app = null!;

    [ClassInitialize]
    public static void StartApp(TestContext _) => _app = TestWebApp.Create();

    [ClassCleanup]
    public static void StopApp() => _app.Dispose();

    [TestMethod]
    public async Task EntrantsExpireCountAndResetDriveTheStore()
    {
        var client = _app.CreateClient();
        var sessions = _app.Services.GetRequiredService<RaffleSessionService>();
        Assert.IsTrue((await client.PostAsync("/api/test/reset-sessions", null)).IsSuccessStatusCode);
        Assert.AreEqual(0, await client.GetFromJsonAsync<int>("/api/test/sessions/count"));

        var s = sessions.Create(SessionFixture.BrowserA, "Holiday Party 2026").Session!;
        Assert.AreEqual(TestWebApp.BaseUrl + "/join/" + s.SessionId, s.JoinLink);
        Assert.AreEqual(1, await client.GetFromJsonAsync<int>("/api/test/sessions/count"));

        var added = await client.PostAsJsonAsync($"/api/test/sessions/{s.SessionId}/entrants", new { name = "Ana" });
        Assert.AreEqual(HttpStatusCode.OK, added.StatusCode);
        CollectionAssert.AreEqual(new[] { "Ana" }, sessions.Find(s.SessionId)!.EntrantNames.ToArray());

        var expired = await client.PostAsync($"/api/test/sessions/{s.SessionId}/expire", null);
        Assert.AreEqual(HttpStatusCode.OK, expired.StatusCode);
        Assert.IsNull(sessions.Find(s.SessionId));
        Assert.AreEqual(0, await client.GetFromJsonAsync<int>("/api/test/sessions/count"));

        Assert.AreEqual(HttpStatusCode.NotFound, (await client.PostAsync($"/api/test/sessions/{s.SessionId}/expire", null)).StatusCode);
        // TryEnter answered Ended: still 404 (pre-build review m3).
        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.PostAsJsonAsync($"/api/test/sessions/{s.SessionId}/entrants", new { name = "Ben" })).StatusCode);

        sessions.Create(SessionFixture.BrowserB, null);
        Assert.IsTrue((await client.PostAsync("/api/test/reset-sessions", null)).IsSuccessStatusCode);
        Assert.AreEqual(0, await client.GetFromJsonAsync<int>("/api/test/sessions/count"));
    }

    // AC-03-01, AC-03-05 (pre-build review Phase 3, M3): the E2E suite reads a session's fixed setting
    // here, whether a host tab holds it open (CAP-03-BR-05, M2) and which view it is in (CAP-03-BR-13,
    // for AC-03-34; big-qr plan Phase 1), and never its name.
    [TestMethod]
    public async Task ASessionsKeepSettingIsReadableAndItsNameIsNot()
    {
        var client = _app.CreateClient();
        var sessions = _app.Services.GetRequiredService<RaffleSessionService>();
        sessions.ResetAll();
        var kept = sessions.Create(SessionFixture.BrowserA, "Holiday Party 2026").Session!;
        var dropped = sessions.Create(SessionFixture.BrowserB, "Team Lunch", keepDisconnectedEntrants: false).Session!;

        var keptBody = await client.GetStringAsync($"/api/test/sessions/{kept.SessionId}");
        var droppedBody = await client.GetStringAsync($"/api/test/sessions/{dropped.SessionId}");

        // Data entity hostAbsentSince: set at creation, so no host tab is present yet.
        Assert.AreEqual("{\"keepDisconnectedEntrants\":true,\"hostPresent\":false,\"qrEnlarged\":true}", keptBody);
        Assert.AreEqual("{\"keepDisconnectedEntrants\":false,\"hostPresent\":false,\"qrEnlarged\":true}", droppedBody);

        // CAP-03-BR-05: a host tab attaching stops the timer; its connection dropping starts it again.
        Assert.AreEqual(HostAttachResult.Attached, sessions.HostAttached(kept.SessionId, "circuit-1"));
        Assert.AreEqual("{\"keepDisconnectedEntrants\":true,\"hostPresent\":true,\"qrEnlarged\":true}",
            await client.GetStringAsync($"/api/test/sessions/{kept.SessionId}"));
        sessions.HostDisconnected("circuit-1");
        Assert.AreEqual("{\"keepDisconnectedEntrants\":true,\"hostPresent\":false,\"qrEnlarged\":true}",
            await client.GetStringAsync($"/api/test/sessions/{kept.SessionId}"));

        // CAP-03-BR-13: a new session is enlarged (above); after Shrink QR code it is in the standard view.
        Assert.AreEqual(QrViewOutcome.Applied, sessions.SetQrEnlarged(kept.SessionId, SessionFixture.BrowserA, enlarged: false).Outcome);
        Assert.AreEqual("{\"keepDisconnectedEntrants\":true,\"hostPresent\":false,\"qrEnlarged\":false}",
            await client.GetStringAsync($"/api/test/sessions/{kept.SessionId}"));

        sessions.End(kept.SessionId, SessionFixture.BrowserA);
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync($"/api/test/sessions/{kept.SessionId}")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync("/api/test/sessions/k7Qm2xVt9LpR")).StatusCode);
        sessions.ResetAll();
    }

    // more-looks plan B4: the day seasons go by is pinned until the reset. 18:00 UTC on
    // December 26 is noon in Central.
    [TestMethod]
    public async Task TheSeasonDayIsPinnedUntilTheReset()
    {
        using var app = TestWebApp.Create().WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 12, 26, 18, 0, 0, TimeSpan.Zero)))));
        var client = app.CreateClient();
        var looks = app.Services.GetRequiredService<LookCalendar>();

        Assert.AreEqual(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/test/season-day", new { day = "2026-07-04" })).StatusCode);
        Assert.AreEqual(new DateOnly(2026, 7, 4), looks.Today);

        Assert.IsTrue((await client.PostAsync("/api/test/reset-sessions", null)).IsSuccessStatusCode);
        Assert.AreEqual(new DateOnly(2026, 12, 26), looks.Today);
    }

    // CAP-04 plan A17, pre-build review m3: the one-name, names and count bodies, through TryEnter.
    [TestMethod]
    public async Task EntrantsTakeANameANameListOrACount()
    {
        var client = _app.CreateClient();
        var sessions = _app.Services.GetRequiredService<RaffleSessionService>();
        await client.PostAsync("/api/test/reset-sessions", null);
        var s = sessions.Create(SessionFixture.BrowserA, "Holiday Party 2026").Session!;
        var url = $"/api/test/sessions/{s.SessionId}/entrants";

        var one = await client.PostAsJsonAsync(url, new { name = "Ana" });
        Assert.AreEqual(HttpStatusCode.OK, one.StatusCode);
        var oneBody = await one.Content.ReadFromJsonAsync<SeedReport>();
        Assert.AreEqual(sessions.Find(s.SessionId)!.Entrants.Single().EntrantId, oneBody!.EntrantId);

        // CAP-04-BR-02: "sam" is "Sam"; every name is tried, and a name refusal is 422.
        var list = await client.PostAsJsonAsync(url, new { names = new[] { "Sam", "sam", "Ben" } });
        Assert.AreEqual(HttpStatusCode.UnprocessableEntity, list.StatusCode);
        var listBody = (await list.Content.ReadFromJsonAsync<SeedReport>())!;
        CollectionAssert.AreEqual(new[] { "Sam", "Ben" }, listBody.Entered.Select(e => e.Name).ToArray());
        Assert.HasCount(1, listBody.Refused);
        Assert.AreEqual(new SeedRefusal("sam", "NameTaken", "Someone here is already using that name. Try adding an initial or a nickname."), listBody.Refused[0]);

        // CAP-04-BR-01: a blank name is refused the same way.
        var blank = await client.PostAsJsonAsync(url, new { name = "   " });
        Assert.AreEqual(HttpStatusCode.UnprocessableEntity, blank.StatusCode);
        Assert.AreEqual("Empty", (await blank.Content.ReadFromJsonAsync<SeedReport>())!.Refused.Single().Outcome);

        // A count enters generated names.
        var counted = await client.PostAsJsonAsync(url, new { count = 3 });
        Assert.AreEqual(HttpStatusCode.OK, counted.StatusCode);
        CollectionAssert.AreEqual(new[] { "Entrant 1", "Entrant 2", "Entrant 3" },
            (await counted.Content.ReadFromJsonAsync<SeedReport>())!.Entered.Select(e => e.Name).ToArray());

        // GET lists them in join order, connected (the synthetic circuit never drops), none has won.
        var rows = await client.GetFromJsonAsync<EntrantRow[]>(url);
        CollectionAssert.AreEqual(new[] { "Ana", "Sam", "Ben", "Entrant 1", "Entrant 2", "Entrant 3" }, rows!.Select(r => r.Name).ToArray());
        Assert.IsTrue(rows!.All(r => r.Connected && !r.HasWon));
        CollectionAssert.AreEqual(sessions.Find(s.SessionId)!.Entrants.Select(e => e.EntrantId).ToArray(), rows!.Select(r => r.EntrantId).ToArray());

        // Seeded entrants are attached on "test-<guid>" circuits.
        var store = _app.Services.GetRequiredService<RaffleSessionStore>();
        lock (store.Gate)
        {
            var circuits = store.Find(s.SessionId)!.Entrants.SelectMany(e => e.Circuits.Keys).ToList();
            Assert.HasCount(6, circuits);
            Assert.IsTrue(circuits.All(c => c.StartsWith("test-", StringComparison.Ordinal) && c.Length == 37), string.Join(", ", circuits));
        }

        // Malformed bodies.
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(url, new { })).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(url, new { name = "Cy", count = 2 })).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(url, new { count = 0 })).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(url, new { names = Array.Empty<string>() })).StatusCode);
        Assert.AreEqual(6, sessions.Find(s.SessionId)!.EntrantCount);

        // Unknown and ended sessions: 404 for both.
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync("/api/test/sessions/k7Qm2xVt9LpR/entrants")).StatusCode);
        sessions.End(s.SessionId, SessionFixture.BrowserA);
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync(url)).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(url, new { count = 1 })).StatusCode);
    }

    // CAP-04-BR-04, plan A17: a full session answers 409.
    [TestMethod]
    public async Task AFullSessionAnswers409()
    {
        using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("App:BaseUrl", TestWebApp.BaseUrl);
            b.UseSetting("RaffleSessions:MaxEntrants", "10");
        });
        var client = app.CreateClient();
        var s = app.Services.GetRequiredService<RaffleSessionService>().Create(SessionFixture.BrowserA, null).Session!;
        var url = $"/api/test/sessions/{s.SessionId}/entrants";

        Assert.AreEqual(HttpStatusCode.OK, (await client.PostAsJsonAsync(url, new { count = 9 })).StatusCode);
        var over = await client.PostAsJsonAsync(url, new { names = new[] { "Ana", "Ben" } });

        Assert.AreEqual(HttpStatusCode.Conflict, over.StatusCode);
        var body = (await over.Content.ReadFromJsonAsync<SeedReport>())!;
        CollectionAssert.AreEqual(new[] { "Ana" }, body.Entered.Select(e => e.Name).ToArray());
        Assert.AreEqual(new SeedRefusal("Ben", "Full",
            "This session is full, so no more entries can be accepted. You can try again later in case a place opens up."), body.Refused.Single());
        Assert.AreEqual(10, app.Services.GetRequiredService<RaffleSessionService>().Find(s.SessionId)!.EntrantCount);
    }

    // CAP-04-UC-03, plan A17
    [TestMethod]
    public async Task RemoveDisconnectedRemovesOnlyDisconnectedEntrantsOfAKeepOffSession()
    {
        var client = _app.CreateClient();
        var sessions = _app.Services.GetRequiredService<RaffleSessionService>();
        await client.PostAsync("/api/test/reset-sessions", null);
        var off = sessions.Create(SessionFixture.BrowserA, null, keepDisconnectedEntrants: false).Session!;
        var on = sessions.Create(SessionFixture.BrowserB, null, keepDisconnectedEntrants: true).Session!;
        foreach (var session in new[] { off, on })
        {
            var sam = sessions.TryEnter(session.SessionId, SessionFixture.NewCredential(), "Sam", "sam-" + session.SessionId, _ => { }, _ => { });
            sessions.TryEnter(session.SessionId, SessionFixture.NewCredential(), "Ana", "ana-" + session.SessionId, _ => { }, _ => { });
            sessions.EntrantCircuitDown(session.SessionId, sam.EntrantId!, "sam-" + session.SessionId);
        }

        var removed = await client.PostAsync($"/api/test/sessions/{off.SessionId}/remove-disconnected", null);
        var kept = await client.PostAsync($"/api/test/sessions/{on.SessionId}/remove-disconnected", null);

        Assert.AreEqual(HttpStatusCode.OK, removed.StatusCode);
        Assert.AreEqual(1, (await removed.Content.ReadFromJsonAsync<RemovedCount>())!.Removed);
        Assert.AreEqual(0, (await kept.Content.ReadFromJsonAsync<RemovedCount>())!.Removed);
        CollectionAssert.AreEqual(new[] { "Ana" }, sessions.Find(off.SessionId)!.EntrantNames.ToArray());
        CollectionAssert.AreEqual(new[] { "Sam", "Ana" }, sessions.Find(on.SessionId)!.EntrantNames.ToArray());
        var rows = await client.GetFromJsonAsync<EntrantRow[]>($"/api/test/sessions/{on.SessionId}/entrants");
        CollectionAssert.AreEqual(new[] { false, true }, rows!.Select(r => r.Connected).ToArray());

        Assert.AreEqual(HttpStatusCode.NotFound, (await client.PostAsync("/api/test/sessions/k7Qm2xVt9LpR/remove-disconnected", null)).StatusCode);
    }

    // Plan A17: reset-sessions ends nothing and raises nothing, so it disposes the removal timers itself,
    // and CAP-05's landing and unlock timers (pre-build review Phase 3, m2).
    [TestMethod]
    public async Task ResetDisposesRemovalTimers()
    {
        var client = _app.CreateClient();
        var sessions = _app.Services.GetRequiredService<RaffleSessionService>();
        var store = _app.Services.GetRequiredService<RaffleSessionStore>();
        await client.PostAsync("/api/test/reset-sessions", null);
        var s = sessions.Create(SessionFixture.BrowserA, null, keepDisconnectedEntrants: false).Session!;
        var sam = sessions.TryEnter(s.SessionId, SessionFixture.NewCredential(), "Sam", "sam-tab", _ => { }, _ => { });
        sessions.EntrantCircuitDown(s.SessionId, sam.EntrantId!, "sam-tab");
        object entrant;
        lock (store.Gate)
        {
            var e = store.Find(s.SessionId)!.Entrants.Single();
            Assert.IsNotNull(e.RemovalTimer, "fixture: a removal timer is running");
            entrant = e;
        }

        // A reveal in one session (its landing timer), a landed draw in another (its unlock timer). Each is
        // shrunk first: no draw in the enlarged QR view (CAP-03-BR-14).
        sessions.SetQrEnlarged(s.SessionId, SessionFixture.BrowserA, enlarged: false);
        Assert.AreEqual(DrawOutcome.Started, sessions.Draw(s.SessionId, SessionFixture.BrowserA).Outcome);
        var locked = sessions.Create(SessionFixture.BrowserB, null).Session!;
        sessions.TryEnter(locked.SessionId, SessionFixture.NewCredential(), "Ana", "ana-tab", _ => { }, _ => { });
        sessions.SetQrEnlarged(locked.SessionId, SessionFixture.BrowserB, enlarged: false);
        Assert.AreEqual(DrawOutcome.Started, sessions.Draw(locked.SessionId, SessionFixture.BrowserB).Outcome);
        Assert.IsTrue(sessions.LandIfStillRevealing(new RaffleSessionService.DrawTicket(locked.SessionId, 1)));
        object revealing;
        object landed;
        lock (store.Gate)
        {
            revealing = store.Find(s.SessionId)!;
            landed = store.Find(locked.SessionId)!;
            Assert.IsNotNull(((RaffleSession)revealing).LandingTimer, "fixture: a landing timer is running");
            Assert.IsNotNull(((RaffleSession)landed).UnlockTimer, "fixture: an unlock timer is running");
        }

        Assert.IsTrue((await client.PostAsync("/api/test/reset-sessions", null)).IsSuccessStatusCode);

        lock (store.Gate)
        {
            Assert.IsNull(((Entrant)entrant).RemovalTimer);
            Assert.AreEqual(0, store.EntrantCircuitIndexCount);
            Assert.IsNull(((RaffleSession)revealing).LandingTimer);
            Assert.IsNull(((RaffleSession)landed).UnlockTimer);
        }
    }

    // PR-TEST-11: outside Development the CAP-04 test endpoints don't exist.
    [TestMethod]
    public async Task TheEntryTestEndpointsAreDevelopmentOnly()
    {
        using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            b.UseSetting("App:BaseUrl", "https://www.picka.name");
        });
        var client = app.CreateClient();
        var s = app.Services.GetRequiredService<RaffleSessionService>().Create(SessionFixture.BrowserA, null).Session!;
        var url = $"/api/test/sessions/{s.SessionId}";

        // The routes aren't mapped: a GET finds nothing, and a POST meets only the pages' GET routes.
        var notThere = new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed };
        CollectionAssert.Contains(notThere, (await client.PostAsJsonAsync(url + "/entrants", new { name = "Ana" })).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync(url + "/entrants")).StatusCode);
        CollectionAssert.Contains(notThere, (await client.PostAsync(url + "/remove-disconnected", null)).StatusCode);
        CollectionAssert.Contains(notThere, (await client.PostAsJsonAsync("/api/test/season-day", new { day = "2026-12-26" })).StatusCode);
        Assert.AreEqual(0, app.Services.GetRequiredService<RaffleSessionService>().Find(s.SessionId)!.EntrantCount);
    }

    private sealed record SeedEntry(string Name, string EntrantId);

    private sealed record SeedRefusal(string Name, string Outcome, string? Message);

    private sealed record SeedReport(string? EntrantId, List<SeedEntry> Entered, List<SeedRefusal> Refused);

    private sealed record EntrantRow(string EntrantId, string Name, bool Connected, bool HasWon);

    private sealed record RemovedCount(int Removed);

    // Plan A6: a missing App:BaseUrl outside Development stops startup.
    [TestMethod]
    public void TheAppRefusesToStartWithoutABaseUrl()
    {
        using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            b.UseSetting("App:BaseUrl", "");
        });

        var error = Assert.ThrowsExactly<OptionsValidationException>(() => app.CreateClient());
        StringAssert.Contains(error.Message, "App:BaseUrl is required");
    }
}
