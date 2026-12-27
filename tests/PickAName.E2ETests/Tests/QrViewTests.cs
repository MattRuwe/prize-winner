using PickAName.E2ETests.Fixtures;
using PickAName.E2ETests.PageObjects;

namespace PickAName.E2ETests.Tests;

/// <summary>
/// CAP-03-UC-05, the enlarged QR view and the standard view, through the screens (big-qr plan Phase 1).
/// Another tab is a second page in the test's browser; a phone is its own browser; entrants come from the
/// test endpoint or a phone. The rules themselves (who may switch, the draw refused while enlarged, the
/// version) are unit-tested (QrViewTests in PickAName.Tests).
/// </summary>
[TestClass]
public class QrViewTests : PlaywrightTestBase
{
    private const string HolidayParty = "Holiday Party 2026";

    /// <summary>CAP-03-BR-09, BR-13: 2 seconds, for the assertions that prove it.</summary>
    private const float WithinTwoSeconds = 2000;

    /// <summary>CAP-03's empty state.</summary>
    private const string NoOneYet = "No one has joined yet. Scan the QR code or type the code to enter.";

    /// <summary>A session name of 60 characters, CAP-03-CFG-03's limit.</summary>
    private const string SixtyCharacters = "The Annual Holiday Party and Raffle for Everyone at the Club";

    // CAP-03-BR-14: twice the standard width from 1280×900 up. Measured before anyone joins, when the
    // empty-state line takes its room, with and without a session name (join-code plan A11).
    [TestMethod]
    [DataRow(1280, 900, HolidayParty)]
    [DataRow(1280, 900, null)]
    [DataRow(1440, 900, HolidayParty)]
    [DataRow(1440, 900, null)]
    [DataRow(1920, 900, HolidayParty)]
    [DataRow(1920, 900, null)]
    public async Task AC_03_28_ANewSessionOpensEnlarged(int width, int height, string? name)
    {
        await Page.SetViewportSizeAsync(width, height);
        var host = await CreateAsync(name);

        await host.ExpectEnlargedAsync();
        await Expect(host.JoinInstructions).ToBeVisibleAsync();
        await host.JoinCodeTextAsync();
        await Expect(host.CopyLink).ToHaveTextAsync("Copy link");
        await Expect(host.EmptyState).ToHaveTextAsync(NoOneYet);
        await Expect(host.ShrinkQr).ToHaveTextAsync("Shrink QR code");
        await Expect(host.ManagePeople).ToHaveTextAsync("Manage people");
        await Expect(host.EndSession).ToBeVisibleAsync();
        await Expect(host.ShowWinner).ToHaveCountAsync(0);
        await Expect(host.Starfield).ToBeHiddenAsync();
        Assert.IsTrue(await TestApi.QrEnlargedAsync(host.SessionId), "The session isn't enlarged.");

        var enlarged = await host.QrWidthAsync();
        foreach (var part in new[] { host.QrCode, host.JoinInstructions, host.EmptyState, host.ShrinkQr, host.ManagePeople, host.EndSession })
        {
            await Expect(part).ToBeInViewportAsync(new() { Ratio = 1 });
        }

        // A draw requested for it is refused: with an entrant, the session still can't draw.
        await TestApi.AddEntrantAsync(host.SessionId, "Ana");
        await Expect(host.EntrantListNames).ToHaveTextAsync(new[] { "Ana" });
        var draw = (await TestApi.DrawStateAsync(host.SessionId))!;
        Assert.AreEqual((0, false), (draw.DrawNumber, draw.CanDraw));

        // At least twice the standard view's width, measured in the same tab after shrinking.
        await host.ShrinkQrAsync();
        var standard = await host.QrWidthAsync();
        Assert.IsGreaterThanOrEqualTo(2 * standard, enlarged, $"Enlarged {enlarged}px, standard {standard}px.");
    }

    [TestMethod]
    public async Task AC_03_29_NamesListNewestFirstWithinTwoSeconds()
    {
        var first = await CreateAsync(HolidayParty, keepDisconnectedEntrants: false);
        var second = await OpenHostTabAsync(first.SessionId);
        await second.ExpectEnlargedAsync();
        var tabs = new[] { first, second };

        await TestApi.AddEntrantAsync(first.SessionId, "Ana");
        await ExpectListAsync(tabs, "Ana");

        // Ben enters from a phone, so the keep-off session can remove him once it disconnects (as AC-04-20).
        var ben = new EntryPage(await NewPhoneAsync());
        await ben.OpenFormAsync(first.SessionId);
        await ben.EnterAsync("Ben");
        await ExpectListAsync(tabs, "Ben", "Ana");

        await TestApi.AddEntrantAsync(first.SessionId, "Cy");
        await ExpectListAsync(tabs, "Cy", "Ben", "Ana");

        await ben.Page.CloseAsync();
        await TestApi.ExpectEntrantConnectedAsync(first.SessionId, "Ben", false);
        // CAP-04-CFG-01 passes (the real 2 minutes are unit-tested).
        Assert.AreEqual(1, await TestApi.RemoveDisconnectedAsync(first.SessionId));

        await ExpectListAsync(tabs, "Cy", "Ana");
    }

