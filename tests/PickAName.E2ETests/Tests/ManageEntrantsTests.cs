using PickAName.E2ETests.Fixtures;
using PickAName.E2ETests.PageObjects;

namespace PickAName.E2ETests.Tests;

/// <summary>
/// CAP-06 Manage Entrants through the screens (manage-entrants plan Phase 1): the Manage people panel, the
/// remove box, the Blocked list and what the person's phone shows. The test's own browser is the host;
/// another tab of it is another host tab; each phone is its own browser. The rules themselves (who may
/// remove, the wins, the races, the event) are unit-tested (ManageEntrantsTests in PickAName.Tests).
/// </summary>
[TestClass]
public class ManageEntrantsTests : PlaywrightTestBase
{
    private const string HolidayParty = "Holiday Party 2026";

    /// <summary>CAP-06-BR-02, BR-04, UC-01 and UC-02: 2 seconds, for the assertions that prove it.</summary>
    private const float WithinTwoSeconds = 2000;

    /// <summary>CAP-06-WARN-01.</summary>
    private const string Choices =
        "Remove lets them join again. Remove and block keeps their phone out until this session ends or you unblock them.";
    private const string WinWillBeCleared = "Their win will be cleared.";

    /// <summary>CAP-06-WARN-02 and WARN-03.</summary>
    private const string RemovedByHost = "The host removed you from this drawing. Enter your name to join again.";
    private const string BlockedByHost = "The host removed you from this drawing, and you can't join again.";

    // ---------------------------------------------------------------------------------------------
    // The panel (CAP-06-BR-11)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AC_06_01_27_ThePanelOpensInThisTabOnlyAndTheQrCodeStays(bool enlarged)
    {
        var (host, panel) = await CreateAsync();
        await SeedAsync(host, "Cy", "ana", "Ben");
        if (!enlarged)
        {
            await host.ShrinkQrAsync();
        }

        var (second, secondPanel) = await OpenHostTabAsync(host.SessionId);
        await Expect(second.EntrantCount).ToHaveTextAsync("3");
        await panel.ExpectHiddenAsync();
        await secondPanel.ExpectHiddenAsync();
        var before = await QrBoxAsync(host);

        await panel.OpenAsync();

        await Expect(panel.Names).ToHaveTextAsync(new[] { "ana", "Ben", "Cy" });
        await Expect(panel.RemoveButtons).ToHaveTextAsync(new[] { "Remove", "Remove", "Remove" });
        Assert.AreEqual(before, await QrBoxAsync(host), "The QR code moved or changed size.");
        await secondPanel.ExpectHiddenAsync();

        // Choosing it again hides it, and the search doesn't come back (OpenAsync checks the box is empty).
        await panel.SearchAsync("ana");
        await Expect(panel.Names).ToHaveTextAsync(new[] { "ana" });
        await host.ManagePeople.ClickAsync();
        await panel.ExpectHiddenAsync();
        await Expect(host.ManagePeople).ToBeFocusedAsync();
        await panel.OpenAsync();
        await Expect(panel.Names).ToHaveTextAsync(new[] { "ana", "Ben", "Cy" });
        Assert.AreEqual(before, await QrBoxAsync(host), "The QR code moved or changed size.");
    }

