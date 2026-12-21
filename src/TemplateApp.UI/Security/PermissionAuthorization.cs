using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using TemplateApp.Shared.Constants;

namespace TemplateApp.UI.Security;

/// <summary>CAP-02-BR-01: an authorization requirement that names one permission.</summary>
public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}

/// <summary>
/// CAP-02-BR-03: a person may do what any of their roles grants. Permissions are resolved from the
/// role claims the sign-in already carries, so a check costs no database work on a path that runs
/// several times per page render.
/// </summary>
public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (HasPermission(context.User, requirement.Permission))
        {
            context.Succeed(requirement);
        }
        return Task.CompletedTask;
    }

    public static bool HasPermission(ClaimsPrincipal user, string permission) =>
        user.Identity?.IsAuthenticated == true
        && Permissions.GrantedBy(user.FindAll(ClaimTypes.Role).Select(c => c.Value)).Contains(permission);
}

public static class PermissionPolicies
{
    /// <summary>
    /// CAP-02-BR-02: one policy per permission, named after it, so <c>[Authorize(Policy = Permissions.X)]</c>
    /// resolves. Registering the whole catalog means a page naming an undefined permission fails at
    /// compile time (it is a constant), and nothing is ever silently ungated by a typo.
    /// </summary>
    public static AuthorizationOptions AddPermissionPolicies(this AuthorizationOptions options)
    {
        foreach (var permission in Permissions.All)
        {
            options.AddPolicy(permission, policy =>
            {
                policy.RequireAuthenticatedUser();
                policy.AddRequirements(new PermissionRequirement(permission));
            });
        }
        return options;
    }
}
