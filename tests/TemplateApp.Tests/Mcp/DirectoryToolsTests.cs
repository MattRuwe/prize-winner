using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;
using TemplateApp.Core.Services;
using TemplateApp.Shared.Constants;
using TemplateApp.Tests.TestHelpers;
using TemplateApp.UI.Mcp;
// [opt:multitenancy]
using TemplateApp.Tests.Services;
// [/opt:multitenancy]

namespace TemplateApp.Tests.Mcp;

/// <summary>CAP-02-BR-09: an agent holds the permissions of the person it acts as, tool by tool.</summary>
[TestClass]
public class DirectoryToolsTests
{
    private static DirectoryTools Tools(params string[] roles)
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(roles.Select(r => new Claim(ClaimTypes.Role, r)), "Bearer"));
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } };
        var directory = new UserDirectoryService(
            new TestDb.Factory(),
            // [opt:multitenancy]
            UserDirectoryServiceTests.TenantFor(1),
            // [/opt:multitenancy]
            new FakeTimeProvider());
        return new DirectoryTools(directory, http);
    }

    [TestMethod]
    public async Task ListUsersIsRefusedWithoutTheUsersViewPermission()
    {
        var result = await Tools(Roles.Member).ListUsers(CancellationToken.None);
        StringAssert.Contains(result.ToString(), "users.view");
    }

    [TestMethod]
    public async Task ListUsersAnswersAnAdministrator()
    {
        var result = await Tools(Roles.Administrator).ListUsers(CancellationToken.None);
        Assert.IsInstanceOfType<IReadOnlyList<DirectoryEntry>>(result);
    }
}
