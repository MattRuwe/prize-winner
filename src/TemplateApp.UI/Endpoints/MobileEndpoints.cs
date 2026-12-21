using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using TemplateApp.Shared.Constants;
using TemplateApp.Shared.Contracts;

namespace TemplateApp.UI.Endpoints;

/// <summary>
/// The mobile app's API. Every endpoint here takes a bearer token from <c>/api/auth/token</c>,
/// never the browser's cookie, and names its permission like any page does (CAP-02-BR-06).
/// Add the app's endpoints to this group.
/// </summary>
public static class MobileEndpoints
{
    public static IEndpointRouteBuilder MapMobileEndpoints(this IEndpointRouteBuilder app)
    {
        var mobile = app.MapGroup("/api/mobile")
            .RequireAuthorization(policy => policy
                .AddAuthenticationSchemes(IdentityConstants.BearerScheme)
                .RequireAuthenticatedUser());

        mobile.MapGet("/me", (ClaimsPrincipal user) =>
        {
            var roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).Order(StringComparer.Ordinal).ToList();
            return new CurrentUserResponse(
                user.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty,
                user.FindFirstValue(ClaimTypes.Email) ?? string.Empty,
                user.FindFirstValue(AppClaims.DisplayName) ?? string.Empty,
                roles,
                Permissions.GrantedBy(roles).Order(StringComparer.Ordinal).ToList());
        });

        return app;
    }
}
