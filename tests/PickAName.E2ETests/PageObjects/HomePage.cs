using PickAName.E2ETests.Fixtures;

namespace PickAName.E2ETests.PageObjects;

/// <summary>The home page at <c>/</c> (CAP-03 UI table, Home row).</summary>
public sealed class HomePage(IPage page)
{
    public ILocator Root => page.GetByTestId("home");

    public ILocator GetStarted => page.GetByTestId("get-started");

    /// <summary>CAP-03-WARN-04 above Let's Get Started.</summary>
    public ILocator SessionEnded => Root.GetByTestId("session-ended");

    /// <summary>CAP-03-WARN-03 and its two choices.</summary>
    public ILocator AlreadyHosting => Root.GetByTestId("already-hosting");

    public ILocator AlreadyHostingMessage => Root.GetByTestId("already-hosting-message");

    public ILocator ReturnToSession => Root.GetByTestId("return-to-session");

    public ILocator EndAndStartNew => Root.GetByTestId("end-and-start-new");

    /// <summary>Joining with a code (CAP-04-UC-04; JoinCodeForm.razor).</summary>
    public ILocator JoinCodeForm => Root.GetByTestId("join-code-form");

    public ILocator JoinCodeInput => JoinCodeForm.GetByLabel("Join code");

    public ILocator JoinButton => JoinCodeForm.GetByTestId("join-code-button");

    /// <summary>CAP-04-WARN-07 to WARN-09, under the field.</summary>
    public ILocator JoinCodeError => JoinCodeForm.GetByTestId("join-code-error");

    /// <summary>CAP-04-WARN-06, beside Join while the connection is down.</summary>
    public ILocator OfflineNote => JoinCodeForm.GetByTestId("offline-note");

    /// <summary>Types a code and chooses Join. The caller asserts what follows.</summary>
    public async Task JoinWithCodeAsync(string code)
    {
        await JoinCodeInput.FillAsync(code);
        await Assertions.Expect(JoinCodeInput).ToHaveValueAsync(code);
        await JoinButton.ClickAsync();
    }

    /// <summary>
    /// Waits for the answer to this page's nth submit (from 1): a repeated refusal has the same words, and
    /// only its number tells it from the one before.
    /// </summary>
    public async Task ExpectRefusalAsync(int submit, string message)
    {
        await Assertions.Expect(JoinCodeError).ToHaveAttributeAsync("data-submit",
            submit.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await Assertions.Expect(JoinCodeError).ToHaveTextAsync(message);
    }

    public async Task<IResponse?> OpenAsync() => await page.GotoAsync($"{TestConfig.BaseUrl}/");

    /// <summary>Opens the page and waits for its circuit, so what it decides there has been decided.</summary>
    public async Task OpenInteractiveAsync()
    {
        await OpenAsync();
        await WaitInteractiveAsync();
    }

    public Task WaitInteractiveAsync() =>
        Assertions.Expect(Root).ToHaveAttributeAsync("data-interactive", "yes");
}
