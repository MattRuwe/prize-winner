using System.Diagnostics;
using PickAName.E2ETests.Fixtures;
using PickAName.E2ETests.PageObjects;

namespace PickAName.E2ETests.Tests;

/// <summary>
/// CAP-05 Draw Winners on the host screen and the winner's phone (plan Phase 4). The test's own browser
/// is the host; another tab of it is another host tab; each phone is its own browser. The winner is read
/// from the overlay or the Development draw endpoint (plan A17), never assumed. The rules themselves
/// (the pick, the pool, the timers, the starfield mapping) are unit-tested; a test that draws again
/// waits for Show Winner to re-enable after the 2-second lockout (CAP-05-CFG-02). A new session opens in
/// the enlarged QR view, where Show Winner isn't offered (CAP-03-BR-14), so every test shrinks it first.
/// </summary>
[TestClass]
public class DrawWinnersTests : PlaywrightTestBase
{
    private const string HolidayParty = "Holiday Party 2026";

    /// <summary>CAP-05-BR-07, BR-09, BR-11, CAP-03-BR-09: 2 seconds, for the assertions that prove it.</summary>
    private const float WithinTwoSeconds = 2000;

    /// <summary>CAP-05-BR-09.</summary>
    private const string YouWon = "You are the winner!";

    /// <summary>CAP-05-WARN-01.</summary>
    private const string Warn01 = "Everyone has won once. The next draw includes everyone again.";

    // ---------------------------------------------------------------------------------------------
    // Show Winner and the reveal (CAP-05-UC-01)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_05_01_ShowWinnerIsDisabledUntilSomeoneEnters()
    {
        var host = await CreateAsync(HolidayParty);
        var second = await OpenSecondHostTabAsync(host.SessionId);

        foreach (var tab in new[] { host, second })
        {
            await Expect(tab.ShowWinner).ToHaveTextAsync("Show Winner");
            await Expect(tab.ShowWinner).ToBeDisabledAsync();
            await Expect(tab.EmptyState).ToBeVisibleAsync();
            // The UI table's empty state: no overlay and no notice before the first draw.
            await Expect(tab.WinnerOverlay).ToHaveTextAsync("");
            await Expect(tab.PoolResetNotice).ToHaveCountAsync(0);
        }

        Assert.AreEqual(0, (await TestApi.DrawStateAsync(host.SessionId))!.DrawNumber);

        await TestApi.AddEntrantAsync(host.SessionId, "Ana");

        foreach (var tab in new[] { host, second })
        {
            await Expect(tab.ShowWinner).ToBeEnabledAsync(new() { Timeout = WithinTwoSeconds });
        }
    }

    [TestMethod]
    public async Task AC_05_08_TheRevealCyclesThenLands()
    {
        var host = await CreateAsync(HolidayParty);
        await SeedAsync(host, "Ana", "Ben", "Cy");

        var sincePress = Stopwatch.StartNew();
        // While Revealing: no overlay, no winner highlighted, the starfield cycling (ShowWinnerAsync).
        await host.ShowWinnerAsync();
        var revealing = await TestApi.ExpectDrawAsync(host.SessionId, d => d.State == "Revealing", "Revealing");
        Assert.AreEqual(1, revealing.DrawNumber);
        Assert.IsNull(revealing.LandedWinnerEntrantId);

        var name = await host.WaitForLandingAsync();

        // CAP-05-CFG-01: 3 seconds from the press. The clock started before the click, so it can only
        // read more; the exact timing is unit-tested (RevealTests).
        Assert.IsGreaterThanOrEqualTo(2900L, sincePress.ElapsedMilliseconds, "Landed too early.");
        await host.ExpectWinnerAsync(name);
        Assert.IsFalse(await Page.EvaluateAsync<bool>("() => window.nameboard.isRevealing()"));
        var landed = await TestApi.ExpectDrawAsync(host.SessionId, d => d.LandedWinnerEntrantId is not null, "a landed winner");
        Assert.AreEqual(name, await TestApi.EntrantNameAsync(host.SessionId, landed.LandedWinnerEntrantId!));
        CollectionAssert.Contains(new[] { "Ana", "Ben", "Cy" }, name);
    }

