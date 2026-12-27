using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using PickAName.E2ETests.Fixtures;
using PickAName.E2ETests.PageObjects;

namespace PickAName.E2ETests.Tests;

/// <summary>
/// CAP-07 Session Looks through the screens (session-looks plan Phase 2). The test's own browser is the host;
/// another tab of it is another host tab; each phone is its own browser. Names shown, confetti and the reveal are
/// read from the name board's and confetti's read-only test hooks (plan A5, A8), and contrast, movement and the QR
/// code from the painted page (LookChecks). A session opens in the enlarged QR view, so a test that needs the
/// board shrinks the QR code first. What the look must not change is proved for Classic by the other classes
/// (plan A9).
/// </summary>
public abstract class SessionLooksTestBase : PlaywrightTestBase
{
    protected const string HolidayParty = "Holiday Party 2026";

    /// <summary>CAP-07-BR-02.</summary>
    protected const float WithinOneSecond = 1000;

    /// <summary>CAP-07-BR-07, CAP-05-BR-07: 2 seconds, for the assertions that prove it.</summary>
    protected const float WithinTwoSeconds = 2000;

    /// <summary>CAP-07-CFG-01's default, 60 seconds.</summary>
    protected const int FullTurnMs = 60_000;

    /// <summary>Exactly 30 characters, CAP-04-CFG-02's limit: 10 + 1 + 19.</summary>
    protected const string ThirtyCharacters = "Alexandria Montgomery-Whitlock";

    /// <summary>CAP-05-BR-09.</summary>
    protected const string YouWon = "You are the winner!";

    /// <summary>CAP-04-WARN-01.</summary>
    protected const string EnterYourName = "Enter your name to join.";

    /// <summary>CAP-03-WARN-01.</summary>
    protected const string NameTooLong = "Session names can be up to 60 characters.";

    /// <summary>CAP-03-WARN-04.</summary>
    protected const string SessionEnded = "This session has ended.";

