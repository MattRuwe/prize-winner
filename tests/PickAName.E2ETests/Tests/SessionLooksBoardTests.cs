using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using PickAName.E2ETests.Fixtures;
using PickAName.E2ETests.PageObjects;

namespace PickAName.E2ETests.Tests;

/// <summary>CAP-07: the names on the board and the draw (BR-06 to BR-08, BR-12).</summary>
[TestClass]
public class SessionLooksBoardTests : SessionLooksTestBase
{
    // ---------------------------------------------------------------------------------------------
    // Names on the board (CAP-07-BR-06, BR-07, BR-12)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    [DataRow(Looks.NameStickers)]
    [DataRow(Looks.GameShow)]
    [DataRow(Looks.PrizeBalls)]
    public async Task AC_07_11_FiveHundredNamesAllComeAroundReadably(string look)
    {
        await Page.SetViewportSizeAsync(1280, 720);
        var host = await CreateAsync(look);
        await TestApi.AddNamesAsync(host.SessionId, People(499).Append(ThirtyCharacters));
        await ExpectEveryoneKnownAsync(host, 500);

        await ExpectAllComeAroundReadablyAsync(500);
    }

    [TestMethod]
    [DataRow(Looks.NameStickers)]
    [DataRow(Looks.GameShow)]
    [DataRow(Looks.PrizeBalls)]
    public async Task AC_07_21_NamesKeepTakingTurnsAroundTheWinner(string look)
    {
        await Page.SetViewportSizeAsync(1280, 720);
        var host = await CreateAsync(look);
        await TestApi.AddNamesAsync(host.SessionId, People(498).Append(ThirtyCharacters));
        await ExpectEveryoneKnownAsync(host, 499);
        var dee = new EntryPage(await NewPhoneAsync());
        await dee.OpenFormAsync(host.SessionId);

        await DrawAndLandAsync(host);
        await LookChecks.ExpectWinnerInFullAsync(Page);

        await ExpectShownWithinTwoSecondsAsync(host, dee, "Dee");
        CollectionAssert.AreEqual(Array.Empty<string>(), await LookChecks.NamesBehindTheWinnerAsync(Page));
        await ExpectEveryoneKnownAsync(host, 500);
        await ExpectAllComeAroundReadablyAsync(500);
        CollectionAssert.AreEqual(Array.Empty<string>(), await LookChecks.NamesBehindTheWinnerAsync(Page));
    }

    [TestMethod]
    [DataRow(Looks.NameStickers)]
    [DataRow(Looks.GameShow)]
    [DataRow(Looks.PrizeBalls)]
    public async Task AC_07_12_NewNameShowsAndRemovedNameGoes(string look)
    {
        await Page.SetViewportSizeAsync(1280, 720);
        var host = await CreateAsync(look);
        await TestApi.AddNamesAsync(host.SessionId, People(499));
        await ExpectEveryoneKnownAsync(host, 499);
        await ExpectNamesTakeTurnsAsync(499);
        var dee = new EntryPage(await NewPhoneAsync());
        await dee.OpenFormAsync(host.SessionId);

        await ExpectShownWithinTwoSecondsAsync(host, dee, "Dee");

        var panel = new ManagePeoplePanel(Page);
        await panel.OpenAsync();
        await panel.SearchAsync("Dee");
        await panel.RemoveAsync("Dee");

        await host.WaitForStarfieldNameGoneAsync("Dee", WithinTwoSeconds);
        await ExpectEveryoneKnownAsync(host, 499);
        CollectionAssert.DoesNotContain(await AllNamesAsync(host), "Dee");
    }