    [TestMethod]
    public async Task AC_05_09_ShowWinnerIsDisabledDuringTheReveal()
    {
        var host = await CreateAsync(HolidayParty);
        var second = await OpenSecondHostTabAsync(host.SessionId);
        await SeedAsync(host, "Ana", "Ben");

        await host.ShowWinnerAsync();
        await second.ExpectRevealingAsync();

        await Expect(host.ShowWinner).ToBeDisabledAsync();
        await Expect(second.ShowWinner).ToBeDisabledAsync();
        Assert.AreEqual("Revealing", (await TestApi.DrawStateAsync(host.SessionId))!.State, "The reveal ended before the check.");
        // A press anyway: a disabled button sends nothing.
        await second.ShowWinner.ClickAsync(new() { Force = true });

        var name = await host.WaitForLandingAsync();
        await second.ExpectWinnerAsync(name);
        Assert.AreEqual(1, (await TestApi.DrawStateAsync(host.SessionId))!.DrawNumber);
        Assert.AreEqual(1, await TestApi.WinnerCountAsync(host.SessionId));
    }

    [TestMethod]
    public async Task AC_05_10_TwoTabsPressingTogetherMakeOneDraw()
    {
        var host = await CreateAsync(HolidayParty);
        var second = await OpenSecondHostTabAsync(host.SessionId);
        await SeedAsync(host, "Ana", "Ben", "Cy");
        await Expect(second.ShowWinner).ToBeEnabledAsync();
        await Expect(host.ShowWinner).ToBeEnabledAsync();

        // Force: without it Playwright waits for a button the other press has disabled, and presses it after the
        // landing, which is a second draw.
        await Task.WhenAll(host.ShowWinner.ClickAsync(new() { Force = true }), second.ShowWinner.ClickAsync(new() { Force = true }));

        var name = await host.WaitForLandingAsync();
        await host.ExpectWinnerAsync(name);
        await second.ExpectWinnerAsync(name);
        var draw = await TestApi.ExpectDrawAsync(host.SessionId, d => d.LandedWinnerEntrantId is not null, "a landed winner");
        Assert.AreEqual(1, draw.DrawNumber, "A second draw was made.");
        Assert.AreEqual(1, await TestApi.WinnerCountAsync(host.SessionId));
    }

    [TestMethod]
    public async Task AC_05_11_TheOtherTabRevealsWithinTwoSecondsAndLandsTheSame()
    {
        var host = await CreateAsync(HolidayParty);
        var second = await OpenSecondHostTabAsync(host.SessionId);
        await SeedAsync(host, "Ana", "Ben", "Cy");

        await host.ShowWinnerAsync();

        await second.ExpectRevealingAsync(WithinTwoSeconds);
        var name = await host.WaitForLandingAsync();
        await second.ExpectWinnerAsync(name, WithinTwoSeconds);
    }

    // Pre-build review Phase 4, M1: starfield calls made while a tab's connection is down are lost; when it
    // comes back the tab replays the draw from the current snapshot and shows the same winner.
    [TestMethod]
    public async Task AC_05_11_ATabThatLosesItsConnectionMidRevealLandsWhenItComesBack()
    {
        var connection = await CircuitConnection.InterceptAsync(Page);
        var host = await CreateAsync(HolidayParty);
        var second = await OpenSecondHostTabAsync(host.SessionId);
        await SeedAsync(host, "Ana", "Ben", "Cy");

        await host.ShowWinnerAsync();
        await connection.DropAsync();
        var warning = Page.GetByTestId("reconnect-message");
        await Expect(warning).ToBeVisibleAsync();
        var name = await second.WaitForLandingAsync();
        await TestApi.ExpectDrawAsync(host.SessionId, d => d.LandedWinnerEntrantId is not null, "a landed winner");

        await connection.RestoreAsync();

        await Expect(warning).ToBeHiddenAsync();
        await host.ExpectWinnerAsync(name);
    }

