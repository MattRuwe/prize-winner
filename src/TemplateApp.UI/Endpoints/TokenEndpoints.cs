using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using TemplateApp.Core.Entities;
using TemplateApp.Core.Telemetry;
using TemplateApp.Shared.Contracts;
using TemplateApp.UI.Security;

namespace TemplateApp.UI.Endpoints;

/// <summary>
/// CAP-01-UC-03: bearer tokens for clients that are not a browser (a mobile app, an AI agent).
/// The same lockout and the same principal as a browser sign-in; only the transport differs.
/// The token response is ASP.NET Core's: <c>{ tokenType, accessToken, expiresIn, refreshToken }</c>.
/// </summary>
public static class TokenEndpoints
{
    public static IEndpointRouteBuilder MapTokenEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth").AllowAnonymous();

        auth.MapPost("/token", async (TokenRequest request, SignInManager<AppUser> signIn, ILoggerFactory loggers) =>
        {
            var logger = loggers.CreateLogger("TemplateApp.Account");
            signIn.AuthenticationScheme = IdentityConstants.BearerScheme;
            var result = await signIn.PasswordSignInAsync(request.Email.Trim(), request.Password, isPersistent: false, lockoutOnFailure: true);
            if (!result.Succeeded)
            {
                UserActivity.Record(logger, result.IsLockedOut ? UserActivity.LockedOut : UserActivity.SignInFailed, ActivityActor.Anonymous);
                // CAP-01-BR-03/04: the same answers as the browser sign-in.
                return Results.Problem(
                    result.IsLockedOut ? AccountEndpoints.LockedOutMessage : AccountEndpoints.InvalidCredentialsMessage,
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var user = await signIn.UserManager.FindByEmailAsync(request.Email.Trim());
            UserActivity.Record(logger, UserActivity.TokenIssued, Actor.From(user is null ? null : await signIn.CreateUserPrincipalAsync(user)));
            // The bearer handler has already written the token response.
            return Results.Empty;
        });

        auth.MapPost("/refresh", async (
            RefreshRequest request,
            SignInManager<AppUser> signIn,
            IOptionsMonitor<BearerTokenOptions> bearerOptions,
            TimeProvider clock) =>
        {
            var protector = bearerOptions.Get(IdentityConstants.BearerScheme).RefreshTokenProtector;
            var ticket = protector.Unprotect(request.RefreshToken);

            // CAP-01-BR-07: a refresh token dies with the password that issued it.
            if (ticket?.Properties.ExpiresUtc is not { } expires
                || clock.GetUtcNow() >= expires
                || await signIn.ValidateSecurityStampAsync(ticket.Principal) is not { } user)
            {
                return Results.Challenge();
            }

            var principal = await signIn.CreateUserPrincipalAsync(user);
            return Results.SignIn(principal, authenticationScheme: IdentityConstants.BearerScheme);
        });

        return app;
    }
}
