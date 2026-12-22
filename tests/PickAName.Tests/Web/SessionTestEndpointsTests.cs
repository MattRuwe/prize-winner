using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;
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
        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.PostAsJsonAsync($"/api/test/sessions/{s.SessionId}/entrants", new { name = "Ben" })).StatusCode);

        sessions.Create(SessionFixture.BrowserB, null);
        Assert.IsTrue((await client.PostAsync("/api/test/reset-sessions", null)).IsSuccessStatusCode);
        Assert.AreEqual(0, await client.GetFromJsonAsync<int>("/api/test/sessions/count"));
    }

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
