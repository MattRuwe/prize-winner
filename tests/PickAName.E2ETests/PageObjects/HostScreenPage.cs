using System.Text.RegularExpressions;

namespace PickAName.E2ETests.PageObjects;

/// <summary>The host screen at <c>/join/{id}</c> in the host browser (CAP-03-UC-01 step 5, UC-02).</summary>
public sealed class HostScreenPage(IPage page)
{
    public IPage Page => page;

    public ILocator Root => page.GetByTestId("host-screen");

    public ILocator SessionName => Root.GetByTestId("session-name");

    public ILocator QrCode => Root.GetByTestId("qr-code");

    public ILocator JoinLink => Root.GetByTestId("join-link");

    public ILocator EntrantCount => Root.GetByTestId("entrant-count");

    public ILocator EmptyState => Root.GetByTestId("empty-state");

    public ILocator EndSession => Root.GetByTestId("end-session");

    public ILocator EndWarning => page.GetByTestId("end-warning");

    public ILocator EndConfirm => page.GetByTestId("end-confirm");

    public ILocator EndCancel => page.GetByTestId("end-cancel");

    /// <summary>
    /// The session id, from this tab's address: valid only while the host screen shows. Ending the session
    /// sends the tab home, after which this is empty, so read it into a variable first.
    /// </summary>
    public string SessionId => Regex.Match(page.Url, "/join/([A-Za-z0-9]{12})$").Groups[1].Value;

    public async Task<string> JoinLinkTextAsync()
    {
        await Assertions.Expect(JoinLink).ToBeVisibleAsync();
        return (await JoinLink.TextContentAsync())!.Trim();
    }

    /// <summary>Opens the End session confirm (CAP-03-WARN-02).</summary>
    public async Task OpenEndConfirmAsync()
    {
        await EndSession.ClickAsync();
        await Assertions.Expect(EndWarning).ToBeVisibleAsync();
    }

    /// <summary>Waits until the starfield's loop runs on a canvas in the page (pre-build review M4).</summary>
    public Task WaitForStarfieldRunningAsync() =>
        page.WaitForFunctionAsync("() => window.starfield && window.starfield.isRunning()");

    /// <summary>Waits until the starfield no longer shows this name (CAP-04-BR-11: within 2 seconds).</summary>
    public Task WaitForStarfieldNameGoneAsync(string name, float timeoutMs) =>
        page.WaitForFunctionAsync("name => !window.starfield.currentNames().includes(name)", name,
            new PageWaitForFunctionOptions { Timeout = timeoutMs });

    /// <summary>Waits until the starfield shows this name (CAP-03-BR-09: within 2 seconds).</summary>
    public Task WaitForStarfieldNameAsync(string name, float timeoutMs) =>
        page.WaitForFunctionAsync("name => window.starfield.currentNames().includes(name)", name,
            new PageWaitForFunctionOptions { Timeout = timeoutMs });
}
