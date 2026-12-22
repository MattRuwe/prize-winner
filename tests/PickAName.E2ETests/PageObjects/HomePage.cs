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
