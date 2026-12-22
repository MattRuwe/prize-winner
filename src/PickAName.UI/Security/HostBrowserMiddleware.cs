using System.Buffers.Text;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Components.Endpoints;

namespace PickAName.UI.Security;

/// <summary>
/// Issues and refreshes the host browser's credential, the <c>pan-host</c> cookie (CAP-03-BR-03,
/// CAP-03-DEC-01; plan A4). It runs only for component page requests (endpoint metadata), never for
/// static assets, <c>/_framework</c>, <c>/_blazor</c>, <c>/health</c> or <c>/api</c> (pre-build review
/// Phase 3, m3). The cookie is set on the HTTP response, never over the circuit (PR-SEC-09). The value
/// it validated or issued goes into <see cref="HttpContext.Items"/> for this same request, because on a
/// browser's first visit the new cookie is only on the response (plan A5). The credential is never
/// logged (PR-SEC-10).
/// </summary>
public sealed class HostBrowserMiddleware(RequestDelegate next)
{
    public const string CookieName = "pan-host";

    /// <summary>Where this request's credential waits for <see cref="HostBrowser"/> (plan A5).</summary>
    public const string ItemsKey = "PickAName.HostCredential";

    /// <summary>32 random bytes (256 bits, PR-SEC-10) are 43 characters of unpadded base64url.</summary>
    public const int CredentialLength = 43;

    private const int CredentialBytes = 32;

    /// <summary>Refreshed on every page load (plan A4).</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    public Task InvokeAsync(HttpContext context)
    {
        if (IsComponentPage(context))
        {
            var credential = context.Request.Cookies[CookieName];
            if (!IsWellFormed(credential))
            {
                // CAP-03-BR-03: a browser without a valid credential gets a new one; a malformed one is
                // replaced, never repaired.
                credential = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(CredentialBytes));
            }

            context.Items[ItemsKey] = credential;
            context.Response.Cookies.Append(CookieName, credential!, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = context.Request.IsHttps,
                Path = "/",
                MaxAge = Lifetime,
                IsEssential = true,
            });
        }

        return next(context);
    }

    /// <summary>43 characters, each from the base64url alphabet.</summary>
    public static bool IsWellFormed(string? credential) =>
        credential is { Length: CredentialLength } && credential.All(IsBase64UrlChar);

    private static bool IsBase64UrlChar(char c) =>
        c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_';

    /// <summary>A page a person opens: an endpoint for a routable Razor component.</summary>
    private static bool IsComponentPage(HttpContext context) =>
        context.GetEndpoint()?.Metadata.GetMetadata<ComponentTypeMetadata>() is not null;
}
