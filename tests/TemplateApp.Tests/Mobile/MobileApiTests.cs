using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using TemplateApp.Core.Data;
using TemplateApp.Shared.Constants;
using TemplateApp.Shared.Contracts;
using TemplateApp.Tests.Integration;

namespace TemplateApp.Tests.Mobile;

/// <summary>The mobile API takes a bearer token, and only a bearer token.</summary>
[TestClass]
[TestCategory("Integration")]
public class MobileApiTests
{
    private static AppFactory _app = null!;

    [ClassInitialize]
    public static async Task StartAsync(TestContext _) =>
        _app = new AppFactory(await SqlServer.NewDatabaseAsync(nameof(MobileApiTests)));

    [ClassCleanup]
    public static async Task StopAsync() => await _app.DisposeAsync();

    [TestMethod]
    public async Task MeAnswersWithTheTokensOwner()
    {
        var client = _app.CreateClient();
        var token = await TokenSignInTests.AccessTokenAsync(client, Seeder.DevAccounts.MemberEmail);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var me = await client.GetFromJsonAsync<CurrentUserResponse>("/api/mobile/me");

        Assert.AreEqual(Seeder.DevAccounts.MemberEmail, me!.Email);
        CollectionAssert.AreEqual(new[] { Roles.Member }, me.Roles.ToList());
        CollectionAssert.AreEqual(new[] { Permissions.Dashboard }, me.Permissions.ToList());
    }

    [TestMethod]
    public async Task MeWithoutATokenIs401()
    {
        var response = await _app.CreateClient().GetAsync("/api/mobile/me");
        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
