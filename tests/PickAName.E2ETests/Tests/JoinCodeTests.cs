using System.Text.RegularExpressions;
using PickAName.E2ETests.Fixtures;
using PickAName.E2ETests.PageObjects;

namespace PickAName.E2ETests.Tests;

/// <summary>
/// Joining with a typed code (CAP-04-UC-04) and what the host screen shows for it (CAP-03-BR-16, UC-06),
/// through the screens (join-code plan Phase 1). The test's own browser is the host; each phone is its own
/// browser. All of them reach the stack over one connection, and the reset before each test clears its
/// wrong-code count. The rules themselves (what counts, when a wait ends) are unit-tested.
/// </summary>
[TestClass]
public class JoinCodeTests : PlaywrightTestBase
{
    private const string HolidayParty = "Holiday Party 2026";

    private const string Warn06 = "Can't reach Pick-a-Name right now. Check your connection and try again.";
    private const string Warn07 = "Enter the 6-digit code shown on the host's screen.";
    private const string Warn08 = "No session is using that code. Check the code and try again.";
    private const string Warn09 =
        "Too many wrong codes from this network. Scan the QR code instead, or try again in 1 minute.";

    // ---------------------------------------------------------------------------------------------
    // The home page (CAP-04-UC-04)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_04_32_TypingTheCodeLeadsToTheEntryForm()
    {
        var host = await CreateAsync(HolidayParty);
        var shown = await host.JoinCodeTextAsync();
        var digits = Digits(shown);

        foreach (var (typed, name) in new[] { (digits, "Ana"), (shown, "Ben"), ($"{digits[..3]}-{digits[3..]}", "Cy") })
        {
            var page = await NewPhoneAsync();
            var addresses = new List<string>();
            page.FrameNavigated += (_, frame) => addresses.Add(frame.Url);
            page.Request += (_, request) => addresses.Add(request.Url);
            var home = new HomePage(page);
            await home.OpenInteractiveAsync();

            await home.JoinWithCodeAsync(typed);

            var phone = new EntryPage(page);
            await Expect(phone.Form).ToBeVisibleAsync();
            await Expect(phone.SessionName).ToHaveTextAsync($"Session: {HolidayParty}");
            await Expect(page).ToHaveURLAsync(EntryPage.JoinUrl(host.SessionId));
            Assert.IsFalse(addresses.Any(a => a.Contains(digits, StringComparison.Ordinal)), "The code was in an address.");

            // Entering works as in AC-04-03.
            await phone.EnterAsync(name);
            await Expect(host.EntrantListNames.First).ToHaveTextAsync(name);
        }

        await Expect(host.EntrantCount).ToHaveTextAsync("3");
    }

