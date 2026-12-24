using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using PickAName.Tests.TestHelpers;
using PickAName.UI.Security;

namespace PickAName.Tests.Web;

/// <summary>
/// Whose connection a page came over (CAP-04-BR-16; join-code plan A5), against the real app in process,
/// set up as in production (infra/main.bicep): ASPNETCORE_FORWARDEDHEADERS_ENABLED behind one ingress.
/// </summary>
[TestClass]
public class ClientConnectionTests
{
    /// <summary>The ingress, as the app sees it.</summary>
    private const string Ingress = "100.100.0.5";

    private static readonly ConcurrentQueue<string?> Seen = new();
    private static WebApplicationFactory<Program> _root = null!;
    private static WebApplicationFactory<Program> _app = null!;

    [ClassInitialize]
    public static void StartApp(TestContext _)
    {
        _root = TestWebApp.Create();
        _app = _root.WithWebHostBuilder(builder =>
        {
            // What the ASPNETCORE_FORWARDEDHEADERS_ENABLED environment variable sets.
            builder.UseSetting("FORWARDEDHEADERS_ENABLED", "true");
            builder.ConfigureTestServices(services => services.AddScoped<ClientConnection>(sp =>
                new RecordingClientConnection(sp.GetRequiredService<IHttpContextAccessor>())));
        });
    }

    [ClassCleanup]
    public static void StopApp()
    {
        _app.Dispose();
        _root.Dispose();
    }

    [TestMethod]
    // The ingress adds the address it saw last.
    [DataRow("203.0.113.7", "203.0.113.7")]
    // A made-up entry the visitor sent is ahead of it, and is ignored.
    [DataRow("198.51.100.99, 203.0.113.7", "203.0.113.7")]
    [DataRow("1.1.1.1, 198.51.100.99, 2001:db8:1:2:3:4:5:6", "2001:db8:1:2::/64")]
    // No header: the address that connected.
    [DataRow(null, Ingress)]
    public async Task TheAddressTheIngressAddedIsTheOneUsed(string? forwardedFor, string expected)
    {
        Seen.Clear();

        var context = await _app.Server.SendAsync(c =>
        {
            c.Connection.RemoteIpAddress = IPAddress.Parse(Ingress);
            c.Request.Method = HttpMethods.Get;
            c.Request.Scheme = "http";
            c.Request.Host = new HostString("localhost");
            c.Request.Path = "/";
            if (forwardedFor is not null)
            {
                c.Request.Headers["X-Forwarded-For"] = forwardedFor;
            }
        });

        Assert.AreEqual(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.IsFalse(Seen.IsEmpty, "The prerender never asked ClientConnection.");
        CollectionAssert.AreEqual(Enumerable.Repeat<string?>(expected, Seen.Count).ToArray(), Seen.ToArray());
    }

    /// <summary>Records the key each ClientConnection read when it was built.</summary>
    private sealed class RecordingClientConnection : ClientConnection
    {
        public RecordingClientConnection(IHttpContextAccessor accessor) : base(accessor) => Seen.Enqueue(Key);
    }
}
