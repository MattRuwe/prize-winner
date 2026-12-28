using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Web;

/// <summary>
/// The look on the page as the server first sends it, before any circuit (session-looks plan A2, A3; more-looks
/// plan B3), so "Connecting…" is already in the session's look.
/// </summary>
[TestClass]
public class JoinPageLookTests
{
    private static WebApplicationFactory<Program> _march15 = null!;
    private static WebApplicationFactory<Program> _december26 = null!;

    [ClassInitialize]
    public static void StartApps(TestContext _)
    {
        _march15 = TestWebApp.Create(new DateOnly(2026, 3, 15));
        _december26 = TestWebApp.Create(new DateOnly(2026, 12, 26));
    }

    [ClassCleanup]
    public static void StopApps()
    {
        _march15.Dispose();
        _december26.Dispose();
    }

    // AC-07-05, AC-07-27, CAP-07-BR-03, BR-15: whatever is in season.
    [TestMethod]
    [DataRow(SessionLook.NameStickers, "name-stickers")]
    [DataRow(SessionLook.GameShow, "game-show")]
    [DataRow(SessionLook.PrizeBalls, "prize-balls")]
    [DataRow(SessionLook.Arcade, "arcade")]
    [DataRow(SessionLook.SpaceLaunch, "space-launch")]
    [DataRow(SessionLook.Carnival, "carnival")]
    [DataRow(SessionLook.MovieNight, "movie-night")]
    [DataRow(SessionLook.Campfire, "campfire")]
    [DataRow(SessionLook.Corkboard, "corkboard")]
    [DataRow(SessionLook.Halloween, "halloween")]
    [DataRow(SessionLook.WinterHolidays, "winter-holidays")]
    [DataRow(SessionLook.Spring, "spring")]
    [DataRow(SessionLook.Summer, "summer")]
    [DataRow(SessionLook.Fall, "fall")]
    [DataRow(SessionLook.Winter, "winter")]
    [DataRow(SessionLook.WarpSpeed, "warp-speed")]
    public async Task AC_07_05_PrerenderedJoinPageCarriesTheSessionsLook(SessionLook look, string expected)
    {
        foreach (var app in new[] { _march15, _december26 })
        {
            var sessions = app.Services.GetRequiredService<RaffleSessionService>();
            var s = sessions.Create(SessionFixture.NewCredential(), "Holiday Party 2026", look: look).Session!;

            var html = await app.CreateClient().GetStringAsync("/join/" + s.SessionId);

            CollectionAssert.AreEqual(new[] { expected }, LooksIn(html));
            StringAssert.Contains(html, "data-testid=\"connecting\"");
        }
    }

    // AC-07-06, AC-07-24, CAP-07-BR-03: a page with no session of its own is in the default look. The create page starts
    // there too, since that look is picked when the form opens (BR-01). One data-look a page: two would mix their styles.
    [TestMethod]
    [DataRow("/")]
    [DataRow("/new")]
    [DataRow("/join/k7Qm2xVt9LpR")]
    [DataRow("/not-found")]
    [DataRow("/no-such-page")]
    [DataRow("/Error")]
    public async Task AC_07_06_AC_07_24_APageWithNoSessionIsInTheDefaultLook(string path)
    {
        CollectionAssert.AreEqual(new[] { "spring" }, LooksIn(await ReadAsync(_march15, path)));
        CollectionAssert.AreEqual(new[] { "winter-holidays" }, LooksIn(await ReadAsync(_december26, path)));
    }

    // AC-07-01, AC-07-24, CAP-07-BR-01: the create form as first sent has the season's look first, and picked.
    [TestMethod]
    public async Task AC_07_24_TheFormOffersTheLookInSeasonFirstAndPicked()
    {
        var march = OptionsIn(await ReadAsync(_march15, "/new"));
        var december = OptionsIn(await ReadAsync(_december26, "/new"));

        CollectionAssert.AreEqual(new[] { "spring", "name-stickers", "game-show" }, march.Looks.Take(3).ToArray());
        Assert.AreEqual("warp-speed", march.Looks[^1]);
        CollectionAssert.DoesNotContain(march.Looks, "winter-holidays");
        Assert.AreEqual("spring", march.Picked);
        CollectionAssert.AreEqual(march.Looks.Skip(1).Prepend("winter").Prepend("winter-holidays").ToArray(), december.Looks);
        Assert.AreEqual("winter-holidays", december.Picked);
    }

    private static async Task<string> ReadAsync(WebApplicationFactory<Program> app, string path) =>
        await (await app.CreateClient().GetAsync(path)).Content.ReadAsStringAsync();

    private static string[] LooksIn(string html) =>
        Regex.Matches(html, "data-look=\"([^\"]*)\"").Select(m => m.Groups[1].Value).ToArray();

    private static (string[] Looks, string Picked) OptionsIn(string html)
    {
        var radios = Regex.Matches(html, "<input[^>]*type=\"radio\"[^>]*>").Select(m => m.Value).ToArray();
        string Look(string radio) => Regex.Match(radio, "value=\"([^\"]*)\"").Groups[1].Value;
        return (radios.Select(Look).ToArray(), Look(radios.Single(r => Regex.IsMatch(r, @"\schecked"))));
    }
}
