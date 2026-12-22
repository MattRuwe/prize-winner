using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Net.Http.Headers;
using PickAName.Tests.TestHelpers;
using PickAName.UI.Security;

namespace PickAName.Tests.Web;

/// <summary>
/// The host browser's credential cookie (CAP-03-BR-03; plan A4, A5), against the real app in process.
/// </summary>
[TestClass]
public partial class HostBrowserCookieTests
{
    private const string CookieName = "pan-host";

    /// <summary>A well-formed credential: 43 base64url characters.</summary>
    private const string ValidCredential = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA-_";

    private static WebApplicationFactory<Program> _app = null!;

    [ClassInitialize]
    public static void StartApp(TestContext _) => _app = TestWebApp.Create();

    [ClassCleanup]
    public static void StopApp() => _app.Dispose();

    [GeneratedRegex("^[A-Za-z0-9_-]{43}$")]
    private static partial Regex Base64Url43();

    // CAP-03-BR-03, plan A4: a page request with no cookie gets a 256-bit credential, HttpOnly,
    // SameSite=Lax, Path=/, for 30 days; Secure only over https.
    [TestMethod]
    public async Task APageRequestWithoutTheCookieGetsOne()
    {
        var response = await NewClient().GetAsync("/");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var cookie = HostCookie(response);
        Assert.IsNotNull(cookie, "No pan-host cookie on the page response.");
        Assert.IsTrue(Base64Url43().IsMatch(cookie.Value.Value!), $"Not 43 base64url characters: {cookie.Value.Value?.Length} long.");
        Assert.IsTrue(cookie.HttpOnly);
        Assert.AreEqual(Microsoft.Net.Http.Headers.SameSiteMode.Lax, cookie.SameSite);
        Assert.AreEqual("/", cookie.Path.Value);
        // 30 days x 86,400 s = 2,592,000 s.
        Assert.AreEqual(TimeSpan.FromSeconds(2_592_000), cookie.MaxAge);
        Assert.IsFalse(cookie.Secure, "http must not get a Secure cookie it can't send back.");

        var overHttps = await NewClient("https://localhost").GetAsync("/");
        Assert.IsTrue(HostCookie(overHttps)!.Secure, "https must get a Secure cookie.");

        // Two browsers get different credentials.
        var other = HostCookie(await NewClient().GetAsync("/"))!;
        Assert.AreNotEqual(cookie.Value.Value, other.Value.Value);
    }

    // CAP-03-BR-03: a valid credential is kept (and its 30 days refreshed); a malformed one is replaced.
    [TestMethod]
    public async Task AValidCookieIsKeptAndAMalformedOneReplaced()
    {
        var kept = HostCookie(await GetWithCookie("/", ValidCredential));
        Assert.AreEqual(ValidCredential, kept!.Value.Value);
        Assert.AreEqual(TimeSpan.FromSeconds(2_592_000), kept.MaxAge);

        foreach (var malformed in new[]
                 {
                     "short",
                     ValidCredential + "A",                                // 44 characters
                     "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA+/",       // 43, but standard base64
                     "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=",        // 43, padded
                 })
        {
            var replaced = HostCookie(await GetWithCookie("/", malformed));
            Assert.IsNotNull(replaced, $"No replacement for '{malformed}'.");
            Assert.AreNotEqual(malformed, replaced.Value.Value);
            Assert.IsTrue(Base64Url43().IsMatch(replaced.Value.Value!), $"Replacement for '{malformed}' is malformed.");
        }
    }

    // Plan A4, pre-build review Phase 3 m3: only component pages get the cookie; never health, the test
    // endpoints, static assets, /_framework or /_blazor.
    [TestMethod]
    public async Task HealthAndTestEndpointsSetNoCookie()
    {
        var client = NewClient();
        var requests = new (HttpMethod Method, string Path)[]
        {
            (HttpMethod.Get, "/health"),
            (HttpMethod.Get, "/health/live"),
            (HttpMethod.Get, "/health/ready"),
            (HttpMethod.Get, "/health/version"),
            (HttpMethod.Post, "/api/test/reset-sessions"),
            (HttpMethod.Get, "/api/test/sessions/count"),
            (HttpMethod.Get, "/app.css"),
            (HttpMethod.Get, "/_framework/blazor.web.js"),
            (HttpMethod.Post, "/_blazor/negotiate?negotiateVersion=1"),
        };

        foreach (var (method, path) in requests)
        {
            var response = await client.SendAsync(new HttpRequestMessage(method, path));
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{method} {path} did not answer; the check would prove nothing.");
            Assert.IsNull(HostCookie(response), $"{method} {path} set the host cookie.");
        }
    }

    // Plan A5: on a first visit the cookie is only on the response, yet the prerender must already see
    // that same credential, so a first-time browser can create a session without a reload.
    [TestMethod]
    public async Task TheFirstRequestsPrerenderSeesTheIssuedCredential()
    {
        var seen = new ConcurrentQueue<string?>();
        using var app = TestWebApp.Create().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddScoped<HostBrowser>(sp =>
                    new RecordingHostBrowser(sp.GetRequiredService<IHttpContextAccessor>(), seen))));

        var response = await app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }).GetAsync("/");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var issued = HostCookie(response)!.Value.Value;
        Assert.IsFalse(seen.IsEmpty, "The prerender never asked HostBrowser.");
        CollectionAssert.AreEqual(Enumerable.Repeat<string?>(issued, seen.Count).ToArray(), seen.ToArray());
    }

    private static HttpClient NewClient(string baseAddress = "http://localhost") =>
        _app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri(baseAddress),
            HandleCookies = false,
            AllowAutoRedirect = false,
        });

    private static Task<HttpResponseMessage> GetWithCookie(string path, string credential)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Cookie", $"{CookieName}={credential}");
        return NewClient().SendAsync(request);
    }

    private static SetCookieHeaderValue? HostCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? SetCookieHeaderValue.ParseList(values.ToList()).SingleOrDefault(c => c.Name.Value == CookieName)
            : null;

    /// <summary>Records the credential each HostBrowser read when it was built (plan A5 test).</summary>
    private sealed class RecordingHostBrowser : HostBrowser
    {
        public RecordingHostBrowser(IHttpContextAccessor accessor, ConcurrentQueue<string?> seen) : base(accessor) =>
            seen.Enqueue(Credential);
    }
}
