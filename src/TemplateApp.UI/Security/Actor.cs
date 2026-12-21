using System.Security.Claims;
using TemplateApp.Core.Telemetry;
using TemplateApp.Shared.Constants;

namespace TemplateApp.UI.Security;

public static class Actor
{
    /// <summary>The actor for a <see cref="UserActivity"/> event, read from the sign-in's claims.</summary>
    public static ActivityActor From(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return ActivityActor.Anonymous;
        }

        var roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).Order(StringComparer.Ordinal);
        return new ActivityActor(user.FindFirstValue(ClaimTypes.NameIdentifier), string.Join(",", roles))
        {
            // [opt:multitenancy]
            TenantId = int.TryParse(user.FindFirstValue(AppClaims.TenantId), out var tenantId) ? tenantId : null,
            // [/opt:multitenancy]
        };
    }
}
