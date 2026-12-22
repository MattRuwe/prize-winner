using Microsoft.AspNetCore.Components;

namespace PickAName.UI.Security;

/// <summary>
/// This browser's host credential, for components (CAP-03-BR-03; plan A5, PR-SEC-09). Scoped. During
/// prerender it fills itself from <see cref="HttpContext.Items"/>, where
/// <see cref="HostBrowserMiddleware"/> put the value it validated or just issued (never from the
/// request cookie, which a first visit doesn't have yet). The framework persists
/// <see cref="Credential"/> into the prerendered page, protected by Data Protection, and restores it in
/// the circuit (<c>RegisterPersistentService</c> in Program.cs). Pre-build review Phase 3, M1: a circuit
/// that started on a page the middleware didn't run for (a 404) has no credential; components then
/// reload the page and never call the session service with an empty one.
/// </summary>
public class HostBrowser
{
    public HostBrowser(IHttpContextAccessor httpContextAccessor)
    {
        if (httpContextAccessor.HttpContext?.Items[HostBrowserMiddleware.ItemsKey] is string credential)
        {
            Credential = credential;
        }
    }

    /// <summary>Never shown, logged or put in a URL (PR-SEC-10).</summary>
    [PersistentState]
    public string? Credential { get; set; }

    /// <summary>False when this circuit never received a credential: reload the page (M1).</summary>
    public bool HasCredential => !string.IsNullOrEmpty(Credential);
}
