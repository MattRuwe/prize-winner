using System.Text.RegularExpressions;

namespace PickAName.E2ETests.Fixtures;

/// <summary>
/// Cuts a page off from the server and lets it back (CAP-03-WARN-05, CAP-04-WARN-06; CAP-03 plan Phase 3
/// pre-build review m7, CAP-04 plan Phase 2 pre-build review M1). Dropping closes the circuit's
/// WebSocket from inside the page and makes every later HTTP request to <c>/_blazor</c> (the negotiate
/// step every reconnect starts with, and the long-polling fallback) fail, so Blazor can't get back.
/// Restoring lets those requests through again, and Blazor's next retry reconnects the same circuit.
/// Install it before the page is opened.
/// <para>
/// The socket is closed from inside the page, not through <c>RouteWebSocketAsync</c>: in Playwright
/// for .NET 1.51 a routed socket that closes kills the Playwright connection
/// (<c>KeyNotFoundException</c> in <c>WebSocketRoute.OnMessage</c>, because the close event carries no
/// code), and the browser's offline mode leaves open WebSockets alone.
/// </para>
/// <para>
/// Restore promptly. Blazor's .NET 10 schedule retries 10 times at once, then every 5 seconds for 10
/// more, then every 30 seconds up to 30 in all, and only then gives up (shows Reload). A test that
/// restores within the 5-second phase (about 50 seconds after the drop) sees the reconnect within
/// about 5 seconds.
/// </para>
/// </summary>
public sealed class CircuitConnection
{
    private static readonly Regex Circuit = new("/_blazor");

    // Keeps every circuit socket the page opens, so the test can close them with a code Blazor
    // treats as a lost connection (4000; SignalR reports any code but 1000 as an error).
    private const string TrackCircuitSockets = """
        (() => {
          const Native = window.WebSocket;
          const open = [];
          window.WebSocket = class extends Native {
            constructor(url, protocols) {
              super(url, protocols);
              if (String(url).includes('/_blazor')) open.push(this);
            }
          };
          window.__dropCircuit = () => { for (const socket of open.splice(0)) socket.close(4000, 'Connection down (test)'); };
        })();
        """;

    private readonly IPage _page;
    private volatile bool _down;

    private CircuitConnection(IPage page) => _page = page;

    public static async Task<CircuitConnection> InterceptAsync(IPage page)
    {
        var connection = new CircuitConnection(page);
        await page.AddInitScriptAsync(TrackCircuitSockets);
        await page.RouteAsync(Circuit, route => connection._down ? route.AbortAsync() : route.ContinueAsync());
        return connection;
    }

    /// <summary>Closes the circuit's socket and blocks every way back.</summary>
    public async Task DropAsync()
    {
        _down = true;
        await _page.EvaluateAsync("() => window.__dropCircuit()");
    }

    /// <summary>Lets Blazor's next retry through (see the class remarks on timing).</summary>
    public Task RestoreAsync()
    {
        _down = false;
        return Task.CompletedTask;
    }
}
