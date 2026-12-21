using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using TemplateApp.Core.Data;
using TemplateApp.Shared.Constants;
using TemplateApp.Shared.Contracts;

namespace TemplateApp.Tests.Integration;

/// <summary>
/// Seed:SkipDevSeed (tools/run-dev.sh --skip-seed, for a restored production copy): migrations and
/// the built-in roles still apply; the dev accounts, with their public password, do not.
/// </summary>
[TestClass]
[TestCategory("Integration")]
public class SeedTests
{
    [TestMethod]
    public async Task SkipDevSeedKeepsRolesAndLeavesOutTheDevAccounts()
    {
        var connection = await SqlServer.NewDatabaseAsync(nameof(SeedTests));
        await using var app = new AppFactory(connection).WithWebHostBuilder(b => b.UseSetting("Seed:SkipDevSeed", "true"));

        var response = await app.CreateClient().PostAsJsonAsync("/api/auth/token",
            new TokenRequest(Seeder.DevAccounts.AdminEmail, Seeder.DevAccounts.Password));
        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode, "No dev account may exist on a production copy.");

        using var scope = app.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
        {
            Assert.IsTrue(await roles.RoleExistsAsync(role), $"Built-in role {role} must still be seeded.");
        }
    }

    [TestMethod]
    public async Task ARefusedAdministratorPasswordDoesNotKeepTheSiteDown()
    {
        var connection = await SqlServer.NewDatabaseAsync(nameof(ARefusedAdministratorPasswordDoesNotKeepTheSiteDown));
        // SkipDevSeed takes the same path as production: the first administrator from configuration.
        await using var app = new AppFactory(connection).WithWebHostBuilder(b => b
            .UseSetting("Seed:SkipDevSeed", "true")
            .UseSetting("Seed:AdminEmail", "owner@example.com")
            .UseSetting("Seed:AdminPassword", "weak"));

        var response = await app.CreateClient().GetAsync("/health/live");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "The site must start without the administrator.");

        using var scope = app.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<TemplateApp.Core.Entities.AppUser>>();
        Assert.IsNull(await users.FindByEmailAsync("owner@example.com"));
    }
}
