using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using TemplateApp.Core.Data;
using TemplateApp.Shared.Constants;

namespace TemplateApp.UI.Tenancy;

/// <summary>
/// CAP-03-BR-02: an HTTP request acts for the tenant on its sign-in, and its log lines say so
/// (CAP-03-BR-08). Runs after authentication, so the principal is known.
/// </summary>
public sealed class TenantContextMiddleware(RequestDelegate next, ILogger<TenantContextMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context, TenantContext tenant)
    {
        if (TenantClaim.Read(context.User) is not { } tenantId)
        {
            await next(context);
            return;
        }

        tenant.Set(tenantId);
        using (logger.BeginScope(new List<KeyValuePair<string, object?>> { new("tenantId", tenantId) }))
        {
            await next(context);
        }
    }
}

/// <summary>
/// The same for a Blazor circuit. A circuit outlives the request that opened it and has no
/// <c>HttpContext</c>, so its scoped tenant is set from the circuit's authentication state.
/// </summary>
public sealed class TenantCircuitHandler(AuthenticationStateProvider authentication, TenantContext tenant) : CircuitHandler
{
    public override async Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        var state = await authentication.GetAuthenticationStateAsync();
        if (TenantClaim.Read(state.User) is { } tenantId)
        {
            tenant.Set(tenantId);
        }
    }
}

internal static class TenantClaim
{
    public static int? Read(System.Security.Claims.ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true
        && int.TryParse(user.FindFirst(AppClaims.TenantId)?.Value, out var id)
            ? id
            : null;
}