    [TestMethod]
    public async Task AC_04_34_35_RefusalsShowUnderTheFieldAndKeepWhatWasTyped()
    {
        var page = await NewPhoneAsync();
        var home = new HomePage(page);
        await home.OpenInteractiveAsync();
        var submit = 0;

        // AC-04-34: empty, too short, too long, a letter O.
        foreach (var typed in new[] { "", "48291", "4829134", "48291O" })
        {
            await home.JoinWithCodeAsync(typed);
            await home.ExpectRefusalAsync(++submit, Warn07);
            await Expect(home.JoinCodeInput).ToHaveValueAsync(typed);
        }

        // Editing the code clears the refusal.
        await home.JoinCodeInput.FillAsync("111111");
        await Expect(home.JoinCodeError).ToHaveCountAsync(0);

        // AC-04-35: nothing is live, so no code is right. The same refusal again is shown again.
        await home.JoinButton.ClickAsync();
        await home.ExpectRefusalAsync(++submit, Warn08);
        await home.JoinButton.ClickAsync();
        await home.ExpectRefusalAsync(++submit, Warn08);
        await Expect(home.JoinCodeInput).ToHaveValueAsync("111111");
        await Expect(page).ToHaveURLAsync($"{BaseUrl}/");

        // Under the field.
        var field = (await home.JoinCodeInput.BoundingBoxAsync())!;
        var refusal = (await home.JoinCodeError.BoundingBoxAsync())!;
        Assert.IsGreaterThanOrEqualTo(field.Y + field.Height, refusal.Y);
        await Expect(home.JoinCodeError).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    [TestMethod]
    public async Task AC_04_37_EachBrowserGetsWhatItsJoinLinkWouldShow()
    {
        var host = await CreateAsync(HolidayParty);
        var code = await host.JoinCodeTextAsync();
        var sessionId = host.SessionId;

        // A phone with an entry: the entered view.
        var phonePage = await NewPhoneAsync();
        var phone = new EntryPage(phonePage);
        await phone.OpenFormAsync(sessionId);
        await phone.EnterAsync("Sam");
        var phoneHome = new HomePage(phonePage);
        await phoneHome.OpenInteractiveAsync();
        await phoneHome.JoinWithCodeAsync(code);
        await Expect(phone.EnteredName).ToHaveTextAsync("Sam");

        // The session's host browser: the host screen.
        var hostTab = await NewTabAsync();
        var hostHome = new HomePage(hostTab);
        await hostHome.OpenInteractiveAsync();
        await hostHome.JoinWithCodeAsync(code);
        await Expect(new HostScreenPage(hostTab).SessionName).ToHaveTextAsync(HolidayParty);

        // A browser hosting another session: the entry form.
        var otherPage = await NewDeviceAsync();
        var otherForm = new CreateSessionPage(otherPage);
        await otherForm.OpenAsync();
        await otherForm.CreateAsync("Team Lunch");
        var otherHome = new HomePage(otherPage);
        await otherHome.OpenInteractiveAsync();
        await otherHome.JoinWithCodeAsync(code);
        var entry = new EntryPage(otherPage);
        await Expect(entry.Form).ToBeVisibleAsync();
        await Expect(entry.SessionName).ToHaveTextAsync($"Session: {HolidayParty}");
        CollectionAssert.AreEqual(new[] { "Sam" }, (await TestApi.EntrantNamesAsync(sessionId)).ToArray());
    }

    [TestMethod]
    public async Task AC_04_38_40_TooManyWrongCodesWaitButTheLinkStillWorks()
    {
        var host = await CreateAsync(HolidayParty);
        var right = Digits(await host.JoinCodeTextAsync());
        // The one live session has the right code, so any other is wrong.
        var wrong = right == "111111" ? "222222" : "111111";
        var page = await NewPhoneAsync();
        var home = new HomePage(page);
        await home.OpenInteractiveAsync();

        await home.JoinCodeInput.FillAsync(wrong);
        for (var submit = 1; submit <= 30; submit++)
        {
            await home.JoinButton.ClickAsync();
            await home.ExpectRefusalAsync(submit, Warn08);
        }

        await home.JoinWithCodeAsync(right);
        await home.ExpectRefusalAsync(31, Warn09);
        await Expect(home.JoinCodeInput).ToHaveValueAsync(right);

        // AC-04-40: the join link still opens the form, and entering works.
        var phone = new EntryPage(page);
        await phone.OpenFormAsync(host.SessionId);
        await phone.EnterAsync("Sam");
        await Expect(host.EntrantCount).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task AC_04_43_JoinWithTheConnectionDownShowsWarn06()
    {
        var host = await CreateAsync(HolidayParty);
        var code = await host.JoinCodeTextAsync();
        var page = await NewPhoneAsync();
        var connection = await CircuitConnection.InterceptAsync(page);
        var home = new HomePage(page);
        await home.OpenInteractiveAsync();
        await home.JoinCodeInput.FillAsync("111111");
        await Expect(home.OfflineNote).ToBeHiddenAsync();

        await connection.DropAsync();

        await Expect(home.OfflineNote).ToBeVisibleAsync();
        await Expect(home.OfflineNote).ToHaveTextAsync(Warn06);
        await Expect(page.GetByTestId("reconnect-message")).ToBeHiddenAsync();
        // By a tap (stopped at the browser) and by Enter (a submit that can't reach the server).
        await home.JoinButton.ClickAsync(new() { Force = true });
        await home.JoinCodeInput.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync($"{BaseUrl}/");
        await Expect(home.JoinCodeInput).ToHaveValueAsync("111111");

        // Typed while still down: the server never hears it, and Join still sends it once back (plan A6).
        await home.JoinCodeInput.FillAsync(code);
        await connection.RestoreAsync();
        await Expect(home.OfflineNote).ToBeHiddenAsync();
        await Expect(home.JoinCodeInput).ToHaveValueAsync(code);
        await home.JoinButton.ClickAsync();

        await Expect(new EntryPage(page).Form).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(EntryPage.JoinUrl(host.SessionId));
    }

    [TestMethod]
    public async Task AC_04_44_TheCodeBoxComesFirst()
    {
        var page = await NewDeviceAsync();
        await page.SetViewportSizeAsync(375, 667);
        var home = new HomePage(page);
        await home.OpenInteractiveAsync();

        // Without scrolling, above Let's Get Started, with the number pad.
        await Expect(home.JoinCodeInput).ToBeInViewportAsync(new() { Ratio = 1 });
        await Expect(home.JoinButton).ToBeInViewportAsync(new() { Ratio = 1 });
        await Expect(home.JoinCodeInput).ToHaveAttributeAsync("inputmode", "numeric");
        await Expect(home.JoinCodeInput).ToBeEnabledAsync();
        await ExpectAboveAsync(home.JoinCodeInput, home.GetStarted);
        await ExpectAboveAsync(home.JoinButton, home.GetStarted);

        // CAP-04-DEC-20: a browser that hosts a session sees CAP-03-WARN-03 first.
        var form = new CreateSessionPage(page);
        await form.OpenAsync();
        await form.CreateAsync(HolidayParty);
        await home.OpenInteractiveAsync();
        await Expect(home.GetStarted).ToHaveCountAsync(0);
        await ExpectAboveAsync(home.AlreadyHosting, home.JoinCodeInput);
        await ExpectAboveAsync(home.AlreadyHosting, home.JoinButton);
    }

    // ---------------------------------------------------------------------------------------------
    // The host screen (CAP-03-BR-15 to BR-17)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    public async Task AC_03_37_38_BothViewsAndEveryTabShowTheCode()
    {
        var host = await CreateAsync(HolidayParty);
        var code = await host.JoinCodeTextAsync();
        // The site's own address, without the scheme (CAP-03-BR-16). A local stack has no "www.".
        var instructions = new Regex($"^\\s*Go to {Regex.Escape(new Uri(BaseUrl).Authority)} and enter\\s+{code}\\s");

        await host.ExpectEnlargedAsync();
        await ExpectInstructionsAsync(host, instructions);

        // At 1440×900 in the enlarged QR view the code is the largest text on the screen.
        var codeSize = await host.JoinCode.EvaluateAsync<double>("e => parseFloat(getComputedStyle(e).fontSize)");
        var largestOther = await Page.EvaluateAsync<double>("""
            () => {
              const code = document.querySelector('[data-testid="join-code"]');
              const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
              let largest = 0;
              while (walker.nextNode()) {
                const element = walker.currentNode.parentElement;
                if (!walker.currentNode.data.trim() || code.contains(element) || !element.checkVisibility()) continue;
                largest = Math.max(largest, parseFloat(getComputedStyle(element).fontSize));
              }
              return largest;
            }
            """);
        Assert.IsGreaterThan(largestOther, codeSize, $"The code is {codeSize}px; other text is {largestOther}px.");

        // AC-03-38: a second tab, both views, a refresh.
        var secondTab = await NewTabAsync();
        await new JoinPage(secondTab).OpenAsync(host.SessionId);
        var second = new HostScreenPage(secondTab);
        await Expect(second.JoinCode).ToHaveTextAsync(code);

        await host.ShrinkQrAsync();
        await second.ExpectStandardAsync();
        await ExpectInstructionsAsync(host, instructions);
        await Expect(second.JoinCode).ToHaveTextAsync(code);

        await Page.ReloadAsync();
        await host.ExpectStandardAsync();
        await Expect(host.JoinCode).ToHaveTextAsync(code);
        await host.EnlargeQrAsync();
        await Expect(host.JoinCode).ToHaveTextAsync(code);
    }

    [TestMethod]
    public async Task AC_03_39_CopyLinkCopiesTheJoinLink()
    {
        await Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);
        var host = await CreateAsync(HolidayParty);
        var link = $"{BaseUrl}/join/{host.SessionId}";

        await ExpectCopiesAsync(host, link);
        await host.ShrinkQrAsync();
        await ExpectCopiesAsync(host, link);
    }

    [TestMethod]
    [DataRow(1440, 900)]
    [DataRow(375, 667)]
    public async Task AC_03_40_ARefusedCopyShowsTheLinkUntilClosed(int width, int height)
    {
        await Page.SetViewportSizeAsync(width, height);
        await Page.AddInitScriptAsync("""
            Object.defineProperty(navigator, 'clipboard', {
              value: { writeText: () => Promise.reject(new DOMException('Write permission denied.', 'NotAllowedError')) }
            });
            """);
        var host = await CreateAsync(HolidayParty);
        var link = $"{BaseUrl}/join/{host.SessionId}";

        await host.ExpectEnlargedAsync();
        await ExpectRefusedCopyAsync(host, link);

        // It stays while the screen changes behind it.
        await host.CopyLink.ClickAsync();
        await TestApi.AddEntrantAsync(host.SessionId, "Ana");
        await Expect(host.EntrantCount).ToHaveTextAsync("1");
        await Expect(host.CopyFailed).ToBeVisibleAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(host.CopyFailed).ToBeHiddenAsync();

        await host.ShrinkQrAsync();
        await ExpectRefusedCopyAsync(host, link);
    }

    // ---------------------------------------------------------------------------------------------

    private static string Digits(string shown) => shown.Replace(" ", "", StringComparison.Ordinal);

    private async Task<HostScreenPage> CreateAsync(string? name)
    {
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();
        return await form.CreateAsync(name);
    }

    /// <summary>AC-03-37: the instructions with the code, and the join link nowhere as text.</summary>
    private static async Task ExpectInstructionsAsync(HostScreenPage host, Regex instructions)
    {
        await Expect(host.JoinInstructions).ToHaveTextAsync(instructions, new() { UseInnerText = true });
        await Expect(host.Page.Locator("body")).Not.ToContainTextAsync("/join/", new() { UseInnerText = true });
        await Expect(host.CopyFailed).ToBeHiddenAsync();
    }

    /// <summary>AC-03-39: the clipboard holds the link and CAP-03-WARN-06 shows.</summary>
    private static async Task ExpectCopiesAsync(HostScreenPage host, string link)
    {
        await host.Page.EvaluateAsync("() => navigator.clipboard.writeText('nothing copied yet')");
        await Expect(host.LinkCopied).ToHaveTextAsync("");

        await host.CopyLink.ClickAsync();

        await Expect(host.LinkCopied).ToHaveTextAsync("Link copied.");
        await Expect(host.LinkCopied).ToBeInViewportAsync(new() { Ratio = 1 });
        Assert.AreEqual(link, await host.Page.EvaluateAsync<string>("() => navigator.clipboard.readText()"));
        await Expect(host.CopyFailed).ToBeHiddenAsync();
    }

    /// <summary>AC-03-40: CAP-03-WARN-07 with the whole link, selected and on screen, until Close.</summary>
    private static async Task ExpectRefusedCopyAsync(HostScreenPage host, string link)
    {
        await host.CopyLink.ClickAsync();

        await Expect(host.CopyFailed).ToBeInViewportAsync(new() { Ratio = 1 });
        await Expect(host.CopyFailed).ToContainTextAsync("Couldn't copy the link. Select it here and copy it:");
        await Expect(host.CopyFailedLink).ToHaveValueAsync(link);
        // Nothing covers or cuts it off: the browser finds the message at its own corners.
        Assert.IsTrue(await host.CopyFailed.EvaluateAsync<bool>("""
            e => {
              const r = e.getBoundingClientRect();
              return [[r.left + 8, r.top + 8], [r.right - 8, r.top + 8], [r.left + 8, r.bottom - 8], [r.right - 8, r.bottom - 8]]
                .every(([x, y]) => e.contains(document.elementFromPoint(x, y)));
            }
            """), "The message is covered or cut off.");
        var field = await host.CopyFailedLink.EvaluateAsync<string>(
            "e => e.scrollHeight <= e.clientHeight + 1 && e.scrollWidth <= e.clientWidth + 1 ? e.value.substring(e.selectionStart, e.selectionEnd) : 'cut off'");
        Assert.AreEqual(link, field, "The whole link isn't shown and selected.");
        await Expect(host.LinkCopied).ToHaveTextAsync("");

        await host.CopyFailedClose.ClickAsync();
        await Expect(host.CopyFailed).ToBeHiddenAsync();
    }

    private static async Task ExpectAboveAsync(ILocator upper, ILocator lower)
    {
        var above = (await upper.BoundingBoxAsync())!;
        var below = (await lower.BoundingBoxAsync())!;
        Assert.IsLessThanOrEqualTo(below.Y, above.Y + above.Height);
    }
}
