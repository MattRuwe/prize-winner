using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using TemplateApp.Core.Data;
using TemplateApp.Core.Entities;
using TemplateApp.Shared.Contracts;
using TemplateApp.UI.Endpoints;

namespace TemplateApp.Tests.Integration;

/// <summary>CAP-01-UC-03 and its rules, through the real HTTP pipeline on a real database.</summary>
[TestClass]
[TestCategory("Integration")]
public class TokenSignInTests
{
    private static AppFactory _app = null!;

    [ClassInitialize]
    public static async Task StartAsync(TestContext _) =>
        _app = new AppFactory(await SqlServer.NewDatabaseAsync(nameof(TokenSignInTests)));

    [ClassCleanup]
    public static async Task StopAsync() => await _app.DisposeAsync();

    internal static async Task<string> AccessTokenAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/auth/token", new TokenRequest(email, Seeder.DevAccounts.Password));
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync());
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        return body!["accessToken"].ToString()!;
    }

    [TestMethod]
    public async Task AC_01_04_TheRightPasswordIssuesATokenAndRefreshToken()
    {
        var client = _app.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/token", new TokenRequest(Seeder.DevAccounts.AdminEmail, Seeder.DevAccounts.Password));

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.IsTrue(body!.ContainsKey("accessToken") && body.ContainsKey("refreshToken"));
    }

    [TestMethod]
    public async Task AC_01_03_AWrongPasswordAndAnUnknownEmailGetTheSameAnswer()
    {
        var client = _app.CreateClient();
        var wrongPassword = await client.PostAsJsonAsync("/api/auth/token", new TokenRequest(Seeder.DevAccounts.MemberEmail, "wrong-password"));
        var unknownEmail = await client.PostAsJsonAsync("/api/auth/token", new TokenRequest("nobody@example.com", "wrong-password"));

        Assert.AreEqual(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        StringAssert.Contains(await wrongPassword.Content.ReadAsStringAsync(), AccountEndpoints.InvalidCredentialsMessage);
        StringAssert.Contains(await unknownEmail.Content.ReadAsStringAsync(), AccountEndpoints.InvalidCredentialsMessage);
    }

    [TestMethod]
    public async Task AC_01_05_FiveWrongPasswordsLockTheAccount()
    {
        // Its own account, so locking it cannot disturb the other tests in this class.
        const string email = "lockout@example.com";
        using (var scope = _app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var created = await users.CreateAsync(new AppUser
            {
                UserName = email,
                Email = email,
                DisplayName = "Lockout",
                // [opt:multitenancy]
                TenantId = (await users.FindByEmailAsync(Seeder.DevAccounts.AdminEmail))!.TenantId,
                // [/opt:multitenancy]
            }, Seeder.DevAccounts.Password);
            Assert.IsTrue(created.Succeeded, string.Join("; ", created.Errors.Select(e => e.Description)));
        }

        var client = _app.CreateClient();
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            await client.PostAsJsonAsync("/api/auth/token", new TokenRequest(email, "wrong-password"));
        }

        var rightPassword = await client.PostAsJsonAsync("/api/auth/token", new TokenRequest(email, Seeder.DevAccounts.Password));

        Assert.AreEqual(HttpStatusCode.Unauthorized, rightPassword.StatusCode, "A locked account must refuse even the right password.");
        StringAssert.Contains(await rightPassword.Content.ReadAsStringAsync(), AccountEndpoints.LockedOutMessage);
    }

    [TestMethod]
    public async Task AC_01_10_ARefreshTokenDiesWithThePasswordThatIssuedIt()
    {
        const string email = "refresh@example.com";
        using (var scope = _app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var created = await users.CreateAsync(new AppUser
            {
                UserName = email,
                Email = email,
                DisplayName = "Refresh",
                // [opt:multitenancy]
                TenantId = (await users.FindByEmailAsync(Seeder.DevAccounts.AdminEmail))!.TenantId,
                // [/opt:multitenancy]
            }, Seeder.DevAccounts.Password);
            Assert.IsTrue(created.Succeeded);
        }

        var client = _app.CreateClient();
        var issued = await client.PostAsJsonAsync("/api/auth/token", new TokenRequest(email, Seeder.DevAccounts.Password));
        var refresh = (await issued.Content.ReadFromJsonAsync<Dictionary<string, object>>())!["refreshToken"].ToString()!;

        // Before the change, the refresh token works.
        Assert.AreEqual(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(refresh))).StatusCode);

        using (var scope = _app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = (await users.FindByEmailAsync(email))!;
            Assert.IsTrue((await users.ChangePasswordAsync(user, Seeder.DevAccounts.Password, "A-new-password-1")).Succeeded);
        }

        var afterChange = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(refresh));
        Assert.AreEqual(HttpStatusCode.Unauthorized, afterChange.StatusCode);
    }

    [TestMethod]
    public async Task AC_02_09_AnApiCallWithoutATokenGets401NotARedirect()
    {
        var client = _app.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.PostAsync("/api/account/logout", null);

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod]
    public async Task AC_02_10_ASignedOutVisitorToAGatedPageIsSentToSignIn()
    {
        var client = _app.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync("/admin/users");

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        StringAssert.StartsWith(response.Headers.Location!.PathAndQuery, "/authentication/login?ReturnUrl=%2Fadmin%2Fusers");
    }

    [TestMethod]
    public async Task HealthVersionAnswersAnonymously()
    {
        var response = await _app.CreateClient().GetFromJsonAsync<Dictionary<string, string>>("/health/version");
        Assert.IsTrue(response!.ContainsKey("sha"));
    }
}
