using System.Text.RegularExpressions;
using PickAName.E2ETests.Fixtures;
using PickAName.E2ETests.PageObjects;

namespace PickAName.E2ETests.Tests;

/// <summary>
/// CAP-03 Host a Raffle Session, through the screens (plan Phase 3). Another tab is a second page in
/// the test's browser; another device is a second browser context; entrants come from the test
/// endpoint. The rules themselves are unit-tested.
/// </summary>
[TestClass]
public partial class HostSessionTests : PlaywrightTestBase
{
    private const string HolidayParty = "Holiday Party 2026";

    /// <summary>BR-09's 2 seconds, for the assertions that prove it.</summary>
    private const float WithinTwoSeconds = 2000;

    [GeneratedRegex(@"/join/[A-Za-z0-9]{12}$")]
    private static partial Regex JoinLinkShape();

    // ---------------------------------------------------------------------------------------------
    // Create (CAP-03-UC-01)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_03_01_CreatingANamedSessionShowsTheHostScreen()
    {
        var home = new HomePage(Page);
        await home.OpenInteractiveAsync();
        await home.GetStarted.ClickAsync();
        var form = new CreateSessionPage(Page);
        await form.WaitInteractiveAsync();
        // CAP-03-BR-02: the setting starts on.
        await Expect(form.KeepSwitch).ToBeCheckedAsync();

        var host = await form.CreateAsync(HolidayParty);

        await Expect(host.SessionName).ToHaveTextAsync(HolidayParty);
        await Expect(host.QrCode).ToBeVisibleAsync();
        await Expect(host.QrCode).ToHaveAttributeAsync("src", new Regex("^data:image/png;base64,"));
        var link = await host.JoinLinkTextAsync();
        StringAssert.Matches(link, JoinLinkShape());
        Assert.IsTrue(link.EndsWith("/join/" + host.SessionId, StringComparison.Ordinal), link);
        await host.JoinCodeTextAsync();
        await Expect(host.EmptyState).ToBeVisibleAsync();
        await Expect(host.EntrantCount).ToHaveTextAsync("0");
        Assert.IsTrue(await TestApi.KeepDisconnectedEntrantsAsync(host.SessionId), "keepDisconnectedEntrants should be on.");
        Assert.AreEqual(1, await TestApi.LiveSessionCountAsync());
        await host.WaitForStarfieldRunningAsync();
    }

    [TestMethod]
    public async Task AC_03_02_ABlankNameShowsNoNameLine()
    {
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();

        var host = await form.CreateAsync("   ");

        await Expect(host.EntrantCount).ToHaveTextAsync("0");
        await Expect(host.SessionName).ToHaveCountAsync(0);
        Assert.AreEqual(1, await TestApi.LiveSessionCountAsync());
    }

    [TestMethod]
    public async Task AC_03_04_ALongNameIsRefusedBesideTheFieldAndKept()
    {
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();
        var sixtyOne = new string('a', 61);

        await form.SubmitExpectingRefusalAsync(sixtyOne);

        // CAP-03-WARN-01 with the configured CAP-03-CFG-03 (60).
        await Expect(form.NameError).ToHaveTextAsync("Session names can be up to 60 characters.");
        await Expect(form.NameInput).ToHaveValueAsync(sixtyOne);
        await Expect(Page).ToHaveURLAsync($"{BaseUrl}/new");
        await Expect(form.CreateButton).ToBeEnabledAsync();
        Assert.AreEqual(0, await TestApi.LiveSessionCountAsync());
    }