    [TestMethod]
    public async Task AC_05_12_ATabOpenedMidRevealLandsWithTheOthers()
    {
        var host = await CreateAsync(HolidayParty);
        await SeedAsync(host, "Ana", "Ben", "Cy");

        await host.ShowWinnerAsync();
        var mid = await OpenHostTabAsync(host.SessionId);

        // Pre-build review Phase 4, m1: the new tab shows the reveal before the landing. A tab that took
        // longer than the 3-second reveal to open would show Ready here and fail.
        await mid.ExpectRevealingAsync();
        var name = await host.WaitForLandingAsync();
        await mid.ExpectWinnerAsync(name, WithinTwoSeconds);

        // After the landing, a refresh shows the overlay for that winner.
        await mid.Page.ReloadAsync();
        await Expect(mid.Root).ToBeVisibleAsync();
        await mid.ExpectWinnerAsync(name);
    }

    [TestMethod]
    public async Task AC_05_13_ANewDrawReplacesTheOverlay()
    {
        var host = await CreateAsync(HolidayParty);
        await SeedAsync(host, "Ana", "Ben", "Cy");
        var first = await DrawAndLandAsync(host);
        await host.ExpectWinnerAsync(first);

        // The overlay and the highlight clear as the new reveal starts (ShowWinnerAsync checks both).
        await host.ShowWinnerAsync();
        var second = await host.WaitForLandingAsync();

        await host.ExpectWinnerAsync(second);
        // CAP-05-CALC-01: round 1, so the first winner can't win again.
        Assert.AreNotEqual(first, second);
        Assert.AreEqual(2, (await TestApi.DrawStateAsync(host.SessionId))!.DrawNumber);
    }

    [TestMethod]
    public async Task AC_05_21_AJoinDuringTheRevealKeepsTheWinnerAndTheHighlight()
    {
        var host = await CreateAsync(HolidayParty);
        await SeedAsync(host, "Ana", "Ben", "Cy");

        await host.ShowWinnerAsync();
        var revealing = await TestApi.ExpectDrawAsync(host.SessionId, d => d.RevealingEntrantId is not null, "a reveal");
        var fixedAtThePress = await TestApi.EntrantNameAsync(host.SessionId, revealing.RevealingEntrantId!);
        await TestApi.AddEntrantAsync(host.SessionId, "Dee");
        Assert.AreEqual("Revealing", (await TestApi.DrawStateAsync(host.SessionId))!.State, "The reveal ended before Dee entered.");

        // AC-05-21: the reveal still lands on the winner fixed at the press. Ana, Ben and Cy have every place and the board
        // holds still in a reveal, so Dee joins the starfield within 2 seconds of the landing (CAP-07-BR-07).
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => window.nameboard.places().every(p => p.name !== null)"), "There was a free place.");
        var shown = host.WaitForStarfieldNameAsync("Dee", 15000);
        Assert.AreEqual(fixedAtThePress, await host.WaitForLandingAsync());
        await shown.WaitAsync(TimeSpan.FromMilliseconds(WithinTwoSeconds));
        await host.ExpectWinnerAsync(fixedAtThePress);

        // Pre-build review Phase 4, M2: a join after the landing leaves the winner highlighted.
        await TestApi.AddEntrantAsync(host.SessionId, "Eve");
        await host.WaitForStarfieldNameAsync("Eve", 15000);
        Assert.AreEqual(fixedAtThePress, await Page.EvaluateAsync<string?>("() => window.nameboard.currentWinner()"));
    }

    // ---------------------------------------------------------------------------------------------
    // The winner's phone (CAP-05-UC-02, BR-09)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_05_14_OnlyTheWinnersPhoneShowsTheWinAndOnlyAfterTheLanding()
    {
        var host = await CreateAsync(HolidayParty);
        var ana = await EnterOnPhoneAsync(host.SessionId, "Ana");
        var ben = await EnterOnPhoneAsync(host.SessionId, "Ben");
        await Expect(host.EntrantCount).ToHaveTextAsync("2");

        await host.ShowWinnerAsync();

        // Not before the landing.
        await Expect(ana.WinnerMessage).ToHaveCountAsync(0);
        await Expect(ben.WinnerMessage).ToHaveCountAsync(0);
        Assert.AreEqual("Revealing", (await TestApi.DrawStateAsync(host.SessionId))!.State, "The reveal ended before the check.");

        var name = await host.WaitForLandingAsync();
        var (winner, other) = name == "Ana" ? (ana, ben) : (ben, ana);

        await Expect(winner.WinnerMessage).ToHaveTextAsync(YouWon, new() { Timeout = WithinTwoSeconds });
        await Expect(winner.EnteredName).ToHaveTextAsync(name);
        // Phones of entrants who haven't won show no change.
        await Expect(other.EnteredView).ToBeVisibleAsync();
        await Expect(other.WinnerMessage).ToHaveCountAsync(0);
        Assert.AreEqual(1, await TestApi.WinnerCountAsync(host.SessionId));
    }

