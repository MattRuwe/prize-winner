using TemplateApp.E2ETests.Fixtures;
using TemplateApp.E2ETests.PageObjects;

namespace TemplateApp.E2ETests.Tests;

/// <summary>CAP-02: what a person may open, and what they see when they may not.</summary>
[TestClass]
[TestCategory("Critical")]
public class AuthorizationTests : PlaywrightTestBase
{
    [TestMethod]
    public async Task AC_02_06_AMemberIsRefusedTheUserDirectory()
    {
        await new LoginPage(Page).SignInAsAsync(TestUsers.MemberEmail);

        await Page.GotoAsync($"{BaseUrl}/admin/users");

        var shell = new AppShell(Page);
        await Expect(shell.AccessDenied).ToBeVisibleAsync();
        await Expect(new UsersPage(Page).Table).ToHaveCountAsync(0);
        await Expect(shell.UsersLink).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task UC_02_02_AnAdministratorSeesEveryoneWithTheirRoles()
    {
        await new LoginPage(Page).SignInAsAsync(TestUsers.AdminEmail);
        await WaitForCircuitAsync();

        await new AppShell(Page).UsersLink.ClickAsync();

        var users = new UsersPage(Page);
        await Expect(users.RowFor(TestUsers.AdminEmail)).ToContainTextAsync("Administrator");
        await Expect(users.RowFor(TestUsers.MemberEmail)).ToContainTextAsync("Member");
    }
}
