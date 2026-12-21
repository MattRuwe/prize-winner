using TemplateApp.E2ETests.Fixtures;
using TemplateApp.E2ETests.PageObjects;

namespace TemplateApp.E2ETests.Tests;

/// <summary>CAP-01: signing in and out through the browser.</summary>
[TestClass]
[TestCategory("Critical")]
public class AuthenticationTests : PlaywrightTestBase
{
    [TestMethod]
    public async Task AC_01_01_ThePersonSignsInAndSeesTheirName()
    {
        var login = new LoginPage(Page);
        await login.SignInAsAsync(TestUsers.AdminEmail);

        await Expect(Page).ToHaveURLAsync($"{BaseUrl}/");
        await Expect(new AppShell(Page).CurrentUser).ToHaveTextAsync(TestUsers.AdminName);
    }

    [TestMethod]
    public async Task AC_01_02_SignInIsUnavailableUntilBothFieldsAreFilled()
    {
        var login = new LoginPage(Page);
        await login.OpenAsync();

        await Expect(login.Submit).ToBeDisabledAsync();
        await login.Email.FillAsync(TestUsers.MemberEmail);
        await Expect(login.Submit).ToBeDisabledAsync();
        await login.Password.FillAsync(TestUsers.Password);
        await Expect(login.Submit).ToBeEnabledAsync();
    }

    [TestMethod]
    public async Task AC_01_03_AWrongPasswordShowsOneMessageAndStaysSignedOut()
    {
        var login = new LoginPage(Page);
        await login.OpenAsync();
        await login.SignInAsync(TestUsers.MemberEmail, "not-the-password");

        await Expect(login.Error).ToHaveTextAsync("That email and password don't match an account.");
        await Expect(new AppShell(Page).CurrentUser).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AC_01_06_SigningInFromAGatedPageReturnsToIt()
    {
        await Page.GotoAsync($"{BaseUrl}/admin/users");
        await Page.WaitForURLAsync(url => url.Contains("/authentication/login", StringComparison.Ordinal));
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        await new LoginPage(Page).SignInAsync(TestUsers.AdminEmail, TestUsers.Password);

        await Expect(Page).ToHaveURLAsync($"{BaseUrl}/admin/users");
        await Expect(new UsersPage(Page).RowFor(TestUsers.MemberEmail)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task AC_01_09_SigningOutEndsTheSession()
    {
        await new LoginPage(Page).SignInAsAsync(TestUsers.MemberEmail);
        await WaitForCircuitAsync();

        await new AppShell(Page).SignOut.ClickAsync();
        await Page.WaitForURLAsync(url => url.Contains("/authentication/login", StringComparison.Ordinal));

        // The old session must not come back on a direct visit.
        await Page.GotoAsync($"{BaseUrl}/");
        await Page.WaitForURLAsync(url => url.Contains("/authentication/login", StringComparison.Ordinal));
    }
}