    [TestMethod]
    public async Task AC_05_15_AWinnerKeepsTheMessageThroughLaterDrawsAndARefresh()
    {
        var host = await CreateAsync(HolidayParty);
        var phones = new Dictionary<string, EntryPage>
        {
            ["Ana"] = await EnterOnPhoneAsync(host.SessionId, "Ana"),
            ["Ben"] = await EnterOnPhoneAsync(host.SessionId, "Ben"),
        };

        var first = await DrawAndLandAsync(host);
        await Expect(phones[first].WinnerMessage).ToHaveTextAsync(YouWon);
        var second = await DrawAndLandAsync(host);
        Assert.AreNotEqual(first, second, "Round 1: the first winner can't win again.");
        // Draw 3 starts round 2 (CAP-05-BR-04).
        await DrawAndLandAsync(host);
        var draw = await TestApi.ExpectDrawAsync(host.SessionId, d => d.LandedWinnerEntrantId is not null, "a landed winner");
        Assert.AreEqual(3, draw.DrawNumber);
        Assert.AreEqual(2, draw.PoolRound);

        await Expect(phones[first].WinnerMessage).ToHaveTextAsync(YouWon);
        await Expect(phones[second].WinnerMessage).ToHaveTextAsync(YouWon);

        await phones[first].Page.ReloadAsync();
        await Expect(phones[first].EnteredName).ToHaveTextAsync(first);
        await Expect(phones[first].WinnerMessage).ToHaveTextAsync(YouWon);
    }

    [TestMethod]
    public async Task AC_05_07_AKeptDisconnectedWinnerSeesTheWinOnReturn()
    {
        var host = await CreateAsync(HolidayParty);
        var sam = await EnterOnPhoneAsync(host.SessionId, "Sam");
        await TestApi.ExpectEntrantConnectedAsync(host.SessionId, "Sam", true);
        await sam.Page.CloseAsync();
        await TestApi.ExpectEntrantConnectedAsync(host.SessionId, "Sam", false);

        // The only entrant, disconnected and kept (the default), is drawn (CAP-05-BR-02).
        Assert.AreEqual("Sam", await DrawAndLandAsync(host));

        var back = new EntryPage(await NewPhoneTabAsync(sam.Page));
        await back.OpenAsync(host.SessionId);
        await Expect(back.EnteredName).ToHaveTextAsync("Sam");
        await Expect(back.WinnerMessage).ToHaveTextAsync(YouWon);
    }

    // ---------------------------------------------------------------------------------------------
    // The pool-reset notice (CAP-05-BR-04, BR-05)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_05_05_06_27_ThePoolResetNoticeShowsAndClears()
    {
        var host = await CreateAsync(HolidayParty);
        await SeedAsync(host, "Ana");

        // AC-05-27: a single entrant wins every draw; the notice shows after each landing.
        Assert.AreEqual("Ana", await DrawAndLandAsync(host));
        await Expect(host.PoolResetNotice).ToHaveTextAsync(Warn01);
        var draw = (await TestApi.DrawStateAsync(host.SessionId))!;
        Assert.AreEqual((1, 1), (draw.DrawNumber, draw.PoolRound));

        // AC-05-05: drawing clears the notice as the reveal starts, and starts round 2.
        await Expect(host.ShowWinner).ToBeEnabledAsync();
        await host.ShowWinnerAsync();
        await Expect(host.PoolResetNotice).ToHaveCountAsync(0);
        Assert.AreEqual("Ana", await host.WaitForLandingAsync());
        await Expect(host.PoolResetNotice).ToHaveTextAsync(Warn01);
        draw = (await TestApi.DrawStateAsync(host.SessionId))!;
        Assert.AreEqual((2, 2), (draw.DrawNumber, draw.PoolRound));

        // AC-05-06: a new entrant clears it within 2 seconds, and the next draw picks them.
        await TestApi.AddEntrantAsync(host.SessionId, "Ben");
        await Expect(host.PoolResetNotice).ToHaveCountAsync(0, new() { Timeout = WithinTwoSeconds });
        Assert.AreEqual("Ben", await DrawAndLandAsync(host));
        await Expect(host.PoolResetNotice).ToHaveTextAsync(Warn01);
    }