    // Every page a session shows, plus the home page and a session that doesn't exist when this is the default look
    // (CAP-07-BR-03). AC-07-18, for both of its classes.
    protected async Task CheckContrastKeyboardAndFlashingAsync(string look, int width, int height)
    {
        await Page.SetViewportSizeAsync(width, height);
        await PutInSeasonAsync(look);
        var offered = Looks.Offered(look).Select(l => l.Name).ToArray();
        if (look == offered[0])
        {
            await new HomePage(Page).OpenInteractiveAsync();
            await CheckAsync(Page, "home", 3, "Let's Get Started", "Join");
            await new JoinPage(Page).OpenAsync("k7Qm2xVt9LpR");
            await CheckAsync(Page, "unknown session", 1, SessionEnded);
        }

        // The create form with its error, and every look on offer by the arrow keys.
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();
        await form.SubmitExpectingRefusalAsync(new string('a', 61), look);
        await Expect(form.NameError).ToHaveTextAsync(NameTooLong);
        await CheckAsync(Page, "create form", 4, NameTooLong, "Prize balls", "Create Session");
        await form.PickLookAsync(offered[0]);
        await form.Look(offered[0]).FocusAsync();
        foreach (var next in offered.Skip(1).Append(offered[0]))
        {
            await Page.Keyboard.PressAsync("ArrowRight");
            await Expect(form.Look(next)).ToBeCheckedAsync();
            await Looks.ExpectAsync(Page, next);
        }

        var host = await form.CreateAsync(HolidayParty, look: look);
        var sessionId = host.SessionId;

        // The phone: the form with its error, entered, won.
        var phone = new EntryPage(await NewPhoneAsync());
        await phone.Page.SetViewportSizeAsync(width, height);
        await phone.OpenFormAsync(sessionId);
        await phone.SubmitExpectingRefusalAsync("");
        await Expect(phone.NameError).ToHaveTextAsync(EnterYourName);
        await CheckAsync(phone.Page, "entry form", 2, EnterYourName, "Join Session");
        await phone.EnterAsync("Ana");
        await CheckAsync(phone.Page, "entered", 0, "Ana", HolidayParty);
        await Expect(host.EntrantListNames).ToHaveTextAsync(new[] { "Ana" });
        // On a phone-sized screen the list may show no names (CAP-03-DEC-21).
        string[] listed = width > 760 ? ["Ana"] : [];
        await CheckAsync(Page, "enlarged QR view", 5, [HolidayParty, "Shrink QR code", .. listed]);

        await host.ShrinkQrAsync();
        await ShowBoardAsync(host);
        await host.WaitForStarfieldNameAsync("Ana", 15000);
        Assert.AreEqual("Ana", await DrawAndLandAsync(host));
        await Expect(phone.WinnerMessage).ToHaveTextAsync(YouWon);
        await CheckAsync(phone.Page, "won", 0, "Ana", YouWon);

        // A second draw with enough names to light up in turn: nothing flashes more than three times a second.
        // The first left the pool, so it lands on someone else.
        await Expect(host.ShowWinner).ToBeEnabledAsync();
        await TestApi.AddNamesAsync(sessionId, People(8));
        await ShowBoardAsync(host);
        await host.WaitForStarfieldNameAsync(People(8)[^1], 15000);
        await host.ShowWinnerAsync();
        var loops = await LookChecks.LoopsAsync(Page);
        var second = await host.WaitForLandingAsync();
        await host.ExpectWinnerAsync(second);
        foreach (var loop in loops)
        {
            Assert.IsGreaterThanOrEqualTo(334.0, loop.Ms, $"{loop.Name} repeats too fast.");
        }

        var changes = await host.HighlightChangesAsync();
        Assert.IsGreaterThanOrEqualTo(4, changes.Length, "The names hardly lit up.");
        for (var i = 1; i < changes.Length; i++)
        {
            // Under three changes a second means none within 1000 / 3 = 333.3 ms of the last.
            Assert.IsGreaterThanOrEqualTo(334.0, changes[i] - changes[i - 1], $"Highlight changes: {string.Join(", ", changes)}");
        }

        // The host screen with a winner, then Manage people over it, asking about a winner.
        await Expect(host.ShowWinner).ToBeEnabledAsync();
        if (look == Looks.Classic)
        {
            // Classic keeps its drifting names and gold winner as they were, over the page on a phone-sized screen
            // (CAP-07-DEC-07). Everything else is checked without them.
            await Page.AddStyleTagAsync(new() { Content = ".starfield-container canvas, .starfield-winner-overlay { visibility: hidden !important; }" });
        }

        string[] shown = look == Looks.Classic ? ["Show Winner", "Entrants:"] : [second, "Show Winner", "Entrants:"];
        await CheckAsync(Page, "standard view with a winner", 6, shown);
        var panel = new ManagePeoplePanel(Page);
        await panel.OpenAsync();
        await CheckAsync(Page, "Manage people", 11, "Winner", "Close", "Remove");
        await panel.PickAsync("Ana");
        await Expect(panel.WinLine).ToBeVisibleAsync();
        await CheckAsync(Page, "Manage people, removing a winner", 3, "Remove Ana?", "Their win will be cleared.", "Remove and block");
        await panel.RemoveAndBlock.ClickAsync();
        await Expect(phone.BlockedNotice).ToBeVisibleAsync();
        await CheckAsync(phone.Page, "blocked", 0, "you can't join again");
        await Expect(panel.BlockedNames).ToHaveTextAsync(new[] { "Ana" });
        await CheckAsync(Page, "Manage people with someone blocked", 11, "Close");

        await panel.Close.ClickAsync();
        await panel.ExpectHiddenAsync();
        await host.OpenEndConfirmAsync();
        await CheckAsync(Page, "End session", 2, "End session");
        await host.EndConfirm.ClickAsync();
        await Expect(phone.SessionEnded).ToBeVisibleAsync();
        await CheckAsync(phone.Page, "ended", 0, SessionEnded);
    }

    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// On a narrow screen the board is below the controls, and a board nobody can see holds no names. Scrolls
    /// until Show Winner is at the top, so both are in the window.
    /// </summary>
    protected static Task ShowBoardAsync(HostScreenPage host) =>
        host.ShowWinner.EvaluateAsync("button => button.scrollIntoView({ block: 'start' })");

    /// <summary>NF-ACC-02 on the page as it is now: contrast, these texts included, and the keyboard.</summary>
    protected static async Task CheckAsync(IPage page, string where, int controls, params string[] texts)
    {
        await LookChecks.ExpectContrastAsync(page, where, texts);
        await LookChecks.ExpectEveryControlByKeyboardAsync(page, where, controls);
    }

