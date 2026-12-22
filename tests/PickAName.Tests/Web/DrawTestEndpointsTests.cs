using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Time.Testing;
using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Web;

/// <summary>
/// The Development draw endpoint Phase 4's E2E reads (CAP-05 plan A17; pre-build review Phase 3, m5;
/// PR-TEST-11), in process on a fake clock with scripted picks.
/// </summary>
[TestClass]
public class DrawTestEndpointsTests
{
    // Pre-build review Phase 3, m5: the shape, through a draw's whole life: Ready, Revealing, Locked,
    // Ready again. Values from CAP-05-CFG-01 (3 s) and CFG-02 (2 s).
    [TestMethod]
    public async Task TheDrawEndpointReportsTheRevealAndTheLockout()
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var picks = new ScriptedDrawRandom();
        using var app = TestWebApp.Create().WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(time);
            services.AddSingleton<IDrawRandom>(picks);
        }));
        var client = app.CreateClient();
        var sessions = app.Services.GetRequiredService<RaffleSessionService>();
        var s = sessions.Create(SessionFixture.BrowserA, "Holiday Party 2026").Session!;
        // CAP-03-BR-14: a new session is enlarged, where no draw is allowed; the host shrinks it first.
        Assert.AreEqual(QrViewOutcome.Applied, sessions.SetQrEnlarged(s.SessionId, SessionFixture.BrowserA, enlarged: false).Outcome);
        var url = $"/api/test/sessions/{s.SessionId}/draw";

        Assert.AreEqual(
            "{\"drawNumber\":0,\"state\":\"Ready\",\"canDraw\":false,\"poolRound\":1,\"landedWinnerEntrantId\":null,\"revealingEntrantId\":null,\"msSinceLanding\":null,\"lockoutRemainingMs\":null}",
            await client.GetStringAsync(url));

        var seeded = await client.PostAsJsonAsync($"/api/test/sessions/{s.SessionId}/entrants", new { names = new[] { "Ana", "Ben" } });
        Assert.AreEqual(HttpStatusCode.OK, seeded.StatusCode);
        var ben = sessions.ListEntrants(s.SessionId)!.Single(e => e.Name == "Ben").EntrantId;
        picks.Next(1);
        Assert.AreEqual(DrawOutcome.Started, sessions.Draw(s.SessionId, SessionFixture.BrowserA).Outcome);

        Assert.AreEqual(
            "{\"drawNumber\":1,\"state\":\"Revealing\",\"canDraw\":false,\"poolRound\":1,\"landedWinnerEntrantId\":null,\"revealingEntrantId\":\"" + ben + "\",\"msSinceLanding\":null,\"lockoutRemainingMs\":null}",
            await client.GetStringAsync(url));

        time.Advance(TimeSpan.FromSeconds(3));
        Assert.AreEqual(
            "{\"drawNumber\":1,\"state\":\"Locked\",\"canDraw\":false,\"poolRound\":1,\"landedWinnerEntrantId\":\"" + ben + "\",\"revealingEntrantId\":null,\"msSinceLanding\":0,\"lockoutRemainingMs\":2000}",
            await client.GetStringAsync(url));

        time.Advance(TimeSpan.FromMilliseconds(500));
        Assert.AreEqual(
            "{\"drawNumber\":1,\"state\":\"Locked\",\"canDraw\":false,\"poolRound\":1,\"landedWinnerEntrantId\":\"" + ben + "\",\"revealingEntrantId\":null,\"msSinceLanding\":500,\"lockoutRemainingMs\":1500}",
            await client.GetStringAsync(url));

        time.Advance(TimeSpan.FromMilliseconds(1_500));
        Assert.AreEqual(
            "{\"drawNumber\":1,\"state\":\"Ready\",\"canDraw\":true,\"poolRound\":1,\"landedWinnerEntrantId\":\"" + ben + "\",\"revealingEntrantId\":null,\"msSinceLanding\":2000,\"lockoutRemainingMs\":null}",
            await client.GetStringAsync(url));

        // Unknown and ended sessions: 404.
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync("/api/test/sessions/k7Qm2xVt9LpR/draw")).StatusCode);
        sessions.End(s.SessionId, SessionFixture.BrowserA);
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync(url)).StatusCode);
    }

    // PR-TEST-11: outside Development the draw endpoint doesn't exist.
    [TestMethod]
    public async Task TheDrawEndpointIsDevelopmentOnly()
    {
        using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            b.UseSetting("App:BaseUrl", "https://www.picka.name");
        });
        var client = app.CreateClient();
        var s = app.Services.GetRequiredService<RaffleSessionService>().Create(SessionFixture.BrowserA, null).Session!;

        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync($"/api/test/sessions/{s.SessionId}/draw")).StatusCode);
    }
}