    // ---------------------------------------------------------------------------------------------
    // The end and removals (CAP-05-BR-10, BR-11)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_05_16_ExpiryDuringTheRevealNeverLands()
    {
        var host = await CreateAsync(HolidayParty);
        var sessionId = host.SessionId;
        var second = await OpenSecondHostTabAsync(sessionId);
        var ana = await EnterOnPhoneAsync(sessionId, "Ana");

        await host.ShowWinnerAsync();
        await TestApi.ExpireAsync(sessionId);

        await Expect(Page).ToHaveURLAsync($"{BaseUrl}/");
        await Expect(second.Page).ToHaveURLAsync($"{BaseUrl}/");
        await Expect(ana.SessionEnded).ToBeVisibleAsync();
        await Expect(ana.Page.GetByTestId("winner-message")).ToHaveCountAsync(0);
        Assert.IsNull(await TestApi.DrawStateAsync(sessionId), "The session is still live.");
    }

    [TestMethod]
    public async Task AC_05_17_RemovingTheShownWinnerClearsTheOverlay()
    {
        var (host, samId) = await KeepOffSessionWithSamDisconnectedAsync();

        // CAP-05-CALC-01: at most two draws in round 1 reach Sam.
        var winner = await DrawAndLandAsync(host);
        if (winner != "Sam")
        {
            winner = await DrawAndLandAsync(host);
        }

        Assert.AreEqual("Sam", winner);
        var shown = (await TestApi.DrawStateAsync(host.SessionId))!;
        Assert.AreEqual(samId, shown.LandedWinnerEntrantId);
        await host.ExpectWinnerAsync("Sam");

        Assert.AreEqual(1, await TestApi.RemoveDisconnectedAsync(host.SessionId));

        await host.ExpectNoWinnerAsync(WithinTwoSeconds);
        await Expect(host.ShowWinner).ToBeEnabledAsync(new() { Timeout = WithinTwoSeconds });
        var after = (await TestApi.DrawStateAsync(host.SessionId))!;
        Assert.IsNull(after.LandedWinnerEntrantId);
        Assert.AreEqual(shown.DrawNumber, after.DrawNumber, "Another winner was drawn.");
    }

    [TestMethod]
    public async Task AC_05_18_RemovingTheRevealingWinnerStopsTheReveal()
    {
        var (host, samId) = await KeepOffSessionWithSamDisconnectedAsync();

        // CAP-05-CALC-01: at most two draws in round 1 reveal Sam.
        TestApi.DrawRow revealing = null!;
        for (var draw = 0; draw < 2; draw++)
        {
            await Expect(host.ShowWinner).ToBeEnabledAsync();
            await host.ShowWinnerAsync();
            revealing = await TestApi.ExpectDrawAsync(host.SessionId, d => d.RevealingEntrantId is not null, "a reveal");
            if (revealing.RevealingEntrantId == samId)
            {
                break;
            }

            await host.WaitForLandingAsync();
        }

        Assert.AreEqual(samId, revealing.RevealingEntrantId);

        Assert.AreEqual(1, await TestApi.RemoveDisconnectedAsync(host.SessionId));

        await Page.WaitForFunctionAsync("() => !window.nameboard.isRevealing()", null, new() { Timeout = WithinTwoSeconds });
        await Expect(host.ShowWinner).ToBeEnabledAsync(new() { Timeout = WithinTwoSeconds });
        await Expect(host.Root).ToHaveAttributeAsync("data-draw-state", "Ready");
        await host.ExpectNoWinnerAsync();
        var after = (await TestApi.DrawStateAsync(host.SessionId))!;
        Assert.AreEqual(("Ready", (string?)null, (string?)null), (after.State, after.LandedWinnerEntrantId, after.RevealingEntrantId));
        CollectionAssert.AreEqual(new[] { "Ana" }, (await TestApi.EntrantNamesAsync(host.SessionId)).ToArray());
    }

