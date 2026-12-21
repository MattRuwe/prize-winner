using System.ComponentModel;
using Microsoft.AspNetCore.Identity;
using ModelContextProtocol.Server;
using TemplateApp.Core.Services;
using TemplateApp.Shared.Constants;
using TemplateApp.UI.Security;

namespace TemplateApp.UI.Mcp;

/// <summary>
/// An MCP server inside the web app, so an AI agent can query and run the application with the
/// same rules a person does. An agent authenticates as a person (a bearer token from
/// <c>/api/auth/token</c>), holds that person's permissions, and needs
/// <see cref="Permissions.AgentAccess"/> to connect at all (CAP-02-BR-11).
///
/// <para>
/// Point Claude Code at it with an <c>Authorization: Bearer &lt;accessToken&gt;</c> header on an
/// HTTP MCP server entry for <c>http://localhost:&lt;ui port&gt;/mcp</c>.
/// </para>
/// </summary>
public static class AppMcp
{
    public static IServiceCollection AddAppMcpServer(this IServiceCollection services)
    {
        services.AddMcpServer()
            // Stateless: each call is a plain HTTP request, authenticated and authorized like any other.
            .WithHttpTransport(options => options.Stateless = true)
            .WithTools<DirectoryTools>();
        return services;
    }

    public static IEndpointRouteBuilder MapAppMcp(this IEndpointRouteBuilder app)
    {
        app.MapMcp("/mcp").RequireAuthorization(policy => policy
            .AddAuthenticationSchemes(IdentityConstants.BearerScheme)
            .RequireAuthenticatedUser()
            .AddRequirements(new PermissionRequirement(Permissions.AgentAccess)));
        return app;
    }
}

/// <summary>Example tools. Each one checks its own permission, on top of the endpoint's.</summary>
[McpServerToolType]
public sealed class DirectoryTools(UserDirectoryService directory, IHttpContextAccessor http)
{
    [McpServerTool(Name = "whoami", ReadOnly = true)]
    [Description("Who this connection acts as: display name, roles and permissions.")]
    public object WhoAmI()
    {
        var user = http.HttpContext?.User;
        var roles = user?.FindAll(System.Security.Claims.ClaimTypes.Role).Select(c => c.Value).Order(StringComparer.Ordinal).ToList() ?? [];
        return new
        {
            displayName = user?.FindFirst(AppClaims.DisplayName)?.Value,
            roles,
            permissions = Permissions.GrantedBy(roles).Order(StringComparer.Ordinal),
        };
    }

    [McpServerTool(Name = "list_users", ReadOnly = true)]
    [Description("Everyone with an account, with their roles and whether they are locked out.")]
    public async Task<object> ListUsers(CancellationToken cancellationToken)
    {
        if (http.HttpContext?.User is not { } user || !PermissionAuthorizationHandler.HasPermission(user, Permissions.UsersView))
        {
            return new { error = "This connection does not have the users.view permission." };
        }
        return await directory.ListAsync(cancellationToken);
    }
}