    // Also in Game show, which has the widest lettering (session-looks plan Phase 2).
    [TestMethod]
    [DataRow(1366, 768, Looks.Classic)]
    [DataRow(1024, 768, Looks.Classic)]
    [DataRow(375, 667, Looks.Classic)]
    [DataRow(1366, 768, Looks.GameShow)]
    [DataRow(1024, 768, Looks.GameShow)]
    [DataRow(375, 667, Looks.GameShow)]
    public async Task AC_03_30_EverythingFitsWithFiveHundredNames(int width, int height, string look)
    {
        await Page.SetViewportSizeAsync(width, height);
        var host = await CreateAsync(SixtyCharacters, look: look);
        await TestApi.AddEntrantsAsync(host.SessionId, 500);
        await Expect(host.EntrantCount).ToHaveTextAsync("500");
        await host.ExpectEnlargedAsync();

        // No page scroll, either way.
        await Page.WaitForFunctionAsync(
            "() => document.documentElement.scrollHeight <= document.documentElement.clientHeight"
            + " && document.documentElement.scrollWidth <= document.documentElement.clientWidth");

        // The session name on one line, cut short; the full name is still its text and its title.
        await Expect(host.SessionName).ToHaveTextAsync(SixtyCharacters);
        await Expect(host.SessionName).ToHaveAttributeAsync("title", SixtyCharacters);
        Assert.IsTrue(await host.SessionName.EvaluateAsync<bool>(
            "e => e.getBoundingClientRect().height < 2 * parseFloat(getComputedStyle(e).fontSize)"), "The name wraps.");

        foreach (var control in new[] { host.SessionName, host.QrCode, host.JoinInstructions, host.JoinCode, host.CopyLink, host.EntrantCount, host.ShrinkQr, host.ManagePeople, host.EndSession })
        {
            await Expect(control).ToBeInViewportAsync(new() { Ratio = 1 });
        }

        // The newest first; the oldest left off. At 375×667 the list may show no names (CAP-03-DEC-21).
        await Expect(host.EntrantListNames.First).ToHaveTextAsync("Entrant 500");
        if (width > 760)
        {
            await Expect(host.EntrantListNames.First).ToBeInViewportAsync();
        }

        await Expect(host.EntrantListNames.Last).ToHaveTextAsync("Entrant 1");
        await Expect(host.EntrantListNames.Last).Not.ToBeInViewportAsync();

        // Never smaller than the standard view's QR code on the same screen.
        var enlarged = await host.QrWidthAsync();
        await host.ShrinkQrAsync();
        var standard = await host.QrWidthAsync();
        Assert.IsGreaterThanOrEqualTo(standard, enlarged, $"Enlarged {enlarged}px, standard {standard}px.");
    }

    // CAP-03-BR-14: on the smallest screen, before anyone joins, the empty-state line still fits under the
    // controls in a view that can't scroll (manage-entrants plan A9).
    [TestMethod]
    [DataRow(SixtyCharacters, Looks.Classic)]
    [DataRow(null, Looks.Classic)]
    [DataRow(SixtyCharacters, Looks.GameShow)]
    [DataRow(null, Looks.GameShow)]
    public async Task AC_03_30_EverythingFitsOnAPhoneBeforeAnyoneJoins(string? name, string look)
    {
        await Page.SetViewportSizeAsync(375, 667);
        var host = await CreateAsync(name, look: look);
        await host.ExpectEnlargedAsync();

        await Expect(host.EmptyState).ToHaveTextAsync(NoOneYet);
        foreach (var part in new[] { host.QrCode, host.JoinInstructions, host.EntrantCount, host.ShrinkQr, host.ManagePeople, host.EndSession, host.EmptyState })
        {
            await Expect(part).ToBeInViewportAsync(new() { Ratio = 1 });
        }

        await Page.WaitForFunctionAsync(
            "() => document.documentElement.scrollHeight <= document.documentElement.clientHeight"
            + " && document.documentElement.scrollWidth <= document.documentElement.clientWidth");
    }

    [TestMethod]
    public async Task AC_03_31_EveryHostTabFollowsShrinkAndEnlarge()
    {
        var first = await CreateAsync(HolidayParty);
        var second = await OpenHostTabAsync(first.SessionId);
        await second.ExpectEnlargedAsync();

        await first.ShrinkQr.ClickAsync();

        foreach (var tab in new[] { first, second })
        {
            await tab.ExpectStandardAsync(WithinTwoSeconds);
        }

        await second.EnlargeQr.ClickAsync();

        foreach (var tab in new[] { first, second })
        {
            await tab.ExpectEnlargedAsync(WithinTwoSeconds);
        }
    }

