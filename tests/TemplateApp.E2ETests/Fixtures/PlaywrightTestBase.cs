namespace TemplateApp.E2ETests.Fixtures;

/// <summary>
/// Every E2E test class derives from this. Each test gets a reset database, a fresh browser
/// context, and console output from the page in the test log.
/// </summary>
public abstract class PlaywrightTestBase
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private IBrowserContext? _context;

    protected IPage Page { get; private set; } = null!;

    protected static string BaseUrl => TestConfig.BaseUrl;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        await DatabaseHelper.ResetAsync();

        // Every state change in Blazor Server is a round trip over the circuit's WebSocket, which
        // Playwright cannot see, and the suite often runs several stacks on one machine. Five
        // seconds, Playwright's default, is the wrong order of magnitude for that.
        Assertions.SetDefaultExpectTimeout(15000);

        _playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new() { Headless = TestConfig.Headless });
        _context = await _browser.NewContextAsync(new() { ViewportSize = new() { Width = 1440, Height = 900 } });
        Page = await _context.NewPageAsync();
        Page.Console += (_, message) => Console.WriteLine($"[browser {message.Type}] {message.Text}");
        Page.PageError += (_, error) => Console.WriteLine($"[browser error] {error}");
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        if (_context is not null) await _context.CloseAsync();
        if (_browser is not null) await _browser.CloseAsync();
        _playwright?.Dispose();
    }

    /// <summary>
    /// Waits until the Blazor circuit has attached. The page is prerendered: inputs and buttons
    /// are in the HTML before the circuit connects, and typing into them before then is silently
    /// lost (the server never sees the value, and a Required field's submit button stays disabled).
    /// Call it after navigating, before the first interaction.
    /// </summary>
    protected async Task WaitForCircuitAsync()
    {
        try
        {
            await Page.WaitForLoadStateAsync(LoadState.NetworkIdle, new() { Timeout = 15000 });
        }
        catch (TimeoutException)
        {
            // Best effort: a page with a long-lived request may never go idle, and a test that
            // needed the circuit still fails on its next assertion.
        }
    }

    /// <summary>Asserts with Expect, which waits for the value to arrive over the circuit. Never read and compare.</summary>
    protected static ILocatorAssertions Expect(ILocator locator) => Assertions.Expect(locator);

    protected static IPageAssertions Expect(IPage page) => Assertions.Expect(page);
}