    // ---------------------------------------------------------------------------------------------
    // Connection loss, flashing, the lockout, names as text, every width
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_05_23_ShowWinnerWithTheConnectionDownShowsWarn05()
    {
        var connection = await CircuitConnection.InterceptAsync(Page);
        var host = await CreateAsync(HolidayParty);
        await SeedAsync(host, "Ana");
        await Expect(host.ShowWinner).ToBeEnabledAsync();

        await connection.DropAsync();
        var warning = Page.GetByTestId("reconnect-message");
        await Expect(warning).ToBeVisibleAsync();
        // The dialog is modal (showModal), so the click may not even land; force it to try.
        await host.ShowWinner.ClickAsync(new() { Force = true });

        await Expect(warning).ToBeVisibleAsync();
        Assert.AreEqual(0, (await TestApi.DrawStateAsync(host.SessionId))!.DrawNumber, "A draw was made.");
        Assert.AreEqual(0, await TestApi.WinnerCountAsync(host.SessionId));
    }

    [TestMethod]
    public async Task AC_05_26_TheRevealNeverChangesFasterThanThreeTimesASecond()
    {
        var host = await CreateAsync(HolidayParty);
        await host.WaitForStarfieldRunningAsync();
        await TestApi.AddEntrantsAsync(host.SessionId, 10);
        await host.WaitForStarfieldNameAsync("Entrant 10", 15000);

        await host.ShowWinnerAsync();
        var mid = await OpenHostTabAsync(host.SessionId);
        // Pre-build review Phase 4, m1: the tab opened mid-reveal plays the remainder.
        await mid.ExpectRevealingAsync();
        var name = await host.WaitForLandingAsync();
        await host.ExpectWinnerAsync(name);
        await mid.ExpectWinnerAsync(name);

        // NF-ACC-02: under three changes a second means no two within 1000 / 3 = 333.3 ms.
        foreach (var (tab, least) in new[] { (host, 3), (mid, 1) })
        {
            var changes = await tab.HighlightChangesAsync();
            Assert.IsGreaterThanOrEqualTo(least, changes.Length, $"Highlight changes: {string.Join(", ", changes)}");
            for (var i = 1; i < changes.Length; i++)
            {
                Assert.IsGreaterThanOrEqualTo(334.0, changes[i] - changes[i - 1], $"Highlight changes: {string.Join(", ", changes)}");
            }
        }
    }

    [TestMethod]
    public async Task AC_05_29_ShowWinnerWaitsTwoSecondsAfterALanding()
    {
        var host = await CreateAsync(HolidayParty);
        var second = await OpenSecondHostTabAsync(host.SessionId);
        await SeedAsync(host, "Ana", "Ben");

        await host.ShowWinnerAsync();
        await host.WaitForLandingAsync();

        await Expect(host.ShowWinner).ToBeDisabledAsync();
        await Expect(second.ShowWinner).ToBeDisabledAsync();
        var locked = await TestApi.ExpectDrawAsync(host.SessionId, d => d.State == "Locked", "the lockout");
        Assert.IsFalse(locked.CanDraw);
        // Both read at one instant: the lockout ends 2,000 ms after the landing (whole ms, rounded down).
        var lockoutLength = locked.MsSinceLanding!.Value + locked.LockoutRemainingMs!.Value;
        Assert.IsTrue(lockoutLength is 1999 or 2000, $"The lockout lasts {lockoutLength} ms.");

        await Expect(host.ShowWinner).ToBeEnabledAsync();
        await Expect(second.ShowWinner).ToBeEnabledAsync();
        var ready = await TestApi.ExpectDrawAsync(host.SessionId, d => d.State == "Ready" && d.CanDraw, "the lockout over");
        Assert.IsGreaterThanOrEqualTo(2000L, ready.MsSinceLanding!.Value);
        Assert.AreEqual(1, ready.DrawNumber);
    }

    [TestMethod]
    public async Task AC_04_29_MarkupInAWinnersNameIsShownAsText()
    {
        const string markup = "<b>Sam</b>";
        var host = await CreateAsync(HolidayParty);
        await SeedAsync(host, markup);

        await host.ShowWinnerAsync();

        await host.ExpectWinnerAsync(markup);
        await Expect(host.WinnerName).ToHaveTextAsync(markup);
        await Expect(host.WinnerOverlay.Locator("b")).ToHaveCountAsync(0);
    }

