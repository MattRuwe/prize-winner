namespace PickAName.E2ETests.Fixtures;

/// <summary>
/// Every E2E test class derives from this. Each test gets a reset stack, a fresh browser
/// context, and console output from the page in the test log.
/// </summary>
public abstract class PlaywrightTestBase
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private IBrowserContext? _context;
    private readonly List<IBrowserContext> _otherDevices = [];

    /// <summary>The day every test starts on as far as seasons go: no look is in season (more-looks plan B4).</summary>
    protected const string OutOfSeason = "2026-03-15";

    protected IPage Page { get; private set; } = null!;

    /// <summary>The test's browser. A second page in it is another tab of the same browser.</summary>
    protected IBrowserContext Context => _context!;

    protected static string BaseUrl => TestConfig.BaseUrl;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        await StackReset.ResetAsync();
        await TestApi.SetSeasonDayAsync(OutOfSeason);

        // Every state change in Blazor Server is a round trip over the circuit's WebSocket, which
        // Playwright cannot see, and the suite often runs several stacks on one machine. Five
        // seconds, Playwright's default, is the wrong order of magnitude for that.
        Assertions.SetDefaultExpectTimeout(15000);

        _playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new() { Headless = TestConfig.Headless });
        _context = await _browser.NewContextAsync(new() { ViewportSize = new() { Width = 1440, Height = 900 } });
        Page = await NewTabAsync();
    }

    /// <summary>Another tab of the test's browser: same cookies, same localStorage.</summary>
    protected async Task<IPage> NewTabAsync()
    {
        var page = await _context!.NewPageAsync();
        Log(page, "tab");
        return page;
    }

    /// <summary>
    /// A page in a separate browser context: another browser or device, with its own cookies and
    /// localStorage. Closed with the test (CAP-03 pre-build review Phase 3, m6).
    /// </summary>
    protected async Task<IPage> NewDeviceAsync()
    {
        var context = await _browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1440, Height = 900 } });
        _otherDevices.Add(context);
        var page = await context.NewPageAsync();
        Log(page, "device");
        return page;
    }

    /// <summary>
    /// A phone: a separate browser (<see cref="NewDeviceAsync"/>) at a phone's size, 390 × 844 (CAP-04
    /// plan Phase 2). Its own cookies, so its own device for CAP-04-BR-03.
    /// </summary>
    protected async Task<IPage> NewPhoneAsync()
    {
        var page = await NewDeviceAsync();
        await page.SetViewportSizeAsync(390, 844);
        return page;
    }

    /// <summary>Another tab of a phone's browser (same cookies), at the phone's size; works after the phone's page closed.</summary>
    protected static async Task<IPage> NewPhoneTabAsync(IPage phone)
    {
        var page = await phone.Context.NewPageAsync();
        Log(page, "phone tab");
        await page.SetViewportSizeAsync(390, 844);
        return page;
    }

    private static void Log(IPage page, string label)
    {
        page.Console += (_, message) => Console.WriteLine($"[{label} {message.Type}] {message.Text}");
        page.PageError += (_, error) => Console.WriteLine($"[{label} error] {error}");
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        foreach (var device in _otherDevices) await device.CloseAsync();
        _otherDevices.Clear();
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