    [TestMethod]
    public async Task AC_06_02_AnEmptySessionSaysSo()
    {
        var (_, panel) = await CreateAsync();

        await panel.OpenAsync();

        await Expect(panel.Empty).ToHaveTextAsync("No one has joined yet.");
        await Expect(panel.NoMatch).ToHaveCountAsync(0);
        await Expect(panel.Blocked).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AC_06_27_ARefreshAndASwitchOfViewHideThePanel()
    {
        var (host, panel) = await CreateAsync();
        await SeedAsync(host, "Ana");
        await panel.OpenAsync();

        await Page.ReloadAsync();
        await host.ExpectEnlargedAsync();
        await panel.ExpectHiddenAsync();

        // The other tab switches the view: this tab's panel goes with it.
        var (second, _) = await OpenHostTabAsync(host.SessionId);
        await panel.OpenAsync();
        await second.ShrinkQrAsync();
        await host.ExpectStandardAsync();
        await panel.ExpectHiddenAsync();

        await panel.OpenAsync();
        await host.EnlargeQrAsync();
        await panel.ExpectHiddenAsync();
    }

    [TestMethod]
    public async Task AC_06_28_EscapeClosesTheBoxThenThePanelWhereverTheFocusIs()
    {
        var (host, panel) = await CreateAsync();
        await SeedAsync(host, "Ana", "Sam");
        await panel.OpenAsync();
        await panel.PickAsync("Sam");

        await Page.Keyboard.PressAsync("Escape");
        await Expect(panel.Box).ToHaveCountAsync(0);
        await Expect(panel.Root).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Escape");
        await panel.ExpectHiddenAsync();
        await Expect(host.ManagePeople).ToBeFocusedAsync();
        CollectionAssert.AreEqual(new[] { "Ana", "Sam" }, (await TestApi.EntrantNamesAsync(host.SessionId)).ToArray());

        // An Unblock takes its own focused button away with the row.
        await panel.OpenAsync();
        await panel.RemoveAsync("Sam", block: true);
        await panel.UnblockButton("Sam").ClickAsync();
        await Expect(panel.Blocked).ToHaveCountAsync(0);
        await Page.Keyboard.PressAsync("Escape");
        await panel.ExpectHiddenAsync();

        // A click in the rail puts the focus outside the panel.
        await panel.OpenAsync();
        await host.QrCode.ClickAsync();
        await Expect(panel.SearchBox).Not.ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Escape");
        await panel.ExpectHiddenAsync();
    }

    [TestMethod]
    public async Task AC_06_28_OnAPhoneSizedScreenThePanelRemovesAndCloses()
    {
        await Page.SetViewportSizeAsync(375, 667);
        var (host, panel) = await CreateAsync();
        await SeedAsync(host, "Ana", "WWWWWWWWWWWWWWWWWWWWWWWWWWWWWW");
        await panel.OpenAsync();
        await ExpectNoHorizontalScrollAsync();

        await panel.PickAsync("Ana");
        foreach (var button in new[] { panel.Remove, panel.RemoveAndBlock, panel.Cancel, panel.Close })
        {
            await Expect(button).ToBeInViewportAsync(new() { Ratio = 1 });
        }

        await ExpectNoHorizontalScrollAsync();
        await panel.Remove.ClickAsync();
        await Expect(panel.Names).ToHaveTextAsync(new[] { "WWWWWWWWWWWWWWWWWWWWWWWWWWWWWW" });

        // Close stays in view while a long list scrolls.
        await TestApi.AddEntrantsAsync(host.SessionId, 40);
        await Expect(panel.Names).ToHaveCountAsync(41);
        await panel.Names.Last.ScrollIntoViewIfNeededAsync();
        await Expect(panel.Close).ToBeInViewportAsync(new() { Ratio = 1 });
        await ExpectNoHorizontalScrollAsync();

        await panel.Close.ClickAsync();
        await panel.ExpectHiddenAsync();
        await panel.OpenAsync();
    }

    [TestMethod]
    public async Task AC_06_29_ShowWinnerHidesThePanelInItsOwnTabOnly()
    {
        var (host, panel) = await CreateAsync();
        await SeedAsync(host, "Ana", "Ben");
        await host.ShrinkQrAsync();
        var (_, secondPanel) = await OpenHostTabAsync(host.SessionId);
        await panel.OpenAsync();
        await secondPanel.OpenAsync();

        await host.ShowWinnerAsync();

        await panel.ExpectHiddenAsync();
        await Expect(host.ManagePeople).Not.ToBeFocusedAsync();
        await host.WaitForLandingAsync();
        await panel.ExpectHiddenAsync();
        await Expect(secondPanel.Winners).ToHaveTextAsync(new[] { "Winner" });
        await Expect(secondPanel.Root).ToBeVisibleAsync();
    }

    // ---------------------------------------------------------------------------------------------
    // Finding and removing (CAP-06-UC-01)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_06_03_04_05_SearchALiveJoinAndCancel()
    {
        var (host, panel) = await CreateAsync();
        await SeedAsync(host, "Ana Ruiz", "Ben", "Joana");
        await panel.OpenAsync();

        await panel.SearchAsync("ANA");
        await Expect(panel.Names).ToHaveTextAsync(new[] { "Ana Ruiz", "Joana" });
        await panel.SearchAsync("zed");
        await Expect(panel.NoMatch).ToHaveTextAsync("No one by that name.");
        await Expect(panel.Names).ToHaveCountAsync(0);
        await panel.SearchAsync("");

        await TestApi.AddEntrantAsync(host.SessionId, "Dee");
        await Expect(panel.Names).ToHaveTextAsync(new[] { "Ana Ruiz", "Ben", "Dee", "Joana" }, new() { Timeout = WithinTwoSeconds });

        await panel.PickAsync("Ben");
        await Expect(panel.Choices).ToHaveTextAsync(Choices);
        await Expect(panel.WinLine).ToHaveCountAsync(0);
        await Expect(panel.Remove).ToHaveTextAsync("Remove");
        await Expect(panel.RemoveAndBlock).ToHaveTextAsync("Remove and block");
        await panel.Cancel.ClickAsync();
        await Expect(panel.Box).ToHaveCountAsync(0);
        await Expect(panel.Names).ToHaveTextAsync(new[] { "Ana Ruiz", "Ben", "Dee", "Joana" });
        CollectionAssert.AreEqual(new[] { "Ana Ruiz", "Ben", "Joana", "Dee" }, (await TestApi.EntrantNamesAsync(host.SessionId)).ToArray());
    }

    [TestMethod]
    public async Task AC_06_06_07_RemovingReachesTheHostTabsAndThePhone()
    {
        var (host, panel) = await CreateAsync();
        var (second, _) = await OpenHostTabAsync(host.SessionId);
        await TestApi.AddEntrantAsync(host.SessionId, "Ana");
        var sam = await EnterOnPhoneAsync(host.SessionId, "Sam");
        await Expect(second.EntrantListNames).ToHaveTextAsync(new[] { "Sam", "Ana" });
        await panel.OpenAsync();
        await panel.SearchAsync("a");
        await panel.PickAsync("Sam");

        await panel.Remove.ClickAsync();

        await Expect(sam.RemovedNotice).ToHaveTextAsync(RemovedByHost, new() { Timeout = WithinTwoSeconds });
        await Expect(sam.NameInput).ToHaveValueAsync("");
        foreach (var tab in new[] { host, second })
        {
            await Expect(tab.EntrantCount).ToHaveTextAsync("1", new() { Timeout = WithinTwoSeconds });
            await Expect(tab.EntrantListNames).ToHaveTextAsync(new[] { "Ana" }, new() { Timeout = WithinTwoSeconds });
        }

        await Expect(panel.Names).ToHaveTextAsync(new[] { "Ana" });
        await Expect(panel.SearchBox).ToHaveValueAsync("a");
        await Expect(panel.Blocked).ToHaveCountAsync(0);

        // Opening the link again says the same, and Sam may enter as Sam.
        await sam.OpenFormAsync(host.SessionId);
        await Expect(sam.RemovedNotice).ToHaveTextAsync(RemovedByHost);
        await Expect(sam.NameInput).ToHaveValueAsync("");
        await sam.EnterAsync("Sam");
        await Expect(panel.Names).ToHaveTextAsync(new[] { "Ana", "Sam" });
    }

    [TestMethod]
    public async Task AC_06_14_RemovingTheWinnerClearsTheOverlay()
    {
        var (host, panel) = await CreateAsync();
        var (second, _) = await OpenHostTabAsync(host.SessionId);
        await SeedAsync(host, "Ana", "Ben");
        await host.ShrinkQrAsync();
        await host.WaitForStarfieldRunningAsync();
        await second.WaitForStarfieldRunningAsync();
        await host.ShowWinnerAsync();
        var winner = await host.WaitForLandingAsync();
        await second.ExpectWinnerAsync(winner);
        await panel.OpenAsync();
        await Expect(panel.Winners).ToHaveCountAsync(1);
        await Expect(panel.Person(winner).GetByTestId("manage-person-winner")).ToHaveTextAsync("Winner");
        await panel.PickAsync(winner);
        await Expect(panel.WinLine).ToHaveTextAsync(WinWillBeCleared);

        await panel.Remove.ClickAsync();

        await host.ExpectNoWinnerAsync(WithinTwoSeconds);
        await second.ExpectNoWinnerAsync(WithinTwoSeconds);
        await Expect(panel.Winners).ToHaveCountAsync(0);
        await Expect(host.ShowWinner).ToBeEnabledAsync();
        var draw = (await TestApi.DrawStateAsync(host.SessionId))!;
        Assert.AreEqual((1, "Ready"), (draw.DrawNumber, draw.State), "Someone was drawn.");
    }

    [TestMethod]
    public async Task AC_06_17_18_RemoveWaitsForTheReveal()
    {
        var (host, _) = await CreateAsync();
        await SeedAsync(host, "Sam");
        await host.ShrinkQrAsync();
        await host.WaitForStarfieldRunningAsync();
        var (_, boxPanel) = await OpenHostTabAsync(host.SessionId);
        var (_, listPanel) = await OpenHostTabAsync(host.SessionId);
        await boxPanel.OpenAsync();
        await boxPanel.PickAsync("Sam");
        await listPanel.OpenAsync();
        await Expect(listPanel.RemoveButtons).ToBeEnabledAsync();

        await host.ShowWinnerAsync();

        await Expect(listPanel.RemoveButtons).ToBeDisabledAsync(new() { Timeout = WithinTwoSeconds });
        await Expect(boxPanel.Remove).ToBeDisabledAsync(new() { Timeout = WithinTwoSeconds });
        await Expect(boxPanel.RemoveAndBlock).ToBeDisabledAsync(new() { Timeout = WithinTwoSeconds });
        await Expect(boxPanel.Cancel).ToBeEnabledAsync();
        await Expect(boxPanel.WinLine).ToHaveCountAsync(0);
        await Expect(listPanel.Winners).ToHaveCountAsync(0);
        Assert.AreEqual("Revealing", (await TestApi.DrawStateAsync(host.SessionId))!.State, "The reveal ended before the check.");

        // Sam is the only entrant, so he lands: marked, the box says so, and he can be removed.
        await host.ExpectWinnerAsync("Sam");
        await Expect(listPanel.Winners).ToHaveTextAsync(new[] { "Winner" });
        await Expect(boxPanel.WinLine).ToHaveTextAsync(WinWillBeCleared);
        await Expect(boxPanel.Remove).ToBeEnabledAsync();
        await boxPanel.Cancel.ClickAsync();
        await Expect(boxPanel.Box).ToHaveCountAsync(0);
        await listPanel.RemoveAsync("Sam");
        await Expect(boxPanel.Empty).ToHaveTextAsync("No one has joined yet.");
    }

    [TestMethod]
    public async Task AC_06_19_AStaleBoxSaysTheyHaveLeft()
    {
        var (host, panel) = await CreateAsync();
        await SeedAsync(host, "Sam");
        var (_, secondPanel) = await OpenHostTabAsync(host.SessionId);
        await panel.OpenAsync();
        await panel.PickAsync("Sam");
        await secondPanel.OpenAsync();
        await secondPanel.RemoveAsync("Sam");
        await TestApi.AddEntrantAsync(host.SessionId, "Sam");
        await Expect(panel.Names).ToHaveTextAsync(new[] { "Sam" });

        await panel.RemoveAndBlock.ClickAsync();

        await Expect(panel.Notice).ToHaveTextAsync("Sam has already left the drawing.");
        await Expect(panel.Box).ToHaveCountAsync(0);
        await Expect(panel.Names).ToHaveTextAsync(new[] { "Sam" });
        await Expect(panel.Blocked).ToHaveCountAsync(0);
        CollectionAssert.AreEqual(new[] { "Sam" }, (await TestApi.EntrantNamesAsync(host.SessionId)).ToArray());

        // The host's next action in the panel clears it (CAP-06-UC-01 6.exc.1).
        await panel.PickAsync("Sam");
        await Expect(panel.Notice).ToHaveTextAsync("");
    }

    [TestMethod]
    public async Task AC_06_21_WithTheConnectionDownNothingChanges()
    {
        var connection = await CircuitConnection.InterceptAsync(Page);
        var (host, panel) = await CreateAsync();
        await SeedAsync(host, "Ana", "Ben", "Sam");
        await panel.OpenAsync();
        await panel.RemoveAsync("Ben", block: true);
        await panel.PickAsync("Sam");
        var (second, secondPanel) = await OpenHostTabAsync(host.SessionId);
        await secondPanel.OpenAsync();

        await connection.DropAsync();
        var warning = Page.GetByTestId("reconnect-message");
        await Expect(warning).ToBeVisibleAsync();
        await Expect(warning).ToHaveTextAsync("Can't reach Pick-a-Name right now. Check your connection and try again.");

        // The dialog is modal (showModal), so the clicks may not even land; force them to try.
        await panel.Remove.ClickAsync(new() { Force = true });
        await panel.RemoveAndBlock.ClickAsync(new() { Force = true });
        await panel.UnblockButton("Ben").ClickAsync(new() { Force = true });

        await Expect(warning).ToBeVisibleAsync();
        CollectionAssert.AreEqual(new[] { "Ana", "Sam" }, (await TestApi.EntrantNamesAsync(host.SessionId)).ToArray());
        await Expect(second.EntrantCount).ToHaveTextAsync("2");
        await Expect(secondPanel.BlockedNames).ToHaveTextAsync(new[] { "Ben" });
    }

    [TestMethod]
    public async Task AC_06_22_ANameWithMarkupShowsAsTyped()
    {
        const string name = "<b>Sam</b>";
        var (host, panel) = await CreateAsync();
        await SeedAsync(host, name);
        await panel.OpenAsync();
        await Expect(panel.Names).ToHaveTextAsync(new[] { name });

        await panel.PickAsync(name);
        await Expect(panel.Question).ToHaveTextAsync("Remove <b>Sam</b>?");
        await panel.RemoveAndBlock.ClickAsync();

        await Expect(panel.BlockedNames).ToHaveTextAsync(new[] { name });
        await Expect(panel.Root.Locator("b")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AC_06_26_TheEndSendsEveryHostTabHome()
    {
        var (host, panel) = await CreateAsync();
        await SeedAsync(host, "Sam");
        var sessionId = host.SessionId;
        var (second, secondPanel) = await OpenHostTabAsync(sessionId);
        var (third, _) = await OpenHostTabAsync(sessionId);
        await panel.OpenAsync();
        await panel.PickAsync("Sam");
        await secondPanel.OpenAsync();

        await third.OpenEndConfirmAsync();
        await third.EndConfirm.ClickAsync();

        foreach (var tab in new[] { host, second, third })
        {
            await Expect(new HomePage(tab.Page).Root).ToBeVisibleAsync();
            await Expect(tab.Page.GetByTestId("manage-panel")).ToHaveCountAsync(0);
        }

        Assert.IsNull(await TestApi.EntrantsAsync(sessionId), "The session is still live.");
    }

    // ---------------------------------------------------------------------------------------------
    // Blocking and unblocking (CAP-06-UC-01 6.alt.1, UC-02)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_06_09_10_12_ABlockedPhoneIsKeptOutUntilItIsUnblocked()
    {
        var (host, panel) = await CreateAsync();
        var (_, secondPanel) = await OpenHostTabAsync(host.SessionId);
        var code = await host.JoinCodeTextAsync();

        // A second tab of Sam's phone still shows the form it opened before he entered.
        var sam = new EntryPage(await NewPhoneAsync());
        await sam.OpenFormAsync(host.SessionId);
        var otherTab = new EntryPage(await NewPhoneTabAsync(sam.Page));
        await otherTab.OpenFormAsync(host.SessionId);
        await sam.EnterAsync("Sam");
        await panel.OpenAsync();
        await secondPanel.OpenAsync();
        await panel.PickAsync("Sam");

        await panel.RemoveAndBlock.ClickAsync();

        await ExpectBlockedAsync(sam, WithinTwoSeconds);
        await Expect(panel.BlockedNames).ToHaveTextAsync(new[] { "Sam" }, new() { Timeout = WithinTwoSeconds });
        await Expect(secondPanel.BlockedNames).ToHaveTextAsync(new[] { "Sam" }, new() { Timeout = WithinTwoSeconds });

        // The open form, the join link, the join code.
        await otherTab.SubmitExpectingRefusalAsync("Samuel");
        await ExpectBlockedAsync(otherTab);
        await sam.OpenAsync(host.SessionId);
        await ExpectBlockedAsync(sam);
        var byCode = new EntryPage(await NewPhoneTabAsync(sam.Page));
        var home = new HomePage(byCode.Page);
        await home.OpenInteractiveAsync();
        await home.JoinWithCodeAsync(code);
        await ExpectBlockedAsync(byCode);
        Assert.IsEmpty(await TestApi.EntrantNamesAsync(host.SessionId));

        // Ben is blocked after Sam, so he is first; unblocking Sam leaves him.
        await TestApi.AddEntrantAsync(host.SessionId, "Ben");
        await panel.RemoveAsync("Ben", block: true);
        await Expect(panel.BlockedNames).ToHaveTextAsync(new[] { "Ben", "Sam" });

        await panel.UnblockButton("Sam").ClickAsync();

        foreach (var phone in new[] { sam, otherTab, byCode })
        {
            await Expect(phone.Form).ToBeVisibleAsync(new() { Timeout = WithinTwoSeconds });
            await Expect(phone.RemovedNotice).ToHaveCountAsync(0);
            await Expect(phone.BlockedNotice).ToHaveCountAsync(0);
            await Expect(phone.NameInput).ToHaveValueAsync("");
        }

        await Expect(panel.BlockedNames).ToHaveTextAsync(new[] { "Ben" }, new() { Timeout = WithinTwoSeconds });
        await Expect(secondPanel.BlockedNames).ToHaveTextAsync(new[] { "Ben" }, new() { Timeout = WithinTwoSeconds });
        await sam.EnterAsync("Sam");
        await Expect(panel.Names).ToHaveTextAsync(new[] { "Sam" });
    }

    [TestMethod]
    public async Task AC_06_30_ABlockedPhoneSeesTheSessionEnd()
    {
        var (host, panel) = await CreateAsync();
        var sam = await EnterOnPhoneAsync(host.SessionId, "Sam");
        await panel.OpenAsync();
        await panel.RemoveAsync("Sam", block: true);
        await sam.OpenAsync(host.SessionId);
        await ExpectBlockedAsync(sam);

        await TestApi.ExpireAsync(host.SessionId);

        await Expect(sam.SessionEnded).ToHaveTextAsync("This session has ended.", new() { Timeout = WithinTwoSeconds });
        await Expect(sam.BlockedNotice).ToHaveCountAsync(0);
    }

    // ---------------------------------------------------------------------------------------------

    /// <summary>A new session in the enlarged QR view, and its panel, still hidden.</summary>
    private async Task<(HostScreenPage Host, ManagePeoplePanel Panel)> CreateAsync()
    {
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();
        return (await form.CreateAsync(HolidayParty), new ManagePeoplePanel(Page));
    }

    /// <summary>Another host tab, as soon as it shows the host screen.</summary>
    private async Task<(HostScreenPage Host, ManagePeoplePanel Panel)> OpenHostTabAsync(string sessionId)
    {
        var tab = await NewTabAsync();
        await new JoinPage(tab).OpenAsync(sessionId);
        var host = new HostScreenPage(tab);
        await Expect(host.Root).ToBeVisibleAsync();
        return (host, new ManagePeoplePanel(tab));
    }

    /// <summary>Seeded entrants (CAP-04 plan A17), waited until the host's count shows them.</summary>
    private static async Task SeedAsync(HostScreenPage host, params string[] names)
    {
        foreach (var name in names)
        {
            await TestApi.AddEntrantAsync(host.SessionId, name);
        }

        await Expect(host.EntrantCount).ToHaveTextAsync(names.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private async Task<EntryPage> EnterOnPhoneAsync(string sessionId, string name)
    {
        var phone = new EntryPage(await NewPhoneAsync());
        await phone.OpenFormAsync(sessionId);
        await phone.EnterAsync(name);
        return phone;
    }

    /// <summary>CAP-06-BR-07: CAP-06-WARN-03, no entry form and no entered view.</summary>
    private static async Task ExpectBlockedAsync(EntryPage phone, float? timeoutMs = null)
    {
        await Expect(phone.BlockedNotice).ToHaveTextAsync(BlockedByHost, new() { Timeout = timeoutMs });
        await Expect(phone.Form).ToHaveCountAsync(0);
        await Expect(phone.EnteredView).ToHaveCountAsync(0);
    }

    /// <summary>The QR code's place and size on the screen, read once it shows.</summary>
    private static async Task<(float X, float Y, float Width, float Height)> QrBoxAsync(HostScreenPage host)
    {
        await Expect(host.QrCode).ToBeVisibleAsync();
        var box = (await host.QrCode.BoundingBoxAsync())!;
        return (box.X, box.Y, box.Width, box.Height);
    }

    private Task ExpectNoHorizontalScrollAsync() =>
        Page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth");
}
