using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using TemplateApp.Core.Entities;
using TemplateApp.Shared.Constants;

namespace TemplateApp.UI.Security;

/// <summary>
/// Adds this application's claims to every sign-in, cookie and bearer token alike, so pages,
/// endpoints and log events read who someone is from the principal instead of a database lookup.
/// </summary>
public sealed class AppClaimsPrincipalFactory(
    UserManager<AppUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<AppUser, IdentityRole>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(AppClaims.DisplayName, user.DisplayName));
        // [opt:multitenancy]
        identity.AddClaim(new Claim(AppClaims.TenantId, user.TenantId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        // [/opt:multitenancy]
        return identity;
    }
}
