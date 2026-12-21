using TemplateApp.E2ETests.Fixtures;
using TemplateApp.E2ETests.PageObjects;

namespace TemplateApp.E2ETests.Tests.Multitenancy;

/// <summary>CAP-03: an administrator sees only their own organization's people.</summary>
[TestClass]
[TestCategory("Critical")]
public class TenantIsolationTests : PlaywrightTestBase
{
    [TestMethod]
    public async Task AC_03_08_TheDirectoryShowsOnlyTheAdministratorsOwnTenant()
    {
        await new LoginPage(Page).SignInAsAsync(TestUsers.SecondTenantAdminEmail);

        await Page.GotoAsync($"{BaseUrl}/admin/users");

        var users = new UsersPage(Page);
        await Expect(users.RowFor(TestUsers.SecondTenantAdminEmail)).ToBeVisibleAsync();
        await Expect(users.Rows).ToHaveCountAsync(1);
        await Expect(users.RowFor(TestUsers.AdminEmail)).ToHaveCountAsync(0);
    }
}
