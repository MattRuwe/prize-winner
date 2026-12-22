using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PickAName.Tests.Web;

/// <summary>
/// One hostname (plan A24): every other host is sent to App:BaseUrl's, except /health; Development never
/// redirects. Production is simulated with App:BaseUrl https://www.picka.name, as cutover sets it.
/// </summary>
[TestClass]
public class CanonicalHostTests
{
    private const string AzureHost = "https://ca-pickaname-prod.calmriver-1a2b3c4d.centralus.azurecontainerapps.io";

    private static WebApplicationFactory<Program> _production = null!;

    [ClassInitialize]
    public static void StartApp(TestContext _) =>
        _production = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("App:BaseUrl", "https://www.picka.name");
        });

    [ClassCleanup]
    public static void StopApp() => _production.Dispose();

    // Plan A24: the apex and the Azure hostname answer 301 to the same path and query on www.
    [TestMethod]
    public async Task OtherHostsRedirectToTheBaseUrlHost()
    {
        foreach (var host in new[] { "https://picka.name", AzureHost, "http://picka.name" })
        {
            var response = await Client(_production, host).GetAsync("/join/x?y=1");

            Assert.AreEqual(HttpStatusCode.MovedPermanently, response.StatusCode, host);
            Assert.AreEqual("https://www.picka.name/join/x?y=1", response.Headers.Location?.OriginalString, host);
        }
    }

    [TestMethod]
    public async Task TheCanonicalHostIsServed()
    {
        var response = await Client(_production, "https://www.picka.name").GetAsync("/");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.IsNull(response.Headers.Location);
    }

    // Plan A24: probes and the deploy check call the app by other names.
    [TestMethod]
    public async Task HealthIsNeverRedirected()
    {
        foreach (var path in new[] { "/health/live", "/health/ready", "/health/version" })
        {
            var response = await Client(_production, AzureHost).GetAsync(path);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, path);
        }
    }

    [TestMethod]
    public async Task DevelopmentNeverRedirects()
    {
        using var development = TestHelpers.TestWebApp.Create();

        var response = await Client(development, "https://picka.name").GetAsync("/join/x?y=1");

        Assert.AreNotEqual(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.IsNull(response.Headers.Location);
    }

    private static HttpClient Client(WebApplicationFactory<Program> app, string baseAddress) =>
        app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri(baseAddress),
            AllowAutoRedirect = false,
            HandleCookies = false,
        });
}