    [TestMethod]
    public async Task AC_03_05_TheKeepSettingHasNoControlOnTheHostScreen()
    {
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();

        var host = await form.CreateAsync(HolidayParty, keepDisconnectedEntrants: false);

        Assert.IsFalse(await TestApi.KeepDisconnectedEntrantsAsync(host.SessionId), "keepDisconnectedEntrants should be off.");
        // CAP-03-BR-02: nothing on the host screen changes it.
        await Expect(Page.GetByRole(AriaRole.Checkbox)).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Switch)).ToHaveCountAsync(0);
        await Expect(Page.GetByText("Keep entrants who disconnect")).ToHaveCountAsync(0);
    }

    // Plan A5: the first request's prerender carries the issued credential into the circuit.
    [TestMethod]
    public async Task AFirstTimeBrowserCreatesWithoutAReload()
    {
        var loads = 0;
        Page.Load += (_, _) => loads++;
        var home = new HomePage(Page);
        await home.OpenInteractiveAsync();
        await home.GetStarted.ClickAsync();
        var form = new CreateSessionPage(Page);
        await form.WaitInteractiveAsync();

        var host = await form.CreateAsync(HolidayParty);

        Assert.AreEqual(1, loads, "The page reloaded on the way to the host screen.");
        var code = await host.JoinCodeTextAsync();
        await Page.ReloadAsync();
        await Expect(host.Root).ToBeVisibleAsync();
        await Expect(host.JoinCode).ToHaveTextAsync(code);
    }

    // Pre-build review Phase 3, M1: a circuit that started on a not-found page has no credential; the
    // home page reloads itself and the browser can still create.
    [TestMethod]
    public async Task ABrowserThatStartedOnANotFoundPageCanCreate()
    {
        await Page.GotoAsync($"{BaseUrl}/no-such-page");
        await Page.GetByRole(AriaRole.Link, new() { Name = "Go home" }).ClickAsync();
        var home = new HomePage(Page);
        await home.WaitInteractiveAsync();
        await home.GetStarted.ClickAsync();
        var form = new CreateSessionPage(Page);
        await form.WaitInteractiveAsync();

        var host = await form.CreateAsync(HolidayParty);

        await Expect(host.SessionName).ToHaveTextAsync(HolidayParty);
        Assert.AreEqual(1, await TestApi.LiveSessionCountAsync());
    }

    // ---------------------------------------------------------------------------------------------
    // Return (CAP-03-UC-02)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_03_06_RefreshReturnsTheSameHostScreenAndEntrants()
    {
        var host = await CreateAsync(HolidayParty);
        var code = await host.JoinCodeTextAsync();
        await TestApi.AddEntrantAsync(host.SessionId, "Ana");
        await TestApi.AddEntrantAsync(host.SessionId, "Ben");
        await Expect(host.EntrantCount).ToHaveTextAsync("2");

        await Page.ReloadAsync();

        await Expect(host.Root).ToBeVisibleAsync();
        await Expect(host.JoinCode).ToHaveTextAsync(code);
        await Expect(host.SessionName).ToHaveTextAsync(HolidayParty);
        await Expect(host.EntrantCount).ToHaveTextAsync("2");
        await Expect(host.EmptyState).ToHaveCountAsync(0);
        await host.WaitForStarfieldNameAsync("Ana", 15000);
        await host.WaitForStarfieldNameAsync("Ben", 15000);
        Assert.AreEqual(1, await TestApi.LiveSessionCountAsync());
    }

    [TestMethod]
    public async Task AC_03_07_ASecondTabShowsTheHostScreenAndAnEntrantAppearsInBothWithinTwoSeconds()
    {
        var first = await CreateAsync(HolidayParty);
        var sessionId = first.SessionId;

        // A second tab from the join link.
        var secondTab = await NewTabAsync();
        await new JoinPage(secondTab).OpenAsync(sessionId);
        var second = new HostScreenPage(secondTab);
        await Expect(second.Root).ToBeVisibleAsync();

        // A third through home and Return to my session.
        var thirdTab = await NewTabAsync();
        var home = new HomePage(thirdTab);
        await home.OpenInteractiveAsync();
        await home.ReturnToSession.ClickAsync();
        var third = new HostScreenPage(thirdTab);
        await Expect(third.Root).ToBeVisibleAsync();
        foreach (var tab in new[] { first, second, third })
        {
            await Expect(tab.EntrantCount).ToHaveTextAsync("0");
            await tab.WaitForStarfieldRunningAsync();
        }

        await TestApi.AddEntrantAsync(sessionId, "Cleo");

        // CAP-03-BR-09: within 2 seconds in every host tab.
        foreach (var tab in new[] { first, second, third })
        {
            await Expect(tab.EntrantCount).ToHaveTextAsync("1", new() { Timeout = WithinTwoSeconds });
        }

        await second.WaitForStarfieldNameAsync("Cleo", WithinTwoSeconds);
        await third.WaitForStarfieldNameAsync("Cleo", WithinTwoSeconds);
    }

    [TestMethod]
    public async Task AC_03_08_TheHostOpeningTheJoinLinkSeesTheHostScreen()
    {
        var host = await CreateAsync(HolidayParty);
        var join = new JoinPage(Page);

        await join.OpenAsync(host.SessionId);

        // CAP-03-BR-12: the host is never offered entry.
        await Expect(join.HostScreen).ToBeVisibleAsync();
        await Expect(join.EntryForm).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AC_03_09_AnotherBrowserSeesNoHostControls()
    {
        var host = await CreateAsync(HolidayParty);
        var other = new JoinPage(await NewDeviceAsync());

        await other.OpenAsync(host.SessionId);

        // CAP-03-BR-03: the entrant experience (CAP-04's entry form), with the session's name.
        await Expect(other.EntryForm).ToBeVisibleAsync();
        await Expect(other.EntrantSessionName).ToHaveTextAsync($"Session: {HolidayParty}");
        await Expect(other.HostScreen).ToHaveCountAsync(0);
        await Expect(other.HostControls).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AC_03_12_HomeWhileHostingOffersReturnOrReplace()
    {
        await CreateAsync(HolidayParty);
        var home = new HomePage(Page);

        await home.OpenInteractiveAsync();

        await Expect(home.AlreadyHostingMessage).ToHaveTextAsync($"You already have a session running: {HolidayParty}.");
        await Expect(home.ReturnToSession).ToBeVisibleAsync();
        await Expect(home.EndAndStartNew).ToBeVisibleAsync();
        await Expect(home.GetStarted).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId("host-screen")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AC_03_14_ReturnShowsTheExistingHostScreen()
    {
        var host = await CreateAsync(HolidayParty);
        var code = await host.JoinCodeTextAsync();
        await TestApi.AddEntrantAsync(host.SessionId, "Ana");
        await Expect(host.EntrantCount).ToHaveTextAsync("1");
        var home = new HomePage(Page);
        await home.OpenInteractiveAsync();

        await home.ReturnToSession.ClickAsync();

        await Expect(host.Root).ToBeVisibleAsync();
        await Expect(host.JoinCode).ToHaveTextAsync(code);
        await Expect(host.SessionName).ToHaveTextAsync(HolidayParty);
        await Expect(host.EntrantCount).ToHaveTextAsync("1");
        Assert.AreEqual(1, await TestApi.LiveSessionCountAsync());
    }

    // ---------------------------------------------------------------------------------------------
    // End (CAP-03-UC-03) and replace (UC-01 2.alt.1)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_03_10_EndingSendsHostTabsHomeAndShowsEndedElsewhere()
    {
        var first = await CreateAsync(HolidayParty);
        var sessionId = first.SessionId;
        var secondTab = await NewTabAsync();
        await new JoinPage(secondTab).OpenAsync(sessionId);
        await Expect(new HostScreenPage(secondTab).Root).ToBeVisibleAsync();
        var other = new JoinPage(await NewDeviceAsync());
        await other.OpenAsync(sessionId);
        await Expect(other.EntryForm).ToBeVisibleAsync();

        await first.OpenEndConfirmAsync();
        await first.EndConfirm.ClickAsync();

        // UC-03 step 6: every host tab goes home, with no WARN-04 (the host ended it).
        foreach (var tab in new[] { Page, secondTab })
        {
            var home = new HomePage(tab);
            await Expect(tab).ToHaveURLAsync($"{BaseUrl}/");
            await Expect(home.GetStarted).ToBeVisibleAsync();
            await home.WaitInteractiveAsync();
            await Expect(home.SessionEnded).ToHaveCountAsync(0);
        }

        // UC-03 step 5: the entrant sees WARN-04, and so does the link afterward.
        await Expect(other.SessionEnded).ToBeVisibleAsync();
        await other.OpenAsync(sessionId);
        await Expect(other.SessionEnded).ToBeVisibleAsync();
        await Expect(other.EntryForm).ToHaveCountAsync(0);
        Assert.AreEqual(0, await TestApi.LiveSessionCountAsync());
    }

    [TestMethod]
    public async Task AC_03_11_CancelLeavesTheSessionLive()
    {
        var host = await CreateAsync(HolidayParty);
        var code = await host.JoinCodeTextAsync();
        await TestApi.AddEntrantAsync(host.SessionId, "Ana");
        await Expect(host.EntrantCount).ToHaveTextAsync("1");

        await host.OpenEndConfirmAsync();
        await host.EndCancel.ClickAsync();

        await Expect(host.EndWarning).ToHaveCountAsync(0);
        await Expect(host.Root).ToBeVisibleAsync();
        await Expect(host.JoinCode).ToHaveTextAsync(code);
        await Expect(host.EntrantCount).ToHaveTextAsync("1");
        Assert.AreEqual(1, await TestApi.LiveSessionCountAsync());
        Assert.IsTrue(await TestApi.KeepDisconnectedEntrantsAsync(host.SessionId));
    }

    [TestMethod]
    public async Task AC_03_13_ReplacingEndsTheOldSessionForItsEntrants()
    {
        var old = await CreateAsync(HolidayParty);
        var oldId = old.SessionId;
        var other = new JoinPage(await NewDeviceAsync());
        await other.OpenAsync(oldId);
        await Expect(other.EntryForm).ToBeVisibleAsync();
        var home = new HomePage(Page);
        await home.OpenInteractiveAsync();

        await home.EndAndStartNew.ClickAsync();
        var form = new CreateSessionPage(Page);
        await form.WaitInteractiveAsync();
        var replacement = await form.CreateAsync("Team Lunch");

        await Expect(replacement.SessionName).ToHaveTextAsync("Team Lunch");
        Assert.AreNotEqual(oldId, replacement.SessionId, "AC-03-20: the new link must differ.");
        await Expect(other.SessionEnded).ToBeVisibleAsync();
        Assert.AreEqual(1, await TestApi.LiveSessionCountAsync());
        Assert.IsNull(await TestApi.KeepDisconnectedEntrantsAsync(oldId), "The old session is still live.");
    }

    [TestMethod]
    public async Task AC_03_25_BackingOutOfReplaceLeavesTheSessionLive()
    {
        var host = await CreateAsync(HolidayParty);
        var sessionId = host.SessionId;
        var other = new JoinPage(await NewDeviceAsync());
        await other.OpenAsync(sessionId);
        await Expect(other.EntryForm).ToBeVisibleAsync();
        var home = new HomePage(Page);
        await home.OpenInteractiveAsync();
        await home.EndAndStartNew.ClickAsync();
        var form = new CreateSessionPage(Page);
        await form.WaitInteractiveAsync();
        await form.FillAsync("Team Lunch");

        await Page.GoBackAsync();

        await Expect(Page).ToHaveURLAsync($"{BaseUrl}/");
        await home.WaitInteractiveAsync();
        await Expect(home.AlreadyHostingMessage).ToHaveTextAsync($"You already have a session running: {HolidayParty}.");
        await Expect(other.EntryForm).ToBeVisibleAsync();
        await Expect(other.SessionEnded).ToHaveCountAsync(0);
        await other.OpenAsync(sessionId);
        await Expect(other.EntryForm).ToBeVisibleAsync();
        Assert.AreEqual(1, await TestApi.LiveSessionCountAsync());
        Assert.IsTrue(await TestApi.KeepDisconnectedEntrantsAsync(sessionId));
    }

    [TestMethod]
    public async Task AC_03_26_ReplaceAfterAnotherTabCreatedShowsWarn03Again()
    {
        await CreateAsync(HolidayParty);
        var firstHome = new HomePage(Page);
        await firstHome.OpenInteractiveAsync();
        var secondTab = await NewTabAsync();
        var secondHome = new HomePage(secondTab);
        await secondHome.OpenInteractiveAsync();
        await Expect(secondHome.AlreadyHosting).ToBeVisibleAsync();

        // The first tab replaces the session.
        await firstHome.EndAndStartNew.ClickAsync();
        var firstForm = new CreateSessionPage(Page);
        await firstForm.WaitInteractiveAsync();
        var newer = await firstForm.CreateAsync("Newer Party");
        var newerId = newer.SessionId;

        // The second tab, still offering to replace the old one, creates nothing and ends nothing.
        await secondHome.EndAndStartNew.ClickAsync();
        var secondForm = new CreateSessionPage(secondTab);
        await secondForm.WaitInteractiveAsync();
        await secondForm.SubmitExpectingRefusalAsync("Typed In Tab Two");

        await Expect(secondForm.AlreadyHostingMessage).ToHaveTextAsync("You already have a session running: Newer Party.");
        await Expect(secondForm.NameInput).ToHaveValueAsync("Typed In Tab Two");
        await Expect(secondForm.AlreadyHosting.GetByTestId("return-to-session")).ToHaveAttributeAsync("href", $"/join/{newerId}");
        Assert.AreEqual(1, await TestApi.LiveSessionCountAsync());
        Assert.IsTrue(await TestApi.KeepDisconnectedEntrantsAsync(newerId));

        // The form opened at its own address while hosting does the same.
        var thirdTab = await NewTabAsync();
        var direct = new CreateSessionPage(thirdTab);
        await direct.OpenAsync();
        await direct.SubmitExpectingRefusalAsync("Typed Directly");
        await Expect(direct.AlreadyHostingMessage).ToHaveTextAsync("You already have a session running: Newer Party.");
        await Expect(direct.NameInput).ToHaveValueAsync("Typed Directly");
        Assert.AreEqual(1, await TestApi.LiveSessionCountAsync());
        await Expect(newer.Root).ToBeVisibleAsync();
    }

    // ---------------------------------------------------------------------------------------------
    // Expiry, restart and unknown links (CAP-03-UC-04, BR-07, BR-10)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_03_16_17_ExpiryShowsEndedToEntrantsAndTheReturningHost()
    {
        var host = await CreateAsync(HolidayParty);
        var sessionId = host.SessionId;
        var other = new JoinPage(await NewDeviceAsync());
        await other.OpenAsync(sessionId);
        await Expect(other.EntryForm).ToBeVisibleAsync();

        await TestApi.ExpireAsync(sessionId);

        // AC-03-16: the entrant sees WARN-04.
        await Expect(other.SessionEnded).ToBeVisibleAsync();
        // AC-03-17: the host browser lands on home with WARN-04 above Let's Get Started.
        var home = new HomePage(Page);
        await Expect(Page).ToHaveURLAsync($"{BaseUrl}/");
        await Expect(home.SessionEnded).ToBeVisibleAsync();
        await Expect(home.GetStarted).ToBeVisibleAsync();
        await Expect(home.AlreadyHosting).ToHaveCountAsync(0);
        Assert.AreEqual(0, await TestApi.LiveSessionCountAsync());
    }

    [TestMethod]
    public async Task AC_03_18_AfterARestartTheHostAndOldLinkShowEnded()
    {
        var host = await CreateAsync(HolidayParty);
        var sessionId = host.SessionId;
        var other = new JoinPage(await NewDeviceAsync());
        await other.OpenAsync(sessionId);
        await Expect(other.EntryForm).ToBeVisibleAsync();

        // The reset stands in for the memory a restart loses (CAP-03-BR-10).
        await StackReset.ResetAsync();
        await Page.ReloadAsync();
        await other.OpenAsync(sessionId);

        var home = new HomePage(Page);
        await Expect(Page).ToHaveURLAsync($"{BaseUrl}/");
        await Expect(home.SessionEnded).ToBeVisibleAsync();
        await Expect(home.GetStarted).ToBeVisibleAsync();
        await Expect(other.SessionEnded).ToBeVisibleAsync();
        await Expect(other.EntryForm).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AC_03_19_AnUnknownLinkShowsEnded()
    {
        var join = new JoinPage(Page);

        foreach (var id in new[] { "k7Qm2xVt9LpR", "not-an-id" })
        {
            await join.OpenAsync(id);

            await Expect(join.SessionEnded).ToBeVisibleAsync();
            await Expect(join.EntryForm).ToHaveCountAsync(0);
            await Expect(join.HostScreen).ToHaveCountAsync(0);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Connection loss (CAP-03-WARN-05; plan A11) and circuit resume (pre-build review M2)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_03_22_CreateWithTheConnectionDownShowsCantReach()
    {
        var connection = await CircuitConnection.InterceptAsync(Page);
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();
        await form.FillAsync(HolidayParty);

        await connection.DropAsync();
        var warning = Page.GetByTestId("reconnect-message");
        await Expect(warning).ToBeVisibleAsync();
        // The dialog is modal (showModal), so the click may not even land; force it to try.
        await form.CreateButton.ClickAsync(new() { Force = true });

        await Expect(warning).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync($"{BaseUrl}/new");
        Assert.AreEqual(0, await TestApi.LiveSessionCountAsync());
    }

    [TestMethod]
    public async Task AC_03_23_EndWithTheConnectionDownKeepsTheSession()
    {
        var connection = await CircuitConnection.InterceptAsync(Page);
        var host = await CreateAsync(HolidayParty);
        var sessionId = host.SessionId;
        await host.OpenEndConfirmAsync();

        await connection.DropAsync();
        var warning = Page.GetByTestId("reconnect-message");
        await Expect(warning).ToBeVisibleAsync();
        await host.EndConfirm.ClickAsync(new() { Force = true });

        await Expect(warning).ToBeVisibleAsync();
        Assert.AreEqual(1, await TestApi.LiveSessionCountAsync());
        Assert.IsTrue(await TestApi.KeepDisconnectedEntrantsAsync(sessionId), "The session ended.");
    }

    // CAP-03-CFG-02: 500 names, the most a session takes, keep moving, over the moving stars and through a draw's jump to light
    // speed (warp-speed plan D2). 60 a second is 180 in 3 seconds; a busy machine draws fewer.
    [TestMethod]
    public async Task TheStarfieldKeepsMovingWithFiveHundredNames()
    {
        var host = await CreateAsync(HolidayParty);
        await TestApi.AddEntrantsAsync(host.SessionId, 500);
        await host.ShrinkQrAsync();
        await Page.WaitForFunctionAsync("() => window.nameboard.allNames().length === 500");

        var cruising = await FramesInThreeSecondsAsync();
        Assert.IsGreaterThanOrEqualTo(30, cruising, $"{cruising} frames in 3 seconds.");

        // CAP-05-CFG-01: the reveal is 3 seconds, so this is the jump and the landing.
        await host.ShowWinnerAsync();
        var jumping = await FramesInThreeSecondsAsync();
        Assert.IsGreaterThanOrEqualTo(30, jumping, $"{jumping} frames in the 3 seconds of a reveal.");
    }

    /// <summary>The frames the moving stars drew in 3 seconds.</summary>
    private Task<int> FramesInThreeSecondsAsync() => Page.EvaluateAsync<int>("""
        () => new Promise(done => {
          const before = window.nameboard.backdropFrames();
          setTimeout(() => done(window.nameboard.backdropFrames() - before), 3000);
        })
        """);

    // Pre-build review Phase 3, M2: a .NET 10 circuit pause and resume builds a new circuit; the tab is
    // still the host screen, with one name board, and live updates still arrive.
    [TestMethod]
    public async Task ACircuitResumeKeepsTheHostScreenWithOneStarfieldLoop()
    {
        var host = await CreateAsync(HolidayParty);
        await host.WaitForStarfieldRunningAsync();
        await TestApi.ExpectHostPresentAsync(host.SessionId, true);
        // The stars move only in the standard view, so there are two loops that could be left running.
        await host.ShrinkQrAsync();
        await Page.WaitForFunctionAsync("() => window.nameboard.backdropFrames() > 0");

        await Page.EvaluateAsync("() => Blazor.pauseCircuit()");
        var resumed = await Page.EvaluateAsync<bool>("() => Blazor.resumeCircuit()");

        Assert.IsTrue(resumed, "Blazor could not resume the circuit.");
        await Expect(host.Root).ToBeVisibleAsync();
        await Expect(host.SessionName).ToHaveTextAsync(HolidayParty);
        await host.WaitForStarfieldRunningAsync();
        await Page.WaitForFunctionAsync("() => window.nameboard.backdropFrames() > 0");
        // CAP-03-BR-05: the new circuit holds the session open again.
        await TestApi.ExpectHostPresentAsync(host.SessionId, true);
        await TestApi.AddEntrantAsync(host.SessionId, "Ana");
        await Expect(host.EntrantCount).ToHaveTextAsync("1");
        await host.WaitForStarfieldNameAsync("Ana", 15000);
        Assert.AreEqual(1, await Page.EvaluateAsync<int>("() => window.nameboard.loopCount()"));
    }

    // ---------------------------------------------------------------------------------------------
    // Every width (PR-UI-01, NF-ACC-01)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    [DataRow(375)]
    [DataRow(768)]
    [DataRow(1024)]
    [DataRow(1280)]
    [DataRow(1920)]
    public async Task HomeCreateFormAndHostScreenFitEveryWidth(int width)
    {
        await Page.SetViewportSizeAsync(width, 900);

        var home = new HomePage(Page);
        await home.OpenInteractiveAsync();
        await ExpectReachableAsync(home.JoinCodeInput);
        await ExpectReachableAsync(home.JoinButton);
        await ExpectReachableAsync(home.GetStarted);
        await ExpectNoHorizontalScrollAsync();

        await home.GetStarted.ClickAsync();
        var form = new CreateSessionPage(Page);
        await form.WaitInteractiveAsync();
        await ExpectReachableAsync(form.NameInput);
        await ExpectReachableAsync(form.KeepSwitch);
        await ExpectReachableAsync(form.CreateButton);
        await ExpectNoHorizontalScrollAsync();

        // CAP-03-BR-14: the enlarged QR view, as a new session opens, then the standard view.
        var host = await form.CreateAsync(HolidayParty);
        await host.ExpectEnlargedAsync();
        await ExpectReachableAsync(host.SessionName);
        await ExpectReachableAsync(host.QrCode);
        await ExpectReachableAsync(host.JoinInstructions);
        await ExpectReachableAsync(host.JoinCode);
        await ExpectReachableAsync(host.CopyLink);
        await ExpectReachableAsync(host.EntrantCount);
        await ExpectReachableAsync(host.ShrinkQr);
        await ExpectReachableAsync(host.EndSession);
        await ExpectNoHorizontalScrollAsync();

        await host.ShrinkQrAsync();
        await ExpectReachableAsync(host.SessionName);
        await ExpectReachableAsync(host.QrCode);
        await ExpectReachableAsync(host.JoinInstructions);
        await ExpectReachableAsync(host.JoinCode);
        await ExpectReachableAsync(host.CopyLink);
        await ExpectReachableAsync(host.EnlargeQr);
        await ExpectReachableAsync(host.EntrantCount);
        await ExpectReachableAsync(host.ShowWinner);
        await ExpectReachableAsync(host.EndSession);
        await ExpectNoHorizontalScrollAsync();

        await home.OpenInteractiveAsync();
        await ExpectReachableAsync(home.ReturnToSession);
        await ExpectReachableAsync(home.EndAndStartNew);
        await ExpectReachableAsync(home.JoinCodeInput);
        await ExpectReachableAsync(home.JoinButton);
        await ExpectNoHorizontalScrollAsync();
    }

    // ---------------------------------------------------------------------------------------------

    private async Task<HostScreenPage> CreateAsync(string? name)
    {
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();
        return await form.CreateAsync(name);
    }

    private static async Task ExpectReachableAsync(ILocator locator)
    {
        await Expect(locator).ToBeVisibleAsync();
        await locator.ScrollIntoViewIfNeededAsync();
        await Expect(locator).ToBeInViewportAsync();
    }

    private Task ExpectNoHorizontalScrollAsync() =>
        Page.WaitForFunctionAsync(
            "() => document.documentElement.scrollWidth <= document.documentElement.clientWidth");
}
