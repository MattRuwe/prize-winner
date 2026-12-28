using System.Text.RegularExpressions;

namespace PickAName.E2ETests.PageObjects;

/// <summary>
/// The host screen at <c>/join/{id}</c> in the host browser (CAP-03-UC-01 step 5, UC-02), in any
/// look. The names, which the specs call the starfield, are on the name board (<c>window.nameboard</c>).
/// </summary>
public sealed class HostScreenPage(IPage page)
{
    public IPage Page => page;

    public ILocator Root => page.GetByTestId("host-screen");

    public ILocator SessionName => Root.GetByTestId("session-name");

    public ILocator QrCode => Root.GetByTestId("qr-code");

    /// <summary>"Go to picka.name and enter 482 913", with Copy link (CAP-03-BR-16, BR-17).</summary>
    public ILocator JoinInstructions => Root.GetByTestId("join-instructions");

    /// <summary>The join code as shown, "482 913".</summary>
    public ILocator JoinCode => Root.GetByTestId("join-code");

    public ILocator CopyLink => Root.GetByTestId("copy-link");

    /// <summary>CAP-03-WARN-06's live region: empty until a copy.</summary>
    public ILocator LinkCopied => Root.GetByTestId("copy-done");

    /// <summary>CAP-03-WARN-07, in the page at all times and hidden until a copy is refused.</summary>
    public ILocator CopyFailed => Root.GetByTestId("copy-failed");

    public ILocator CopyFailedLink => Root.GetByTestId("copy-failed-link");

    public ILocator CopyFailedClose => Root.GetByTestId("copy-failed-close");

    public ILocator EntrantCount => Root.GetByTestId("entrant-count");

    public ILocator EmptyState => Root.GetByTestId("empty-state");

    public ILocator EndSession => Root.GetByTestId("end-session");

    /// <summary>Manage people, in both views (CAP-06-UC-01 step 1). The panel it opens is <see cref="ManagePeoplePanel"/>.</summary>
    public ILocator ManagePeople => Root.GetByTestId("manage-people");

    /// <summary>Shrink QR code, in the enlarged QR view (CAP-03-UC-05 step 3).</summary>
    public ILocator ShrinkQr => Root.GetByTestId("shrink-qr");

    /// <summary>Enlarge QR code, under the QR panel in the standard view (CAP-03-UC-05 step 5).</summary>
    public ILocator EnlargeQr => Root.GetByTestId("enlarge-qr");

    /// <summary>The enlarged QR view's name list, newest first (CAP-03-BR-14). Outside the rail, so page-level.</summary>
    public ILocator EntrantList => page.GetByTestId("entrant-list");

    /// <summary>The names in <see cref="EntrantList"/>, in the order shown.</summary>
    public ILocator EntrantListNames => EntrantList.GetByTestId("entrant-list-name");

    /// <summary>The name board: in the page in both views, shown only in the standard view.</summary>
    public ILocator NameBoard => page.GetByTestId("name-board");

    /// <summary>The look's own winner display in the overlay (CAP-07-BR-08).</summary>
    public ILocator WinnerCard => WinnerOverlay.GetByTestId("winner-card");

    /// <summary>The winner's name on <see cref="WinnerCard"/>.</summary>
    public ILocator WinnerName => WinnerCard.GetByTestId("winner-name");

    /// <summary>The layer confetti falls in (CAP-07-BR-09).</summary>
    public ILocator Confetti => page.GetByTestId("confetti");

    /// <summary>Show Winner (CAP-05-UC-01).</summary>
    public ILocator ShowWinner => Root.GetByTestId("show-winner");

    /// <summary>CAP-05-WARN-01 beside Show Winner.</summary>
    public ILocator PoolResetNotice => Root.GetByTestId("pool-reset-notice");

    /// <summary>The winner overlay's live region: empty with no winner; once landed, <see cref="WinnerCard"/>.</summary>
    public ILocator WinnerOverlay => page.GetByTestId("winner-overlay");

    public ILocator EndWarning => page.GetByTestId("end-warning");

    public ILocator EndConfirm => page.GetByTestId("end-confirm");

