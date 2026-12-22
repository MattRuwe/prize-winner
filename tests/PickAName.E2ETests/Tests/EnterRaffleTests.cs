using PickAName.E2ETests.Fixtures;
using PickAName.E2ETests.PageObjects;

namespace PickAName.E2ETests.Tests;

/// <summary>
/// CAP-04 Enter a Raffle, through the phone's screens and the host screen (plan Phase 2). The test's own
/// browser is the host; each phone is its own browser (<see cref="PlaywrightTestBase.NewPhoneAsync"/>),
/// and another tab of a phone shares its cookies. Seeded entrants and the server's view of who is
/// connected come from the Development test endpoints (plan A17). The rules themselves (names, races,
/// timers, telemetry) are unit-tested.
/// </summary>
[TestClass]
public class EnterRaffleTests : PlaywrightTestBase
{
    private const string HolidayParty = "Holiday Party 2026";

    /// <summary>CAP-04-BR-11 (CAP-03-BR-09): 2 seconds, for the assertions that prove it.</summary>
    private const float WithinTwoSeconds = 2000;

    private const string Warn05TwoMinutes =
        "You were removed from the drawing because your phone was disconnected for more than 2 minutes. Enter your name to join again.";

    // ---------------------------------------------------------------------------------------------
    // The form and an entry (CAP-04-UC-01)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_04_01_02_TheFormShowsTheSessionNameWhenThereIsOne()
    {
        var named = await CreateAsync(HolidayParty);
        var phone = new EntryPage(await NewPhoneAsync());

        await phone.OpenFormAsync(named.SessionId);

        // AC-04-01.
        await Expect(phone.SessionName).ToHaveTextAsync($"Session: {HolidayParty}");
        await Expect(phone.Form.GetByText("Join a session by entering your name:")).ToBeVisibleAsync();
        await Expect(phone.Form.GetByLabel("Your name")).ToBeVisibleAsync();
        await Expect(phone.NameInput).ToHaveValueAsync("");
        await Expect(phone.JoinButton).ToHaveTextAsync("Join Session");

        // AC-04-02: a session with no name has no session line. A host hosts one session at a time
        // (CAP-03-BR-04), so the unnamed one comes from another browser.
        var otherHost = new CreateSessionPage(await NewDeviceAsync());
        await otherHost.OpenAsync();
        var unnamed = await otherHost.CreateAsync(null);
        await phone.OpenFormAsync(unnamed.SessionId);
        await Expect(phone.Form.GetByText("Join a session by entering your name:")).ToBeVisibleAsync();
        await Expect(phone.SessionName).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AC_04_03_AnEntryShowsOnThePhoneAndInEveryHostTabWithinTwoSeconds()
    {
        var first = await CreateAsync(HolidayParty);
        var second = await OpenSecondHostTabAsync(first.SessionId);
        await first.WaitForStarfieldRunningAsync();
        var phone = new EntryPage(await NewPhoneAsync());
        await phone.OpenFormAsync(first.SessionId);

        await phone.EnterAsync("Sam Lee");

        await Expect(phone.EnteredView.GetByText("You've been entered with the name:")).ToBeVisibleAsync();
        await Expect(phone.SessionName).ToHaveTextAsync($"Session: {HolidayParty}");
        // Plan A16: the submit is handled on the page; the browser never posts the form or moves.
        await Expect(phone.Page).ToHaveURLAsync(EntryPage.JoinUrl(first.SessionId));
        // CAP-04-BR-11: every host tab, within 2 seconds.
        foreach (var tab in new[] { first, second })
        {
            await Expect(tab.EntrantCount).ToHaveTextAsync("1", new() { Timeout = WithinTwoSeconds });
            await tab.WaitForStarfieldNameAsync("Sam Lee", WithinTwoSeconds);
        }

        CollectionAssert.AreEqual(new[] { "Sam Lee" }, (await TestApi.EntrantNamesAsync(first.SessionId)).ToArray());
    }

    [TestMethod]
    public async Task AC_04_05_06_07_RefusalsShowBesideTheFieldAndKeepTheText()
    {
        var host = await CreateAsync(HolidayParty);
        await TestApi.AddEntrantAsync(host.SessionId, "Sam");
        var phone = new EntryPage(await NewPhoneAsync());
        await phone.OpenFormAsync(host.SessionId);

        // AC-04-05: empty, then only spaces.
        await phone.SubmitExpectingRefusalAsync("");
        await Expect(phone.NameError).ToHaveTextAsync("Enter your name to join.");
        await phone.SubmitExpectingRefusalAsync("   ");
        await Expect(phone.NameError).ToHaveTextAsync("Enter your name to join.");
        await Expect(phone.NameInput).ToHaveValueAsync("   ");

        // AC-04-06: 31 accented letters, each one character.
        var thirtyOne = string.Concat(Enumerable.Repeat("é", 31));
        await phone.SubmitExpectingRefusalAsync(thirtyOne);
        await Expect(phone.NameError).ToHaveTextAsync("Names can be up to 30 characters.");
        await Expect(phone.NameInput).ToHaveValueAsync(thirtyOne);

        // AC-04-07: "Sam" is taken, in any letter case.
        await phone.SubmitExpectingRefusalAsync("sam");
        await Expect(phone.NameError).ToHaveTextAsync("Someone here is already using that name. Try adding an initial or a nickname.");
        await Expect(phone.NameInput).ToHaveValueAsync("sam");

        // PR-UI-04: still the form, no entry made, and the host still counts one.
        await Expect(phone.EnteredView).ToHaveCountAsync(0);
        await Expect(phone.EntryError).ToHaveCountAsync(0);
        await Expect(phone.Page).ToHaveURLAsync(EntryPage.JoinUrl(host.SessionId));
        await Expect(host.EntrantCount).ToHaveTextAsync("1");
        CollectionAssert.AreEqual(new[] { "Sam" }, (await TestApi.EntrantNamesAsync(host.SessionId)).ToArray());
    }

    [TestMethod]
    public async Task AC_04_15_AFullSessionShowsWarn04BesideTheButton()
    {
        var host = await CreateAsync(HolidayParty);
        await TestApi.AddEntrantsAsync(host.SessionId, 500);
        await Expect(host.EntrantCount).ToHaveTextAsync("500");
        var phone = new EntryPage(await NewPhoneAsync());
        await phone.OpenFormAsync(host.SessionId);

        await phone.SubmitExpectingRefusalAsync("Zed");

        await Expect(phone.EntryError).ToHaveTextAsync(
            "This session is full, so no more entries can be accepted. You can try again later in case a place opens up.");
        await Expect(phone.NameError).ToHaveCountAsync(0);
        await Expect(phone.NameInput).ToHaveValueAsync("Zed");
        await Expect(phone.EnteredView).ToHaveCountAsync(0);
        Assert.HasCount(500, await TestApi.EntrantNamesAsync(host.SessionId));
        await Expect(host.EntrantCount).ToHaveTextAsync("500");
    }

    // ---------------------------------------------------------------------------------------------
    // One entry per device, and returning to it (CAP-04-BR-03, UC-02)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_04_12_RefreshAndReopenReturnToTheEntry()
    {
        var host = await CreateAsync(HolidayParty);
        var phone = new EntryPage(await NewPhoneAsync());
        await phone.OpenFormAsync(host.SessionId);
        await phone.EnterAsync("Sam Lee");
        await Expect(host.EntrantCount).ToHaveTextAsync("1");

        await phone.Page.ReloadAsync();

        await Expect(phone.EnteredView).ToBeVisibleAsync();
        await Expect(phone.EnteredName).ToHaveTextAsync("Sam Lee");
        await Expect(phone.Form).ToHaveCountAsync(0);

        // The link again, in another tab of the same browser.
        var tab = new EntryPage(await NewPhoneTabAsync(phone.Page));
        await tab.OpenAsync(host.SessionId);
        await Expect(tab.EnteredView).ToBeVisibleAsync();
        await Expect(tab.EnteredName).ToHaveTextAsync("Sam Lee");
        await Expect(tab.Form).ToHaveCountAsync(0);

        await Expect(host.EntrantCount).ToHaveTextAsync("1");
        CollectionAssert.AreEqual(new[] { "Sam Lee" }, (await TestApi.EntrantNamesAsync(host.SessionId)).ToArray());
    }

    // Pre-build review Phase 2, M3: a .NET 10 circuit pause and resume (a new circuit), then a dropped
    // connection that comes back, each return to the entry. In this order: a circuit that has reconnected
    // can't be paused and resumed in Blazor 10 (resumeCircuit fails with "Invocation canceled due to the
    // underlying connection being closed", on the host screen too; docs/dev/ui-gotchas.md).
    [TestMethod]
    public async Task AC_04_12_AReconnectAndACircuitResumeKeepTheEntry()
    {
        var host = await CreateAsync(HolidayParty);
        var phonePage = await NewPhoneAsync();
        var connection = await CircuitConnection.InterceptAsync(phonePage);
        var phone = new EntryPage(phonePage);
        await phone.OpenFormAsync(host.SessionId);
        await phone.EnterAsync("Sam Lee");
        await TestApi.ExpectEntrantConnectedAsync(host.SessionId, "Sam Lee", true);

        // A circuit pause and resume.
        await phonePage.EvaluateAsync("() => Blazor.pauseCircuit()");
        var resumed = await phonePage.EvaluateAsync<bool>("() => Blazor.resumeCircuit()");

        Assert.IsTrue(resumed, "Blazor could not resume the circuit.");
        await TestApi.ExpectEntrantConnectedAsync(host.SessionId, "Sam Lee", true);
        await Expect(phone.EnteredView).ToBeVisibleAsync();
        await Expect(phone.EnteredName).ToHaveTextAsync("Sam Lee");
        await Expect(phone.Form).ToHaveCountAsync(0);
        await Expect(host.EntrantCount).ToHaveTextAsync("1");

        // A dropped connection that comes back.
        await connection.DropAsync();
        await TestApi.ExpectEntrantConnectedAsync(host.SessionId, "Sam Lee", false);
        await connection.RestoreAsync();

        await Expect(phone.ReconnectMessage).ToBeHiddenAsync();
        await TestApi.ExpectEntrantConnectedAsync(host.SessionId, "Sam Lee", true);
        await Expect(phone.EnteredName).ToHaveTextAsync("Sam Lee");
        await Expect(host.EntrantCount).ToHaveTextAsync("1");
        CollectionAssert.AreEqual(new[] { "Sam Lee" }, (await TestApi.EntrantNamesAsync(host.SessionId)).ToArray());
    }

    [TestMethod]
    public async Task AC_04_13_TwoTabsSubmittingMakeOneEntry()
    {
        var host = await CreateAsync(HolidayParty);
        var first = new EntryPage(await NewPhoneAsync());
        var second = new EntryPage(await NewPhoneTabAsync(first.Page));
        await first.OpenFormAsync(host.SessionId);
        await second.OpenFormAsync(host.SessionId);

        await first.EnterAsync("Sam");
        await second.FillAsync("Max");
        await second.JoinButton.ClickAsync();

        // UC-01 5.alt.1: the second submission shows the entry already made.
        await Expect(second.EnteredView).ToBeVisibleAsync();
        await Expect(second.EnteredName).ToHaveTextAsync("Sam");
        await Expect(host.EntrantCount).ToHaveTextAsync("1");
        CollectionAssert.AreEqual(new[] { "Sam" }, (await TestApi.EntrantNamesAsync(host.SessionId)).ToArray());
    }

    [TestMethod]
    public async Task AC_04_14_AnotherPhoneGetsTheForm()
    {
        var host = await CreateAsync(HolidayParty);
        var sams = new EntryPage(await NewPhoneAsync());
        await sams.OpenFormAsync(host.SessionId);
        await sams.EnterAsync("Sam");

        var other = new EntryPage(await NewPhoneAsync());
        await other.OpenFormAsync(host.SessionId);

        await Expect(other.NameInput).ToHaveValueAsync("");
        await Expect(other.EnteredView).ToHaveCountAsync(0);
        await Expect(other.RemovedNotice).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AC_04_17_AFullSessionStillShowsAnEntrantTheirEntry()
    {
        var host = await CreateAsync(HolidayParty);
        await TestApi.AddEntrantsAsync(host.SessionId, 499);
        var phone = new EntryPage(await NewPhoneAsync());
        await phone.OpenFormAsync(host.SessionId);
        await phone.EnterAsync("Last In");
        await Expect(host.EntrantCount).ToHaveTextAsync("500");

        await phone.Page.ReloadAsync();

        await Expect(phone.EnteredView).ToBeVisibleAsync();
        await Expect(phone.EnteredName).ToHaveTextAsync("Last In");
        await Expect(phone.EntryError).ToHaveCountAsync(0);
        await Expect(host.EntrantCount).ToHaveTextAsync("500");
    }

    // ---------------------------------------------------------------------------------------------
    // Disconnected entrants (CAP-04-BR-05, BR-06, BR-07, UC-03)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_04_18_AClosedPhoneStaysInAKeepOnSession()
    {
        var host = await CreateAsync(HolidayParty);
        await host.WaitForStarfieldRunningAsync();
        var phone = new EntryPage(await NewPhoneAsync());
        await phone.OpenFormAsync(host.SessionId);
        await phone.EnterAsync("Sam");
        await TestApi.ExpectEntrantConnectedAsync(host.SessionId, "Sam", true);

        await phone.Page.CloseAsync();

        // CAP-04-BR-05: disconnected, and still in the count and the starfield.
        await TestApi.ExpectEntrantConnectedAsync(host.SessionId, "Sam", false);
        await Expect(host.EntrantCount).ToHaveTextAsync("1");
        await host.WaitForStarfieldNameAsync("Sam", 15000);
        Assert.AreEqual(0, await TestApi.RemoveDisconnectedAsync(host.SessionId), "A keep-on session removed someone.");

        var back = new EntryPage(await NewPhoneTabAsync(phone.Page));
        await back.OpenAsync(host.SessionId);
        await Expect(back.EnteredView).ToBeVisibleAsync();
        await Expect(back.EnteredName).ToHaveTextAsync("Sam");
        await TestApi.ExpectEntrantConnectedAsync(host.SessionId, "Sam", true);
        await Expect(host.EntrantCount).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task AC_04_20_ARemovedEntrantLeavesEveryHostTab()
    {
        var first = await CreateAsync(HolidayParty, keepDisconnectedEntrants: false);
        var second = await OpenSecondHostTabAsync(first.SessionId);
        var phone = new EntryPage(await NewPhoneAsync());
        await phone.OpenFormAsync(first.SessionId);
        await phone.EnterAsync("Sam");
        foreach (var tab in new[] { first, second })
        {
            await Expect(tab.EntrantCount).ToHaveTextAsync("1");
            await tab.WaitForStarfieldNameAsync("Sam", 15000);
        }

        await phone.Page.CloseAsync();
        await TestApi.ExpectEntrantConnectedAsync(first.SessionId, "Sam", false);

        // CAP-04-CFG-01 passes (the real 2 minutes are unit-tested and checked by hand).
        Assert.AreEqual(1, await TestApi.RemoveDisconnectedAsync(first.SessionId));

        // CAP-04-BR-11: every host tab, within 2 seconds.
        foreach (var tab in new[] { first, second })
        {
            await Expect(tab.EntrantCount).ToHaveTextAsync("0", new() { Timeout = WithinTwoSeconds });
            await tab.WaitForStarfieldNameGoneAsync("Sam", WithinTwoSeconds);
        }

        // CAP-04-BR-02: the name is free again.
        var other = new EntryPage(await NewPhoneAsync());
        await other.OpenFormAsync(first.SessionId);
        await other.EnterAsync("Sam");
        await Expect(first.EntrantCount).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task AC_04_21_ARemovedPhoneIsToldWhyAndCanEnterAgain()
    {
        var host = await CreateAsync(HolidayParty, keepDisconnectedEntrants: false);

        // A phone that comes back after its entry was removed.
        var phone = new EntryPage(await NewPhoneAsync());
        await phone.OpenFormAsync(host.SessionId);
        await phone.EnterAsync("Sam");
        await phone.Page.CloseAsync();
        await TestApi.ExpectEntrantConnectedAsync(host.SessionId, "Sam", false);
        Assert.AreEqual(1, await TestApi.RemoveDisconnectedAsync(host.SessionId));
        await Expect(host.EntrantCount).ToHaveTextAsync("0");

        var back = new EntryPage(await NewPhoneTabAsync(phone.Page));
        await back.OpenFormAsync(host.SessionId);

        await Expect(back.RemovedNotice).ToHaveTextAsync(Warn05TwoMinutes);
        await Expect(back.NameInput).ToHaveValueAsync("Sam");
        await back.JoinButton.ClickAsync();
        await Expect(back.EnteredName).ToHaveTextAsync("Sam");
        await Expect(host.EntrantCount).ToHaveTextAsync("1");
        var rows = await TestApi.EntrantsAsync(host.SessionId);
        Assert.IsNotNull(rows);
        Assert.HasCount(1, rows);
        Assert.AreEqual("Sam", rows[0].Name);
        Assert.IsFalse(rows[0].HasWon, "A new entrant starts with no wins (CAP-04-BR-07).");

        // An entered view that is open, with its connection down, when its entrant is removed shows the
        // same form once the connection is back (plan A7; pre-build review Phase 2, M1).
        var openPage = await NewPhoneAsync();
        var connection = await CircuitConnection.InterceptAsync(openPage);
        var open = new EntryPage(openPage);
        await open.OpenFormAsync(host.SessionId);
        await open.EnterAsync("Max");
        await connection.DropAsync();
        await TestApi.ExpectEntrantConnectedAsync(host.SessionId, "Max", false);
        Assert.AreEqual(1, await TestApi.RemoveDisconnectedAsync(host.SessionId));
        await connection.RestoreAsync();

        await Expect(open.RemovedNotice).ToHaveTextAsync(Warn05TwoMinutes);
        await Expect(open.NameInput).ToHaveValueAsync("Max");
        await Expect(open.EnteredView).ToHaveCountAsync(0);
        CollectionAssert.AreEqual(new[] { "Sam" }, (await TestApi.EntrantNamesAsync(host.SessionId)).ToArray());
    }

    // ---------------------------------------------------------------------------------------------
    // The entered view, the host browser, ended sessions (CAP-04-BR-08 to BR-10)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_04_22_TheEnteredViewHasNoControls()
    {
        var host = await CreateAsync(HolidayParty);
        var phone = new EntryPage(await NewPhoneAsync());
        await phone.OpenFormAsync(host.SessionId);

        await phone.EnterAsync("Sam");

        await Expect(phone.EnteredView.Locator("button, a, input, select, textarea, [role=button]")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AC_04_23_24_HostBrowsersAndJoinLinks()
    {
        // AC-04-23: the host browser at its own link sees its host screen, never the form.
        var sessionA = await CreateAsync(HolidayParty);
        var join = new JoinPage(Page);
        await join.OpenAsync(sessionA.SessionId);
        await Expect(join.HostScreen).ToBeVisibleAsync();
        await Expect(join.EntryForm).ToHaveCountAsync(0);

        // AC-04-24: the same browser opens session B's link (B hosted elsewhere) and enters it.
        var otherHost = new CreateSessionPage(await NewDeviceAsync());
        await otherHost.OpenAsync();
        var sessionB = await otherHost.CreateAsync("Team Lunch");
        var tab = new EntryPage(await NewTabAsync());
        await tab.OpenFormAsync(sessionB.SessionId);
        await Expect(tab.SessionName).ToHaveTextAsync("Session: Team Lunch");
        await tab.EnterAsync("Ana");

        await Expect(sessionB.EntrantCount).ToHaveTextAsync("1");
        CollectionAssert.AreEqual(new[] { "Ana" }, (await TestApi.EntrantNamesAsync(sessionB.SessionId)).ToArray());
        Assert.IsEmpty(await TestApi.EntrantNamesAsync(sessionA.SessionId));
    }

    [TestMethod]
    public async Task AC_04_25_26_EndedSessionsShowEnded()
    {
        // AC-04-25: an unknown link.
        var stranger = new EntryPage(await NewPhoneAsync());
        await stranger.OpenAsync("k7Qm2xVt9LpR");
        await Expect(stranger.SessionEnded).ToBeVisibleAsync();
        await Expect(stranger.Form).ToHaveCountAsync(0);

        // AC-04-26: a form open, and an entered phone, when the host ends the session.
        var host = await CreateAsync(HolidayParty);
        // Read while the host screen shows: HostScreenPage.SessionId comes from the host tab's address,
        // and ending the session sends that tab home.
        var sessionId = host.SessionId;
        var atTheForm = new EntryPage(await NewPhoneAsync());
        await atTheForm.OpenFormAsync(sessionId);
        await atTheForm.FillAsync("Sam");
        var entered = new EntryPage(await NewPhoneAsync());
        await entered.OpenFormAsync(sessionId);
        await entered.EnterAsync("Max");

        await host.OpenEndConfirmAsync();
        await host.EndConfirm.ClickAsync();

        await Expect(atTheForm.SessionEnded).ToBeVisibleAsync();
        await Expect(atTheForm.Form).ToHaveCountAsync(0);
        await Expect(entered.SessionEnded).ToBeVisibleAsync();
        await Expect(entered.EnteredView).ToHaveCountAsync(0);
        Assert.AreEqual(0, await TestApi.LiveSessionCountAsync());

        // AC-04-25: the ended session's link, opened again.
        await atTheForm.OpenAsync(sessionId);
        await Expect(atTheForm.SessionEnded).ToBeVisibleAsync();
        await Expect(atTheForm.Form).ToHaveCountAsync(0);
    }

    // ---------------------------------------------------------------------------------------------
    // Connection loss (CAP-04-BR-13, WARN-06; plan A16)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_04_27_JoinWithTheConnectionDownShowsWarn06BesideTheButton()
    {
        var host = await CreateAsync(HolidayParty);
        await host.WaitForStarfieldRunningAsync();
        var phonePage = await NewPhoneAsync();
        var connection = await CircuitConnection.InterceptAsync(phonePage);
        var phone = new EntryPage(phonePage);
        await phone.OpenFormAsync(host.SessionId);
        await phone.FillAsync("Sam Lee");
        await Expect(phone.OfflineNote).ToBeHiddenAsync();

        await connection.DropAsync();

        // WARN-06 beside the button, not over the page; the typed name stays.
        await Expect(phone.OfflineNote).ToHaveTextAsync("Can't reach Pick-a-Name right now. Check your connection and try again.");
        await Expect(phone.OfflineNote).ToBeVisibleAsync();
        await Expect(phone.ReconnectMessage).ToBeHiddenAsync();
        // Join Session, by a tap (stopped at the browser) and by Enter in the field (a submit that can't
        // reach the server).
        await phone.JoinButton.ClickAsync(new() { Force = true });
        await phone.NameInput.PressAsync("Enter");
        // The browser didn't post the form either: same address, no reload, the typed name kept.
        await Expect(phone.Page).ToHaveURLAsync(EntryPage.JoinUrl(host.SessionId));
        await Expect(phone.NameInput).ToHaveValueAsync("Sam Lee");
        await Expect(phone.EnteredView).ToHaveCountAsync(0);
        Assert.IsEmpty(await TestApi.EntrantNamesAsync(host.SessionId), "An entry reached the server.");

        // Edited while still down: the server never hears it.
        await phone.FillAsync("Sam Lee 2");
        await connection.RestoreAsync();

        await Expect(phone.OfflineNote).ToBeHiddenAsync();
        Assert.IsEmpty(await TestApi.EntrantNamesAsync(host.SessionId), "A submit made while down was replayed.");
        await phone.JoinButton.ClickAsync();

        // Plan A16: the name in the field when Join Session was chosen, not the stale bound one.
        await Expect(phone.EnteredName).ToHaveTextAsync("Sam Lee 2");
        await host.WaitForStarfieldNameAsync("Sam Lee 2", 15000);
        CollectionAssert.AreEqual(new[] { "Sam Lee 2" }, (await TestApi.EntrantNamesAsync(host.SessionId)).ToArray());
    }

    [TestMethod]
    public async Task AC_04_28_ADroppedEnteredViewShowsWarn06OverThePage()
    {
        var host = await CreateAsync(HolidayParty);
        var phonePage = await NewPhoneAsync();
        var connection = await CircuitConnection.InterceptAsync(phonePage);
        var phone = new EntryPage(phonePage);
        await phone.OpenFormAsync(host.SessionId);
        await phone.EnterAsync("Sam");

        await connection.DropAsync();

        await Expect(phone.ReconnectMessage).ToHaveTextAsync("Can't reach Pick-a-Name right now. Check your connection and try again.");
        await Expect(phone.ReconnectMessage).ToBeVisibleAsync();
        await TestApi.ExpectEntrantConnectedAsync(host.SessionId, "Sam", false);

        // The Reload Blazor offers once it gives up is checked by hand (plan Phase 2): that takes its whole
        // retry schedule. Here the connection comes back while it is still retrying.
        await connection.RestoreAsync();

        await Expect(phone.ReconnectMessage).ToBeHiddenAsync();
        await Expect(phone.EnteredName).ToHaveTextAsync("Sam");
        await TestApi.ExpectEntrantConnectedAsync(host.SessionId, "Sam", true);
    }

    // ---------------------------------------------------------------------------------------------
    // Names as text (CAP-04-BR-12), and every width (PR-UI-01)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_04_29_MarkupInANameIsShownAsText()
    {
        const string markup = "<b>Sam</b>";
        var host = await CreateAsync(HolidayParty);
        await host.WaitForStarfieldRunningAsync();
        var phone = new EntryPage(await NewPhoneAsync());
        await phone.OpenFormAsync(host.SessionId);

        await phone.EnterAsync(markup);

        await Expect(phone.EnteredName).ToHaveTextAsync(markup);
        await Expect(phone.Root.Locator("b")).ToHaveCountAsync(0);
        await host.WaitForStarfieldNameAsync(markup, 15000);
        // CAP-03-BR-14: the enlarged QR view's list, where a new session opens, shows it literally too.
        await Expect(host.EntrantListNames).ToHaveTextAsync(new[] { markup });
        await Expect(host.EntrantList.Locator("b")).ToHaveCountAsync(0);
    }

    [TestMethod]
    [DataRow(375)]
    [DataRow(768)]
    [DataRow(1024)]
    [DataRow(1280)]
    [DataRow(1920)]
    public async Task EntryViewsFitEveryWidth(int width)
    {
        var host = await CreateAsync(HolidayParty);
        var phonePage = await NewPhoneAsync();
        await phonePage.SetViewportSizeAsync(width, 900);
        var phone = new EntryPage(phonePage);

        await phone.OpenFormAsync(host.SessionId);
        await ExpectReachableAsync(phone.SessionName);
        await ExpectReachableAsync(phone.NameInput);
        await ExpectReachableAsync(phone.JoinButton);
        await ExpectNoHorizontalScrollAsync(phonePage);

        await phone.EnterAsync("Alexandria Montgomery-Smythe");
        await ExpectReachableAsync(phone.SessionName);
        await ExpectReachableAsync(phone.EnteredName);
        await ExpectNoHorizontalScrollAsync(phonePage);
    }

    // ---------------------------------------------------------------------------------------------

    private async Task<HostScreenPage> CreateAsync(string? name, bool keepDisconnectedEntrants = true)
    {
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();
        return await form.CreateAsync(name, keepDisconnectedEntrants);
    }

    private async Task<HostScreenPage> OpenSecondHostTabAsync(string sessionId)
    {
        var tab = await NewTabAsync();
        await new JoinPage(tab).OpenAsync(sessionId);
        var host = new HostScreenPage(tab);
        await Expect(host.Root).ToBeVisibleAsync();
        await host.WaitForStarfieldRunningAsync();
        return host;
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
