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

    // Phase 1 only: nothing a visitor sees changes yet, so a page with no session's look is Classic. AC-07-06
    // makes these Name stickers in Phase 2, and this test changes with it.
    [TestMethod]
    [DataRow("/")]
    [DataRow("/new")]
    [DataRow("/join/k7Qm2xVt9LpR")]
    public async Task APageWithNoSessionIsClassicForNow(string path)
    {
        var html = await _app.CreateClient().GetStringAsync(path);

        CollectionAssert.AreEqual(new[] { "classic" }, LooksIn(html));
    }

    private static string[] LooksIn(string html) =>
        Regex.Matches(html, "data-look=\"([^\"]*)\"").Select(m => m.Groups[1].Value).ToArray();
}
