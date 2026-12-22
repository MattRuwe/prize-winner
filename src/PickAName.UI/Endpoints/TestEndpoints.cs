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
        // Puts the stack back to its starting state. Every E2E test calls it first (PR-TEST-14).
        // Nothing is kept yet; from CAP-03 Phase 2 it clears the live-session store.
        app.MapPost("/api/test/reset-sessions", (
            IWebHostEnvironment environment,
            ILogger<Program> logger) =>
        {
            if (!environment.IsDevelopment())
            {
                return Results.NotFound();
            }

            logger.LogInformation("E2E session reset");
            return Results.Ok();
        })
        .AllowAnonymous()
        // The suite calls this with a bare HttpClient, which has no antiforgery token to send.
        .DisableAntiforgery();

        return app;
    }
}
