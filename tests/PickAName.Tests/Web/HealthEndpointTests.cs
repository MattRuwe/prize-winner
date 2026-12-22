using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Web;

/// <summary>
/// The health endpoints of the real web app, in process (A18). There is no database, so readiness
/// means only that the process can serve, and none of this needs Docker.
/// </summary>
[TestClass]
public class HealthEndpointTests
{
    private static WebApplicationFactory<Program> _app = null!;

    [ClassInitialize]
    public static void StartApp(TestContext _) => _app = TestWebApp.Create();

    [ClassCleanup]
    public static void StopApp() => _app.Dispose();

    // A18, PR-OPS-09: /health/ready loses its database check and answers like /health/live.
    [TestMethod]
    public async Task ReadinessAnswersWithoutADatabase()
    {
        var response = await _app.CreateClient().GetAsync("/health/ready");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("Healthy", await response.Content.ReadAsStringAsync());
    }

    // PR-OPS-09: the deploy gate calls /health/version with no credentials.
    [TestMethod]
    public async Task HealthVersionAnswersAnonymously()
    {
        var response = await _app.CreateClient().GetAsync("/health/version");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.IsNotNull(body);
        Assert.IsTrue(body.ContainsKey("sha"), "The version answer has no sha.");
    }
}