    /// <summary>
    /// This many people, each with a name of their own: every first name with every last name, so the lengths
    /// vary as they do at an event.
    /// </summary>
    protected static string[] People(int count)
    {
        string[] first = ["Maria", "Wei", "Aisha", "James", "Priya", "Mateo", "Fatima", "Kenji", "Olga", "Amara",
            "Sam", "Noor", "Luis", "Mei", "Tomas", "Christopher", "Alexandria", "Guadalupe", "Bartholomew", "Jo"];
        string[] last = ["Garcia", "Chen", "Khan", "Smith", "Patel", "Rossi", "Vandenberg", "Tanaka", "Ivanova", "Okafor",
            "Lee", "Haddad", "Montgomery-Wells", "Ng", "Novak", "O'Brien", "Kowalski", "Fernandez", "Li", "Washington",
            "Schmidt", "Diaz", "Kim", "Brown", "Cohen"];
        return last.SelectMany(l => first.Select(f => $"{f} {l}")).Take(count).ToArray();
    }

    /// <summary>For a seasonal look, moves to a day the create form offers it (CAP-07-BR-14).</summary>
    protected static async Task PutInSeasonAsync(string look)
    {
        if (Looks.SeasonDayOf(look) is { } day)
        {
            await TestApi.SetSeasonDayAsync(day);
        }
    }

    /// <summary>
    /// A session in this look, in its season if it has one, on the board (or the starfield) unless asked to stay in the
    /// enlarged QR view.
    /// </summary>
    protected async Task<HostScreenPage> CreateAsync(string look, bool shrink = true, bool keepDisconnectedEntrants = true)
    {
        await PutInSeasonAsync(look);
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();
        var host = await form.CreateAsync(HolidayParty, keepDisconnectedEntrants, look);
        if (shrink)
        {
            await host.ShrinkQrAsync();
            await host.WaitForStarfieldRunningAsync();
        }

        return host;
    }

    /// <summary>The create form offers exactly these looks, in this order, with the first picked (CAP-07-BR-01).</summary>
    protected static async Task ExpectOfferedAsync(CreateSessionPage form, Looks.Look[] offered)
    {
        await Expect(form.LookOptions).ToHaveCountAsync(offered.Length);
        for (var i = 0; i < offered.Length; i++)
        {
            await Expect(form.LookOptions.Nth(i)).ToHaveAccessibleNameAsync(offered[i].Label);
            await Expect(form.LookOptions.Nth(i)).ToBeCheckedAsync(new() { Checked = i == 0 });
        }
    }

    /// <summary>Another host tab, as soon as it shows the host screen.</summary>
    protected async Task<HostScreenPage> OpenHostTabAsync(string sessionId, string look)
    {
        var tab = await NewTabAsync();
        await new JoinPage(tab).OpenAsync(sessionId);
        var host = new HostScreenPage(tab, look);
        await Expect(host.Root).ToBeVisibleAsync();
        return host;
    }

    /// <summary>A phone that enters through the form (CAP-04-UC-01).</summary>
    protected async Task<EntryPage> EnterOnPhoneAsync(string sessionId, string name, bool watchConfetti = false)
    {
        var page = await NewPhoneAsync();
        if (watchConfetti)
        {
            await ConfettiWatch.InstallAsync(page.Context);
        }

        var phone = new EntryPage(page);
        await phone.OpenFormAsync(sessionId);
        await phone.EnterAsync(name);
        return phone;
    }

    /// <summary>Waits out any lockout, presses Show Winner and returns the landed winner's name.</summary>
    protected static async Task<string> DrawAndLandAsync(HostScreenPage host)
    {
        await Expect(host.ShowWinner).ToBeEnabledAsync();
        await host.ShowWinnerAsync();
        var name = await host.WaitForLandingAsync();
        await host.ExpectWinnerAsync(name);
        return name;
    }

    /// <summary>The colors the page is drawn in: the look's background, paper and ink.</summary>
    protected Task<string> PageColorsAsync() => Page.EvaluateAsync<string>(
        "() => ['--pan-sky', '--pan-paper', '--pan-ink'].map(v => getComputedStyle(document.body).getPropertyValue(v)).join()");

    /// <summary>
    /// The buttons a person sees, in order, with the ones they can't press marked. Read once the view has settled.
    /// </summary>
    protected static Task<string[]> ControlsAsync(ILocator root) => root.EvaluateAsync<string[]>("""
        e => Array.from(e.querySelectorAll('button, a[href], [role=radio], input[type=radio], select'))
          .filter(b => b.checkVisibility({ visibilityProperty: true }))
          .map(b => b.textContent.trim() + (b.disabled ? ' (disabled)' : ''))
        """);

    protected static Task<string[]> AllNamesAsync(HostScreenPage host) =>
        host.Page.EvaluateAsync<string[]>("() => window.nameboard.allNames()");

