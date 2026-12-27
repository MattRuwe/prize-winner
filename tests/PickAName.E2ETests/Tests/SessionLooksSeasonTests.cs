using PickAName.E2ETests.Fixtures;
using PickAName.E2ETests.PageObjects;

namespace PickAName.E2ETests.Tests;

/// <summary>
/// CAP-07-BR-14, BR-15: the look in season is first and picked and the home page shows it, and open pages and live
/// sessions keep it when the season ends (more-looks plan B3). Winter holidays ends with January 6.
/// </summary>
[TestClass]
public class SessionLooksSeasonTests : SessionLooksTestBase
{
    private const string LastDay = "2027-01-06";
    private const string DayAfter = "2027-01-07";

    [TestMethod]
    [DataRow(1280, 800)]
    [DataRow(375, 667)]
    public async Task AC_07_24_InSeasonTheLookIsFirstPickedAndOnEveryPageWithNoSession(int width, int height)
    {
        await Page.SetViewportSizeAsync(width, height);
        await TestApi.SetSeasonDayAsync("2026-12-26");

        await new HomePage(Page).OpenInteractiveAsync();
        await Looks.ExpectAsync(Page, Looks.WinterHolidays);
        var join = new JoinPage(Page);
        await join.OpenAsync("k7Qm2xVt9LpR");
        await Expect(join.SessionEnded).ToBeVisibleAsync();
        await Looks.ExpectAsync(Page, Looks.WinterHolidays);
        foreach (var path in new[] { "/no-such-page", "/Error" })
        {
            await Page.GotoAsync(BaseUrl + path);
            await Looks.ExpectAsync(Page, Looks.WinterHolidays);
        }

        var form = new CreateSessionPage(Page);
        await form.OpenAsync();
        await ExpectOfferedAsync(form, Looks.Offered(Looks.WinterHolidays));
        await Looks.ExpectAsync(Page, Looks.WinterHolidays);

        // The one already picked is the one created.
        await form.CreateButton.ClickAsync();
        await Expect(new HostScreenPage(Page, Looks.WinterHolidays).Root).ToBeVisibleAsync();
        await Looks.ExpectAsync(Page, Looks.WinterHolidays);
    }

    [TestMethod]
    public async Task AC_07_27_ALiveSessionOutlivesItsSeason()
    {
        var host = await CreateAsync(Looks.WinterHolidays);
        await TestApi.SetSeasonDayAsync(LastDay);
        await Page.ReloadAsync();
        await host.ExpectStandardAsync();

        await TestApi.SetSeasonDayAsync(DayAfter);

        var phone = await EnterOnPhoneAsync(host.SessionId, "Ana");
        await Looks.ExpectAsync(phone.Page, Looks.WinterHolidays);
        await Page.ReloadAsync();
        await host.ExpectStandardAsync();
        await Looks.ExpectAsync(Page, Looks.WinterHolidays);
    }

    [TestMethod]
    public async Task AC_07_28_AnOpenFormKeepsItsLooksPastTheSeason()
    {
        var connection = await CircuitConnection.InterceptAsync(Page);
        await TestApi.SetSeasonDayAsync(LastDay);
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();
        await form.NameInput.FillAsync(HolidayParty);

        await TestApi.SetSeasonDayAsync(DayAfter);
        await ReconnectAsync(connection);

        await ExpectOfferedAsync(form, Looks.Offered(Looks.WinterHolidays));
        await Looks.ExpectAsync(Page, Looks.WinterHolidays);

        await form.CreateButton.ClickAsync();
        var host = new HostScreenPage(Page, Looks.WinterHolidays);
        await Expect(host.SessionName).ToHaveTextAsync(HolidayParty);
        await Looks.ExpectAsync(Page, Looks.WinterHolidays);
    }

    [TestMethod]
    public async Task AC_07_29_AnOpenHomePageKeepsItsLookUntilRefresh()
    {
        var connection = await CircuitConnection.InterceptAsync(Page);
        await TestApi.SetSeasonDayAsync(LastDay);
        var home = new HomePage(Page);
        await home.OpenInteractiveAsync();
        await Looks.ExpectAsync(Page, Looks.WinterHolidays);

        await TestApi.SetSeasonDayAsync(DayAfter);
        await ReconnectAsync(connection);
        // A refused code renders the page again.
        await home.JoinWithCodeAsync("000 000");
        await Expect(home.JoinCodeError).ToBeVisibleAsync();
        await Looks.ExpectAsync(Page, Looks.WinterHolidays);

        await Page.ReloadAsync();
        await home.WaitInteractiveAsync();
        await Looks.ExpectAsync(Page, Looks.Winter);
    }

    // CAP-07-BR-14: the holiday goes first and the season it falls in can be picked; after it, the season takes over.
    [TestMethod]
    public async Task AC_07_31_AHolidayGoesAheadOfItsSeasonAndThenGivesWay()
    {
        await TestApi.SetSeasonDayAsync("2026-10-15");
        var home = new HomePage(Page);
        await home.OpenInteractiveAsync();
        await Looks.ExpectAsync(Page, Looks.Halloween);
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();
        await ExpectOfferedAsync(form, Looks.Offered(Looks.Halloween));
        await form.PickLookAsync(Looks.Fall);
        await Looks.ExpectAsync(Page, Looks.Fall);

        await TestApi.SetSeasonDayAsync("2026-11-01");
        await form.OpenAsync();
        await ExpectOfferedAsync(form, Looks.Offered(Looks.Fall));
        await home.OpenInteractiveAsync();
        await Looks.ExpectAsync(Page, Looks.Fall);
    }

    // The day changes while the page loads: after the server sent it, before its circuit starts. The page the circuit
    // draws is the one that was sent (more-looks plan B3).
    [TestMethod]
    [DataRow("/")]
    [DataRow("/new")]
    [DataRow("/join/k7Qm2xVt9LpR")]
    public async Task AC_07_29_APageLoadingAtMidnightKeepsTheLookItWasSentWith(string path)
    {
        await TestApi.SetSeasonDayAsync(LastDay);
        var letBlazorStart = new TaskCompletionSource();
        await Page.RouteAsync("**/_framework/blazor.web*.js", async route =>
        {
            await letBlazorStart.Task;
            await route.ContinueAsync();
        });
        await Page.GotoAsync(BaseUrl + path, new() { WaitUntil = WaitUntilState.Commit });
        await Looks.ExpectAsync(Page, Looks.WinterHolidays);

        await TestApi.SetSeasonDayAsync(DayAfter);
        letBlazorStart.SetResult();

        await Expect(path == "/join/k7Qm2xVt9LpR"
            ? new JoinPage(Page).SessionEnded
            : Page.Locator("[data-interactive=yes]")).ToBeVisibleAsync();
        await Looks.ExpectAsync(Page, Looks.WinterHolidays);
    }

    /// <summary>Drops the page's connection until Blazor says so, and lets it back.</summary>
    private async Task ReconnectAsync(CircuitConnection connection)
    {
        // Set by ReconnectModal.razor.js, whether the page shows the notice itself or in the dialog.
        await connection.DropAsync();
        await Expect(Page.Locator("body")).ToHaveAttributeAsync("data-connection", "down");
        await connection.RestoreAsync();
        await Expect(Page.Locator("body")).ToHaveAttributeAsync("data-connection", "up", new() { Timeout = 30000 });
    }
}
