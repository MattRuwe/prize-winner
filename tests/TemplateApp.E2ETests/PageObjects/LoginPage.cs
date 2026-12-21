using TemplateApp.E2ETests.Fixtures;

namespace TemplateApp.E2ETests.PageObjects;

/// <summary>The sign-in page (CAP-01-UC-01). Locators use data-testid, never layout or text that changes.</summary>
public sealed class LoginPage(IPage page)
{
    public ILocator Email => page.GetByTestId("login-email");
    public ILocator Password => page.GetByTestId("login-password");
    public ILocator Submit => page.GetByTestId("login-submit");
    public ILocator Error => page.GetByTestId("login-error");

    public async Task OpenAsync(string? returnUrl = null)
    {
        var url = $"{TestConfig.BaseUrl}/authentication/login";
        if (returnUrl is not null)
        {
            url += $"?returnUrl={Uri.EscapeDataString(returnUrl)}";
        }
        await page.GotoAsync(url);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }

    public async Task SignInAsync(string email, string password)
    {
        await Email.FillAsync(email);
        await Password.FillAsync(password);
        await Assertions.Expect(Submit).ToBeEnabledAsync();
        await Submit.ClickAsync();
    }

    /// <summary>Opens the page and signs in; waits until the app has landed somewhere other than the login page.</summary>
    public async Task SignInAsAsync(string email, string password = TestUsers.Password)
    {
        await OpenAsync();
        await SignInAsync(email, password);
        await page.WaitForURLAsync(url => !url.Contains("/authentication/login", StringComparison.Ordinal));
    }
}