    /// <summary>Waits until the board has everyone, on it or waiting for a turn.</summary>
    protected static Task ExpectEveryoneKnownAsync(HostScreenPage host, int count) =>
        host.Page.WaitForFunctionAsync("count => window.nameboard.allNames().length === count", count);

    /// <summary>Not everyone fits, so names take turns: the board changes with nobody entering or leaving.</summary>
    protected async Task ExpectNamesTakeTurnsAsync(int everyone)
    {
        var before = await Page.EvaluateAsync<string[]>("() => window.nameboard.currentNames()");
        Assert.IsLessThan(everyone, before.Length, "Everyone fits.");
        await Page.WaitForFunctionAsync("before => window.nameboard.currentNames().some(name => !before.includes(name))", before);
    }

    /// <summary>
    /// CAP-07-BR-07: enters this name on a phone with its form open, and it is on the board within 2 seconds. The
    /// watch starts before the press, because with 500 names one can come and go in less than that.
    /// </summary>
    protected static async Task ExpectShownWithinTwoSecondsAsync(HostScreenPage host, EntryPage phone, string name)
    {
        var shown = host.WaitForStarfieldNameAsync(name, 30000);
        await phone.EnterAsync(name);
        await shown.WaitAsync(TimeSpan.FromMilliseconds(WithinTwoSeconds));
    }

    /// <summary>
    /// CAP-07-BR-06, on the board as it is now: everyone shows within any 60 seconds, no place changes twice in
    /// 700 ms (session-looks plan A5), and every name shows in full at 20 pixels or more.
    /// </summary>
    protected async Task ExpectAllComeAroundReadablyAsync(int everyone)
    {
        var turns = await LookChecks.RunTurnsAsync(Page, FullTurnMs);
        Assert.AreEqual(everyone, turns.Names);
        Assert.IsLessThan(everyone, turns.Places, "Everyone fits, so nobody took turns.");
        Assert.AreEqual(everyone, turns.Shown, $"Not everyone was shown: {turns}");
        Assert.IsLessThanOrEqualTo((double)FullTurnMs, turns.LongestWait, $"Someone waited too long: {turns}");
        Assert.IsGreaterThanOrEqualTo(700.0, turns.ShortestStay, $"A place changed too fast: {turns}");

        var sizes = await LookChecks.MeasureNamesAsync(Page);
        CollectionAssert.AreEquivalent(await Page.EvaluateAsync<string[]>("() => window.nameboard.allNames()"), sizes.Select(s => s.Name).ToArray());
        CollectionAssert.Contains(sizes.Select(s => s.Name).ToArray(), ThirtyCharacters);
        var unreadable = sizes.Where(s => s.FontSize < 20 || !s.Fits).ToList();
        Assert.IsEmpty(unreadable, $"Too small or cut off: {string.Join("; ", unreadable)}");
    }

    /// <summary>
    /// Enters someone and waits until the board or the starfield shows them. Calls to a page arrive in order, so
    /// anything sent before, confetti included, has arrived.
    /// </summary>
    protected static async Task ExpectCaughtUpAsync(HostScreenPage host, string name)
    {
        await TestApi.AddEntrantAsync(host.SessionId, name);
        await host.WaitForStarfieldNameAsync(name, 15000);
    }

    /// <summary>What just happened happened during the reveal, so the test checked what it meant to.</summary>
    protected static async Task ExpectStillRevealingAsync(string sessionId, string what) =>
        Assert.AreEqual("Revealing", (await TestApi.DrawStateAsync(sessionId))!.State, $"The reveal ended before {what}.");

    /// <summary>
    /// CAP-07-BR-11: near black on near white, no color, and the 4-module margin a QR code needs all around
    /// (ISO/IEC 18004), give or take the edge pixel.
    /// </summary>
    protected static async Task ExpectReadableQrAsync(HostScreenPage host, string where)
    {
        await Expect(host.QrCode).ToBeInViewportAsync(new() { Ratio = 1 });
        var qr = await LookChecks.ReadQrAsync(host.QrCode);
        Assert.IsLessThanOrEqualTo(40, qr.Ink, $"{where}: not dark. {qr}");
        Assert.IsGreaterThanOrEqualTo(250, qr.Paper, $"{where}: not white. {qr}");
        Assert.AreEqual(0, qr.Colored, $"{where}: colored pixels. {qr}");
        foreach (var margin in qr.Margins)
        {
            Assert.IsGreaterThanOrEqualTo(3.7, margin, $"{where}: margins {string.Join(", ", qr.Margins)} modules.");
        }
    }
}
