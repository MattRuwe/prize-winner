using PickAName.Core.Sessions;

namespace PickAName.UI.Endpoints;

/// <summary>
/// Endpoints the E2E suite drives. Mapped in Development only (Program.cs), and each one checks
/// again, because "only mapped in Development" is one refactor away from "mapped everywhere"
/// (PR-TEST-11).
/// </summary>
public static class TestEndpoints
{
    public static IEndpointRouteBuilder MapTestEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/test")
            .AllowAnonymous()
            // The suite calls these with a bare HttpClient, which has no antiforgery token to send.
            .DisableAntiforgery();

        // Puts the stack back to its starting state. Every E2E test calls it first (PR-TEST-14): the
        // whole session store goes, with no event, as in a restart (CAP-03-BR-10).
        group.MapPost("/reset-sessions", (
            IWebHostEnvironment environment,
            RaffleSessionService sessions,
            LookCalendar looks,
            ILogger<Program> logger) =>
        {
            if (!environment.IsDevelopment())
            {
                return Results.NotFound();
            }

            sessions.ResetAll();
            looks.PinDay(null);
            logger.LogInformation("E2E session reset");
            return Results.Ok();
        });

        // Sets the day seasons go by (CAP-07-BR-14; more-looks plan B4). The reset clears it. Session timers don't move.
        group.MapPost("/season-day", (SeasonDay request, IWebHostEnvironment environment, LookCalendar looks) =>
        {
            if (!environment.IsDevelopment())
            {
                return Results.NotFound();
            }

            looks.PinDay(request.Day);
            return Results.Ok();
        });

        // How many sessions are live.
        group.MapGet("/sessions/count", (IWebHostEnvironment environment, RaffleSessionService sessions) =>
            environment.IsDevelopment() ? Results.Ok(sessions.LiveSessionCount) : Results.NotFound());

        // One live session's fixed setting, for the E2E checks of CAP-03-BR-02 (AC-03-01, AC-03-05;
        // pre-build review Phase 3, M3), whether a host tab holds it open now (CAP-03-BR-05; M2), and
        // which view it is in (CAP-03-BR-13, for AC-03-34's server check; big-qr plan Phase 1). Never
        // the name: nothing reads it here.
        group.MapGet("/sessions/{id}", (string id, IWebHostEnvironment environment, RaffleSessionService sessions) =>
        {
            if (!environment.IsDevelopment())
            {
                return Results.NotFound();
            }

            var session = sessions.Find(id);
            return session is null
                ? Results.NotFound()
                : Results.Ok(new SessionSettings(session.KeepDisconnectedEntrants, sessions.IsHostPresent(id) == true, session.QrEnlarged));
        });

        // Ends a session now as if CAP-03-CFG-01 had passed (CAP-03-UC-04; pre-build review m2).
        group.MapPost("/sessions/{id}/expire", (
            string id,
            IWebHostEnvironment environment,
            RaffleSessionService sessions) =>
        {
            if (!environment.IsDevelopment())
            {
                return Results.NotFound();
            }

            return sessions.ExpireNow(id) ? Results.Ok() : Results.NotFound();
        });

        // CAP-04 (plan A17): the entrants endpoints, in their own file.
        app.MapEntryTestEndpoints(group);
        app.MapDrawTestEndpoints(group);

        return app;
    }

    public sealed record SeasonDay(DateOnly Day);

    public sealed record SessionSettings(bool KeepDisconnectedEntrants, bool HostPresent, bool QrEnlarged);
}
