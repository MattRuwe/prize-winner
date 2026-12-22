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

    /// <summary>Seeds n entrants ("Entrant 1" and up), each from its own browser credential, Connected (CAP-04 plan A17).</summary>
    public static async Task AddEntrantsAsync(string sessionId, int count)
    {
        var response = await Http.PostAsJsonAsync(Url($"/sessions/{sessionId}/entrants"), new { count });
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"Seeding {count} entrants into {sessionId} failed.");
    }

    /// <summary>
    /// A live session's entrants in join order, with their connected flags, or null when the session
    /// isn't live (CAP-04 plan A17; Phase 2 pre-build review M2). What no screen shows.
    /// </summary>
    public static async Task<IReadOnlyList<EntrantRow>?> EntrantsAsync(string sessionId)
    {
        var response = await Http.GetAsync(Url($"/sessions/{sessionId}/entrants"));
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<EntrantRow>>();
    }

    /// <summary>The names of a live session's entrants in join order; fails when the session isn't live.</summary>
    public static async Task<IReadOnlyList<string>> EntrantNamesAsync(string sessionId)
    {
        var rows = await EntrantsAsync(sessionId);
        Assert.IsNotNull(rows, $"Session {sessionId} isn't live.");
        return rows.Select(r => r.Name).ToList();
    }

    /// <summary>
    /// Waits until the named entrant is (or isn't) connected (CAP-04 Entrant state transitions; Phase 2
    /// pre-build review M2). Polls the server, which no locator can see, up to the timeout, like Expect does.
    /// </summary>
    public static async Task ExpectEntrantConnectedAsync(string sessionId, string name, bool expected, int timeoutMs = 15000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        string last;
        do
        {
            var rows = await EntrantsAsync(sessionId);
            var row = rows?.SingleOrDefault(r => r.Name == name);
            if (row?.Connected == expected)
            {
                return;
            }

            last = rows is null ? "(session not live)" : row is null ? "(no such entrant)" : $"connected={row.Connected}";
            await Task.Delay(100);
        }
        while (DateTime.UtcNow < deadline);

        Assert.Fail($"Entrant {name} in {sessionId} stayed {last}; expected connected={expected}.");
    }

    /// <summary>
    /// Removes, now, every disconnected entrant of a session that doesn't keep them, as if CAP-04-CFG-01
    /// had passed (CAP-04-UC-03, plan A17). Returns how many went.
    /// </summary>
    public static async Task<int> RemoveDisconnectedAsync(string sessionId)
    {
        var response = await Http.PostAsync(Url($"/sessions/{sessionId}/remove-disconnected"), null);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"Removing disconnected entrants of {sessionId} failed.");
        var body = await response.Content.ReadFromJsonAsync<RemovedCount>();
        return body!.Removed;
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

    private sealed record RemovedCount(int Removed);

    /// <summary>One row of <c>GET /api/test/sessions/{id}/entrants</c>.</summary>
    public sealed record EntrantRow(string EntrantId, string Name, bool Connected, bool HasWon);
}
