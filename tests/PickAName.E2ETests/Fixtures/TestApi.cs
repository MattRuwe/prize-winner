using System.Net;
using System.Net.Http.Json;

namespace PickAName.E2ETests.Fixtures;

/// <summary>
/// The app's Development-only test endpoints (Endpoints/TestEndpoints.cs): seeding entrants, ending a
/// session by expiry, and reading what the screen can't show (PR-TEST-11).
/// </summary>
public static class TestApi
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

    private static string Url(string path) => $"{TestConfig.BaseUrl}/api/test{path}";

    /// <summary>The CAP-04 stand-in: an entrant joins.</summary>
    public static async Task AddEntrantAsync(string sessionId, string name)
    {
        var response = await Http.PostAsJsonAsync(Url($"/sessions/{sessionId}/entrants"), new { name });
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"Adding {name} to {sessionId} failed.");
    }

    /// <summary>Ends a session as if CAP-03-CFG-01 had passed (CAP-03-UC-04).</summary>
    public static async Task ExpireAsync(string sessionId)
    {
        var response = await Http.PostAsync(Url($"/sessions/{sessionId}/expire"), null);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"Expiring {sessionId} failed.");
    }

    public static async Task<int> LiveSessionCountAsync() =>
        await Http.GetFromJsonAsync<int>(Url("/sessions/count"));

    /// <summary>A live session's keepDisconnectedEntrants, or null when it isn't live (pre-build review M3).</summary>
    public static async Task<bool?> KeepDisconnectedEntrantsAsync(string sessionId) =>
        (await SettingsAsync(sessionId))?.KeepDisconnectedEntrants;

    /// <summary>
    /// Waits until a host tab does (or doesn't) hold the session open (CAP-03-BR-05; pre-build review
    /// M2). Polls the server, which no locator can see, up to the timeout, like Expect does.
    /// </summary>
    public static async Task ExpectHostPresentAsync(string sessionId, bool expected, int timeoutMs = 15000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        bool? last;
        do
        {
            last = (await SettingsAsync(sessionId))?.HostPresent;
            if (last == expected)
            {
                return;
            }

            await Task.Delay(100);
        }
        while (DateTime.UtcNow < deadline);

        Assert.Fail($"Host presence for {sessionId} stayed {last?.ToString() ?? "(not live)"}; expected {expected}.");
    }

    private static async Task<SessionSettings?> SettingsAsync(string sessionId)
    {
        var response = await Http.GetAsync(Url($"/sessions/{sessionId}"));
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<SessionSettings>();
    }

    private sealed record SessionSettings(bool KeepDisconnectedEntrants, bool HostPresent);
}