    public ILocator EndCancel => page.GetByTestId("end-cancel");

    /// <summary>
    /// The session id, from this tab's address: valid only while the host screen shows. Ending the session
    /// sends the tab home, after which this is empty, so read it into a variable first.
    /// </summary>
    public string SessionId => Regex.Match(page.Url, "/join/([A-Za-z0-9]{12})$").Groups[1].Value;

    /// <summary>The full join link, which only Copy link holds (CAP-03-BR-16).</summary>
    public async Task<string> JoinLinkTextAsync()
    {
        await Assertions.Expect(CopyLink).ToBeVisibleAsync();
        return (await CopyLink.GetAttributeAsync("data-copy-link"))!;
    }

    /// <summary>The join code as shown, checked to be two groups of three digits (CAP-03-BR-16).</summary>
    public async Task<string> JoinCodeTextAsync()
    {
        await Assertions.Expect(JoinCode).ToHaveTextAsync(new Regex("^[0-9]{3} [0-9]{3}$"));
        return (await JoinCode.TextContentAsync())!.Trim();
    }

    /// <summary>
    /// Waits until this tab shows the enlarged QR view (CAP-03-BR-14): Shrink QR code, the name list, no
    /// Show Winner, no name board.
    /// </summary>
    public async Task ExpectEnlargedAsync(float? timeoutMs = null)
    {
        await Assertions.Expect(Root).ToHaveClassAsync(new Regex(@"\bhost-enlarged\b"), new() { Timeout = timeoutMs });
        await Assertions.Expect(ShrinkQr).ToBeVisibleAsync(new() { Timeout = timeoutMs });
        await Assertions.Expect(EntrantList).ToHaveCountAsync(1, new() { Timeout = timeoutMs });
        await Assertions.Expect(ShowWinner).ToHaveCountAsync(0, new() { Timeout = timeoutMs });
        await Assertions.Expect(EnlargeQr).ToHaveCountAsync(0, new() { Timeout = timeoutMs });
        await Assertions.Expect(NameBoard).ToBeHiddenAsync(new() { Timeout = timeoutMs });
    }

    /// <summary>
    /// Waits until this tab shows the standard view (CAP-03-UC-05 step 4): the name board, Show
    /// Winner and Enlarge QR code, no name list.
    /// </summary>
    public async Task ExpectStandardAsync(float? timeoutMs = null)
    {
        await Assertions.Expect(Root).ToHaveClassAsync(new Regex(@"\bhost-standard\b"), new() { Timeout = timeoutMs });
        await Assertions.Expect(EnlargeQr).ToBeVisibleAsync(new() { Timeout = timeoutMs });
        await Assertions.Expect(ShowWinner).ToBeVisibleAsync(new() { Timeout = timeoutMs });
        await Assertions.Expect(ShrinkQr).ToHaveCountAsync(0, new() { Timeout = timeoutMs });
        await Assertions.Expect(EntrantList).ToHaveCountAsync(0, new() { Timeout = timeoutMs });
        await Assertions.Expect(NameBoard).ToBeVisibleAsync(new() { Timeout = timeoutMs });
    }

    /// <summary>Presses Shrink QR code and returns once this tab shows the standard view (CAP-03-UC-05 steps 3, 4).</summary>
    public async Task ShrinkQrAsync()
    {
        await ShrinkQr.ClickAsync();
        await ExpectStandardAsync();
    }

    /// <summary>Presses Enlarge QR code and returns once this tab shows the enlarged QR view (CAP-03-UC-05 step 5).</summary>
    public async Task EnlargeQrAsync()
    {
        await Assertions.Expect(EnlargeQr).ToBeEnabledAsync();
        await EnlargeQr.ClickAsync();
        await ExpectEnlargedAsync();
    }

    /// <summary>The QR code's rendered width in CSS pixels, read once the view has settled.</summary>
    public async Task<double> QrWidthAsync()
    {
        await Assertions.Expect(QrCode).ToBeVisibleAsync();
        return (await QrCode.BoundingBoxAsync())!.Width;
    }