    [TestMethod]
    public async Task AC_03_32_RefreshKeepsTheView()
    {
        var host = await CreateAsync(HolidayParty);

        await Page.ReloadAsync();
        await host.ExpectEnlargedAsync();
        var newTab = await OpenHostTabAsync(host.SessionId);
        await newTab.ExpectEnlargedAsync();

        await host.ShrinkQrAsync();
        await newTab.ExpectStandardAsync();

        await Page.ReloadAsync();
        await host.ExpectStandardAsync();
        var another = await OpenHostTabAsync(host.SessionId);
        await another.ExpectStandardAsync();
    }

    [TestMethod]
    public async Task AC_03_33_EnlargeWaitsForTheRevealAndTheOverlayReturns()
    {
        var host = await CreateAsync(HolidayParty);
        await host.ShrinkQrAsync();
        await host.WaitForStarfieldRunningAsync();
        await TestApi.AddEntrantAsync(host.SessionId, "Ana");
        await host.WaitForStarfieldNameAsync("Ana", 15000);

        // A reveal is playing: Enlarge QR code can't be chosen.
        await host.ShowWinnerAsync();
        await Expect(host.EnlargeQr).ToBeDisabledAsync();
        Assert.AreEqual("Revealing", (await TestApi.DrawStateAsync(host.SessionId))!.State, "The reveal ended before the check.");

        // Ana is the only entrant, so she lands.
        await host.ExpectWinnerAsync("Ana");
        await Expect(host.WinnerOverlay).ToBeVisibleAsync();

        await host.EnlargeQrAsync();
        await Expect(host.WinnerOverlay).ToBeHiddenAsync();

        await host.ShrinkQrAsync();
        await Expect(host.WinnerOverlay).ToBeVisibleAsync();
        await Expect(host.WinnerOverlay).ToHaveTextAsync(HostScreenPage.OverlayText("Ana"));
    }

    [TestMethod]
    public async Task AC_03_34_ShrinkWithTheConnectionDownShowsWarn05()
    {
        var connection = await CircuitConnection.InterceptAsync(Page);
        var host = await CreateAsync(HolidayParty);
        var second = await OpenHostTabAsync(host.SessionId);
        await second.ExpectEnlargedAsync();

        await connection.DropAsync();
        var warning = Page.GetByTestId("reconnect-message");
        await Expect(warning).ToBeVisibleAsync();
        // The dialog is modal (showModal), so the click may not even land; force it to try.
        await host.ShrinkQr.ClickAsync(new() { Force = true });

        await Expect(warning).ToBeVisibleAsync();
        Assert.IsTrue(await TestApi.QrEnlargedAsync(host.SessionId), "The session left the enlarged QR view.");
        await second.ExpectEnlargedAsync();
    }

    [TestMethod]
    public async Task AC_03_35_ThePhoneDoesNotChange()
    {
        var host = await CreateAsync(HolidayParty);
        var phone = new EntryPage(await NewPhoneAsync());
        await phone.OpenFormAsync(host.SessionId);
        await phone.EnterAsync("Ana");
        await Expect(host.EntrantListNames).ToHaveTextAsync(new[] { "Ana" });
        var before = await phone.Root.InnerHTMLAsync();

        await host.ShrinkQrAsync();
        await host.EnlargeQrAsync();

        await Expect(phone.EnteredName).ToHaveTextAsync("Ana");
        await Expect(phone.WinnerMessage).ToHaveCountAsync(0);
        Assert.AreEqual(before, await phone.Root.InnerHTMLAsync());
        Assert.AreEqual(phone.Page.Url, EntryPage.JoinUrl(host.SessionId));
    }

    // ---------------------------------------------------------------------------------------------

    private async Task<HostScreenPage> CreateAsync(string? name, bool keepDisconnectedEntrants = true, string look = Looks.Classic)
    {
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();
        return await form.CreateAsync(name, keepDisconnectedEntrants, look);
    }

    /// <summary>Another host tab, as soon as it shows the host screen.</summary>
    private async Task<HostScreenPage> OpenHostTabAsync(string sessionId)
    {
        var tab = await NewTabAsync();
        await new JoinPage(tab).OpenAsync(sessionId);
        var host = new HostScreenPage(tab);
        await Expect(host.Root).ToBeVisibleAsync();
        return host;
    }

    /// <summary>CAP-03-BR-09, BR-14: every tab's list shows these names in this order, and the count, within 2 seconds.</summary>
    private static async Task ExpectListAsync(HostScreenPage[] tabs, params string[] newestFirst)
    {
        foreach (var tab in tabs)
        {
            await Expect(tab.EntrantListNames).ToHaveTextAsync(newestFirst, new() { Timeout = WithinTwoSeconds });
            await Expect(tab.EntrantCount).ToHaveTextAsync(newestFirst.Length.ToString(System.Globalization.CultureInfo.InvariantCulture),
                new() { Timeout = WithinTwoSeconds });
        }
    }
}