    [TestMethod]
    [DataRow(375)]
    [DataRow(768)]
    [DataRow(1024)]
    [DataRow(1280)]
    [DataRow(1920)]
    public async Task DrawControlsFitEveryWidth(int width)
    {
        await Page.SetViewportSizeAsync(width, 900);
        var host = await CreateAsync(HolidayParty);
        // At the narrowest the board is below the fold, and shows no name until the page is scrolled to it.
        await TestApi.AddEntrantAsync(host.SessionId, "Alexandria Montgomery-Smythe");
        await Page.WaitForFunctionAsync("() => window.nameboard.allNames().length === 1");

        await DrawAndLandAsync(host);

        await ExpectReachableAsync(host.ShowWinner);
        await ExpectReachableAsync(host.PoolResetNotice);
        await Expect(host.WinnerOverlay).ToBeVisibleAsync();
        await Expect(host.WinnerOverlay).ToBeInViewportAsync(new() { Ratio = 1 });
        await ExpectNoHorizontalScrollAsync(Page);
    }

    // ---------------------------------------------------------------------------------------------

    private async Task<HostScreenPage> CreateAsync(string? name, bool keepDisconnectedEntrants = true)
    {
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();
        var host = await form.CreateAsync(name, keepDisconnectedEntrants);
        await host.ShrinkQrAsync();
        await host.WaitForStarfieldRunningAsync();
        return host;
    }

    /// <summary>Another host tab, waited until its starfield runs.</summary>
    private async Task<HostScreenPage> OpenSecondHostTabAsync(string sessionId)
    {
        var host = await OpenHostTabAsync(sessionId);
        await host.WaitForStarfieldRunningAsync();
        return host;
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

    /// <summary>Seeded entrants (plan A17), waited until the host's starfield shows the last one.</summary>
    private static async Task SeedAsync(HostScreenPage host, params string[] names)
    {
        foreach (var name in names)
        {
            await TestApi.AddEntrantAsync(host.SessionId, name);
        }

        await host.WaitForStarfieldNameAsync(names[^1], 15000);
    }

    /// <summary>A phone that enters through the form (CAP-04-UC-01).</summary>
    private async Task<EntryPage> EnterOnPhoneAsync(string sessionId, string name)
    {
        var phone = new EntryPage(await NewPhoneAsync());
        await phone.OpenFormAsync(sessionId);
        await phone.EnterAsync(name);
        return phone;
    }

    /// <summary>Waits out any lockout, presses Show Winner and returns the landed winner's name.</summary>
    private static async Task<string> DrawAndLandAsync(HostScreenPage host)
    {
        await Expect(host.ShowWinner).ToBeEnabledAsync();
        await host.ShowWinnerAsync();
        var name = await host.WaitForLandingAsync();
        await host.ExpectWinnerAsync(name);
        return name;
    }

    /// <summary>
    /// A session that doesn't keep disconnected entrants, Ana's phone open and Sam's closed, and the
    /// session endpoint showing Sam disconnected (plan Phase 4). Returns Sam's entrant id.
    /// </summary>
    private async Task<(HostScreenPage Host, string SamId)> KeepOffSessionWithSamDisconnectedAsync()
    {
        var host = await CreateAsync(HolidayParty, keepDisconnectedEntrants: false);
        await EnterOnPhoneAsync(host.SessionId, "Ana");
        var sam = await EnterOnPhoneAsync(host.SessionId, "Sam");
        await TestApi.ExpectEntrantConnectedAsync(host.SessionId, "Sam", true);
        await sam.Page.CloseAsync();
        await TestApi.ExpectEntrantConnectedAsync(host.SessionId, "Sam", false);
        var samId = (await TestApi.EntrantsAsync(host.SessionId))!.Single(r => r.Name == "Sam").EntrantId;
        return (host, samId);
    }

    private static async Task ExpectReachableAsync(ILocator locator)
    {
        await Expect(locator).ToBeVisibleAsync();
        await locator.ScrollIntoViewIfNeededAsync();
        await Expect(locator).ToBeInViewportAsync();
    }

    private static Task ExpectNoHorizontalScrollAsync(IPage page) =>
        page.WaitForFunctionAsync(
            "() => document.documentElement.scrollWidth <= document.documentElement.clientWidth");
}