    /// <summary>Opens the End session confirm (CAP-03-WARN-02).</summary>
    public async Task OpenEndConfirmAsync()
    {
        await EndSession.ClickAsync();
        await Assertions.Expect(EndWarning).ToBeVisibleAsync();
    }

    /// <summary>Presses Show Winner and returns once this tab shows the reveal (CAP-05-UC-01 steps 1-4).</summary>
    public async Task ShowWinnerAsync()
    {
        await Assertions.Expect(ShowWinner).ToBeEnabledAsync();
        await ShowWinner.ClickAsync();
        await ExpectRevealingAsync();
    }

    /// <summary>
    /// Waits until this tab shows a reveal: the session Revealing, the starfield cycling, no overlay and
    /// no winner highlighted (CAP-05-BR-07). Used while the reveal still plays.
    /// </summary>
    public async Task ExpectRevealingAsync(float? timeoutMs = null)
    {
        await Assertions.Expect(Root).ToHaveAttributeAsync("data-draw-state", "Revealing", new() { Timeout = timeoutMs });
        await page.WaitForFunctionAsync("() => window.nameboard.isRevealing()", null, new() { Timeout = timeoutMs });
        await Assertions.Expect(WinnerOverlay).ToHaveTextAsync("");
        Assert.IsNull(await page.EvaluateAsync<string?>("() => window.nameboard.currentWinner()"), "A winner is highlighted during the reveal.");
    }

    /// <summary>Waits for a landing (the overlay with a name) and returns the winner's name, read from the overlay.</summary>
    public async Task<string> WaitForLandingAsync()
    {
        await Assertions.Expect(WinnerName).ToHaveTextAsync(new Regex(".+"));
        return (await WinnerName.TextContentAsync())!.Trim();
    }

    /// <summary>Waits until this tab shows this winner: the overlay, the starfield's highlight, Ready (CAP-05-UC-01 step 6).</summary>
    public async Task ExpectWinnerAsync(string name, float? timeoutMs = null)
    {
        await Assertions.Expect(WinnerName).ToHaveTextAsync(name, new() { Timeout = timeoutMs });
        await Assertions.Expect(Root).ToHaveAttributeAsync("data-draw-state", "Ready", new() { Timeout = timeoutMs });
        await page.WaitForFunctionAsync("name => window.nameboard.currentWinner() === name", name, new() { Timeout = timeoutMs });
    }

    /// <summary>Waits until this tab shows no winner: no overlay text and nothing highlighted (CAP-05-UC-03 step 2).</summary>
    public async Task ExpectNoWinnerAsync(float? timeoutMs = null)
    {
        await Assertions.Expect(WinnerOverlay).ToHaveTextAsync("", new() { Timeout = timeoutMs });
        await page.WaitForFunctionAsync("() => window.nameboard.currentWinner() === null", null, new() { Timeout = timeoutMs });
    }

    /// <summary>The name board's last highlight changes, in ms on the page's clock (NF-ACC-02). Read once settled.</summary>
    public async Task<double[]> HighlightChangesAsync() =>
        await page.EvaluateAsync<double[]>("() => window.nameboard.highlightChanges()");

    /// <summary>Waits until the name board runs in the page (pre-build review M4).</summary>
    public Task WaitForStarfieldRunningAsync() =>
        page.WaitForFunctionAsync("() => window.nameboard && window.nameboard.isRunning()");

    /// <summary>Waits until the name board no longer shows this name (CAP-04-BR-11: within 2 seconds).</summary>
    public Task WaitForStarfieldNameGoneAsync(string name, float timeoutMs) =>
        page.WaitForFunctionAsync("name => !window.nameboard.currentNames().includes(name)", name,
            new PageWaitForFunctionOptions { Timeout = timeoutMs });

    /// <summary>Waits until the name board shows this name (CAP-03-BR-09, CAP-07-BR-07: within 2 seconds).</summary>
    public Task WaitForStarfieldNameAsync(string name, float timeoutMs) =>
        page.WaitForFunctionAsync("name => window.nameboard.currentNames().includes(name)", name,
            new PageWaitForFunctionOptions { Timeout = timeoutMs });
}