    // ---------------------------------------------------------------------------------------------
    // The draw (CAP-07-BR-07, BR-08)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    [DataRow(Looks.NameStickers)]
    [DataRow(Looks.GameShow)]
    [DataRow(Looks.PrizeBalls)]
    public async Task AC_07_13_BoardHoldsStillInARevealAndTheWinnerShowsInFull(string look)
    {
        var host = await CreateAsync(look);
        // Whoever wins has a 30-character name: "Guadalupe Vandenberg-Smith" is 26, and " 001" is 4.
        await TestApi.AddNamesAsync(host.SessionId,
            Enumerable.Range(1, 500).Select(i => string.Create(CultureInfo.InvariantCulture, $"Guadalupe Vandenberg-Smith {i:000}")));
        await ExpectEveryoneKnownAsync(host, 500);

        // The winner is random, so draw until it's someone who isn't on the board at the press. About one name
        // in ten is, so five draws all miss about once in 100,000 runs.
        for (var draw = 1; ; draw++)
        {
            await Expect(host.ShowWinner).ToBeEnabledAsync();
            await LookChecks.WatchAsync(Page);
            await host.ShowWinnerAsync();
            var row = await TestApi.ExpectDrawAsync(host.SessionId, d => d.RevealingEntrantId is not null, "a reveal");
            var picked = await TestApi.EntrantNameAsync(host.SessionId, row.RevealingEntrantId!);

            var landed = await host.WaitForLandingAsync();

            Assert.AreEqual(picked, landed);
            Assert.AreEqual(30, landed.Length);
            var watched = await LookChecks.StopWatchingAsync(Page);
            Assert.IsGreaterThan(10, watched.Frames, "The reveal was hardly watched.");
            Assert.HasCount(1, watched.Boards, "The names on the board changed during the reveal.");
            Assert.IsGreaterThanOrEqualTo(12, watched.Boards[0].Length, "Names on the board (plan A5).");
            await host.ExpectWinnerAsync(landed);
            await LookChecks.ExpectWinnerInFullAsync(Page);
            if (!watched.Boards[0].Contains(picked))
            {
                return;
            }

            Assert.IsLessThan(5, draw, "Every draw picked someone on the board.");
        }
    }

    [TestMethod]
    public async Task AC_07_20_BoardWaitsForTheLandingToAddANewName()
    {
        var host = await CreateAsync(Looks.NameStickers);
        var sessionId = host.SessionId;
        await TestApi.AddNamesAsync(sessionId, People(499));
        await ExpectEveryoneKnownAsync(host, 499);
        var dee = new EntryPage(await NewPhoneAsync());
        await dee.OpenFormAsync(sessionId);

        // Dee enters during the reveal, with every place taken.
        await Page.WaitForFunctionAsync("() => window.nameboard.places().every(p => p.name !== null)");
        await LookChecks.WatchAsync(Page);
        await host.ShowWinnerAsync();
        await dee.EnterAsync("Dee");
        await ExpectEveryoneKnownAsync(host, 500);
        await ExpectStillRevealingAsync(sessionId, "Dee entered");
        var shown = host.WaitForStarfieldNameAsync("Dee", 15000);

        await host.WaitForLandingAsync();

        await shown.WaitAsync(TimeSpan.FromMilliseconds(WithinTwoSeconds));
        var watched = await LookChecks.StopWatchingAsync(Page);
        Assert.IsFalse(watched.Boards.Any(names => names.Contains("Dee")), "Dee showed during the reveal.");
    }

    // The other half of AC-07-20. The host can't remove anyone during a reveal (CAP-06-UC-01 6.exc.2), so Sam goes
    // the other way: his phone has been away too long in a session that doesn't keep disconnected entrants.
    [TestMethod]
    public async Task AC_07_20_ANameRemovedDuringTheRevealGoesAndItStillLands()
    {
        var host = await CreateAsync(Looks.NameStickers, keepDisconnectedEntrants: false);
        var sessionId = host.SessionId;
        await TestApi.AddNamesAsync(sessionId, People(5));
        var sam = await EnterOnPhoneAsync(sessionId, "Sam");
        await sam.Page.CloseAsync();
        await TestApi.ExpectEntrantConnectedAsync(sessionId, "Sam", false);
        await host.WaitForStarfieldNameAsync("Sam", 15000);

        // CAP-05-CALC-01: Sam can win only once in round 1, so at most the second draw is someone else's.
        string picked;
        do
        {
            await Expect(host.ShowWinner).ToBeEnabledAsync();
            await host.ShowWinnerAsync();
            var draw = await TestApi.ExpectDrawAsync(sessionId, d => d.RevealingEntrantId is not null, "a reveal");
            picked = await TestApi.EntrantNameAsync(sessionId, draw.RevealingEntrantId!);
            if (picked == "Sam")
            {
                await host.WaitForLandingAsync();
            }
        }
        while (picked == "Sam");

        CollectionAssert.Contains(await Page.EvaluateAsync<string[]>("() => window.nameboard.currentNames()"), "Sam");
        Assert.AreEqual(1, await TestApi.RemoveDisconnectedAsync(sessionId));

        await host.WaitForStarfieldNameGoneAsync("Sam", WithinTwoSeconds);
        await ExpectStillRevealingAsync(sessionId, "Sam went");
        Assert.AreEqual(picked, await host.WaitForLandingAsync());
        await host.ExpectWinnerAsync(picked);
    }
}
