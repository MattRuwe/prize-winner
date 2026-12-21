using System.Net;
using System.Net.Http.Headers;
using System.Text;
using TemplateApp.Core.Data;
using TemplateApp.Tests.Integration;

namespace TemplateApp.Tests.Mcp;

/// <summary>AC-02-11, CAP-02-BR-11: the MCP endpoint admits only a signed-in person holding the agent permission.</summary>
[TestClass]
[TestCategory("Integration")]
public class McpEndpointTests
{
    private static AppFactory _app = null!;

    private const string Initialize = """
        {"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}
        """;

    [ClassInitialize]
    public static async Task StartAsync(TestContext _) =>
        _app = new AppFactory(await SqlServer.NewDatabaseAsync(nameof(McpEndpointTests)));

    [ClassCleanup]
    public static async Task StopAsync() => await _app.DisposeAsync();

    private static async Task<HttpResponseMessage> PostAsync(string? email)
    {
        var client = _app.CreateClient();
        if (email is not null)
        {
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", await Integration.TokenSignInTests.AccessTokenAsync(client, email));
        }
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = new StringContent(Initialize, Encoding.UTF8, "application/json") };
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");
        return await client.SendAsync(request);
    }

    [TestMethod]
    public async Task WithoutATokenIs401()
    {
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await PostAsync(null)).StatusCode);
    }

    [TestMethod]
    public async Task AMemberWithoutAgentAccessIs403()
    {
        Assert.AreEqual(HttpStatusCode.Forbidden, (await PostAsync(Seeder.DevAccounts.MemberEmail)).StatusCode);
    }

    [TestMethod]
    public async Task AnAdministratorCanConnect()
    {
        var response = await PostAsync(Seeder.DevAccounts.AdminEmail);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync());
    }
}
