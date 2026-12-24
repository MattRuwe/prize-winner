using Microsoft.AspNetCore.Components;
using PickAName.Core.Sessions;

namespace PickAName.UI.Security;

/// <summary>
/// Which internet connection this page came over, for the wrong-code limit (CAP-04-BR-16; join-code
/// plan A5, PR-SEC-09, PR-SEC-11). Scoped. During prerender it reads the page request's address, which in
/// production is the one the ingress added to X-Forwarded-For
/// (<c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c>, infra/main.bicep). The framework carries
/// <see cref="Key"/> into the circuit, protected by Data Protection, as it does
/// <see cref="HostBrowser.Credential"/>, so a browser can't change it.
/// </summary>
public class ClientConnection
{
    public ClientConnection(IHttpContextAccessor httpContextAccessor)
    {
        if (httpContextAccessor.HttpContext is { } context)
        {
            Key = ConnectionKey.For(context.Connection.RemoteIpAddress);
        }
    }

    /// <summary>The finished key, never the raw address. Never shown or logged.</summary>
    [PersistentState]
    public string? Key { get; set; }

    /// <summary>
    /// False only when this circuit was never given a key: reload the page. A request with no address still
    /// has one (<see cref="ConnectionKey.Unknown"/>).
    /// </summary>
    public bool HasKey => !string.IsNullOrEmpty(Key);
}
