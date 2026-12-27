using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Web;

/// <summary>
/// The look on the page as the server first sends it, before any circuit (session-looks plan A2, A3), so
/// "Connecting…" is already in the session's look.
/// </summary>
[TestClass]
public class JoinPageLookTests
{
    private static WebApplicationFactory<Program> _app = null!;

    [ClassInitialize]
    public static void StartApp(TestContext _) => _app = TestWebApp.Create();

    [ClassCleanup]
    public static void StopApp() => _app.Dispose();

    // AC-07-05, CAP-07-BR-03
    [TestMethod]
    [DataRow(SessionLook.NameStickers, "name-stickers")]
    [DataRow(SessionLook.GameShow, "game-show")]
    [DataRow(SessionLook.PrizeBalls, "prize-balls")]
    [DataRow(SessionLook.Classic, "classic")]
    public async Task AC_07_05_PrerenderedJoinPageCarriesTheSessionsLook(SessionLook look, string expected)
    {
        var sessions = _app.Services.GetRequiredService<RaffleSessionService>();
        var s = sessions.Create(SessionFixture.NewCredential(), "Holiday Party 2026", look: look).Session!;

        var html = await _app.CreateClient().GetStringAsync("/join/" + s.SessionId);

        CollectionAssert.AreEqual(new[] { expected }, LooksIn(html));
        StringAssert.Contains(html, "data-testid=\"connecting\"");
    }

    // AC-07-06, CAP-07-BR-03: a page with no session of its own is Name stickers. The create page starts there too,
    // since that look is picked when the form opens (BR-01). One data-look a page: two would mix their styles.
    [TestMethod]
    [DataRow("/")]
    [DataRow("/new")]
    [DataRow("/join/k7Qm2xVt9LpR")]
    [DataRow("/not-found")]
    [DataRow("/Error")]
    public async Task AC_07_06_APageWithNoSessionIsNameStickers(string path)
    {
        var response = await _app.CreateClient().GetAsync(path);
        var html = await response.Content.ReadAsStringAsync();

        CollectionAssert.AreEqual(new[] { "name-stickers" }, LooksIn(html));
    }

    private static string[] LooksIn(string html) =>
        Regex.Matches(html, "data-look=\"([^\"]*)\"").Select(m => m.Groups[1].Value).ToArray();
}
