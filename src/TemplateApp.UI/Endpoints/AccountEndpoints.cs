using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TemplateApp.Core.Entities;
using TemplateApp.Core.Telemetry;
using TemplateApp.UI.Security;

namespace TemplateApp.UI.Endpoints;

/// <summary>
/// CAP-01-UC-01/02: browser sign-in and sign-out.
///
/// <para>
/// <b>These are plain form POSTs, not component code.</b> A cookie can only be set on an HTTP
/// response, and an interactive Blazor component runs over the circuit's WebSocket, where
/// <c>HttpContext</c> is null. Calling <c>SignInAsync</c> from a component fails. The login page
/// collects the fields with MudBlazor, then submits a hidden form here through
/// <c>templateApp.submitForm</c> in app.js. Antiforgery is validated by the middleware, because
/// the parameters bind from the form.
/// </para>
/// </summary>
public static class AccountEndpoints
{
    /// <summary>CAP-01-BR-03: one message for every failure, so the page never reveals which emails have accounts.</summary>
    public const string InvalidCredentialsMessage = "That email and password don't match an account.";

    /// <summary>CAP-01-BR-04.</summary>
    public const string LockedOutMessage = "Too many attempts. This account is locked for 15 minutes.";

    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var account = app.MapGroup("/api/account");

        account.MapPost("/login", async (
            [FromForm] string email,
            [FromForm] string password,
            [FromForm] string? returnUrl,
            SignInManager<AppUser> signIn,
            ILoggerFactory loggers) =>
        {
            var logger = loggers.CreateLogger("TemplateApp.Account");
            var result = await signIn.PasswordSignInAsync(email.Trim(), password, isPersistent: false, lockoutOnFailure: true);

            if (result.Succeeded)
            {
                var user = await signIn.UserManager.FindByEmailAsync(email.Trim());
                var principal = user is null ? null : await signIn.CreateUserPrincipalAsync(user);
                UserActivity.Record(logger, UserActivity.SignedIn, Actor.From(principal));
                return Results.LocalRedirect(SafeReturnUrl(returnUrl));
            }

            UserActivity.Record(logger, result.IsLockedOut ? UserActivity.LockedOut : UserActivity.SignInFailed, ActivityActor.Anonymous);
            var message = result.IsLockedOut ? LockedOutMessage : InvalidCredentialsMessage;
            return Results.LocalRedirect(
                $"/authentication/login?error={Uri.EscapeDataString(message)}&returnUrl={Uri.EscapeDataString(SafeReturnUrl(returnUrl))}");
        }).AllowAnonymous();

        account.MapPost("/logout", async (HttpContext http, SignInManager<AppUser> signIn, ILoggerFactory loggers) =>
        {
            UserActivity.Record(loggers.CreateLogger("TemplateApp.Account"), UserActivity.SignedOut, Actor.From(http.User));
            await signIn.SignOutAsync();
            return Results.LocalRedirect("/authentication/login");
        }).RequireAuthorization();

        return app;
    }

    /// <summary>CAP-01-BR-06: only a path on this site. Anything else would make sign-in an open redirect.</summary>
    internal static string SafeReturnUrl(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl)
        && returnUrl.StartsWith('/')
        && !returnUrl.StartsWith("//", StringComparison.Ordinal)
        && !returnUrl.StartsWith("/\\", StringComparison.Ordinal)
            ? returnUrl
            : "/";
}
