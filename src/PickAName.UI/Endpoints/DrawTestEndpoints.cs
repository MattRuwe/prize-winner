using PickAName.Core.Sessions;

namespace PickAName.UI.Endpoints;

/// <summary>
/// The CAP-05 test endpoint the E2E suite reads (CAP-05 plan A17; pre-build review Phase 3, m5).
/// Development only, mapped from <see cref="TestEndpoints.MapTestEndpoints"/>, and the handler checks
/// again (PR-TEST-11).
/// </summary>
public static class DrawTestEndpoints
{
    internal static void MapDrawTestEndpoints(this IEndpointRouteBuilder app, RouteGroupBuilder group)
    {
        // A session's draw: { drawNumber, state ("Ready", "Revealing" or "Locked"), canDraw, poolRound,
        // landedWinnerEntrantId, revealingEntrantId, msSinceLanding, lockoutRemainingMs }, the last four
        // null when they don't apply; 404 when unknown or ended. Never a name.
        group.MapGet("/sessions/{id}/draw", (string id, IWebHostEnvironment environment, RaffleSessionService sessions) =>
        {
            if (!environment.IsDevelopment())
            {
                return Results.NotFound();
            }

            var draw = sessions.GetDrawTestState(id);
            return draw is null
                ? Results.NotFound()
                : Results.Ok(new
                {
                    drawNumber = draw.DrawNumber,
                    state = draw.State,
                    canDraw = draw.CanDraw,
                    poolRound = draw.PoolRound,
                    landedWinnerEntrantId = draw.LandedWinnerEntrantId,
                    revealingEntrantId = draw.RevealingEntrantId,
                    msSinceLanding = draw.MsSinceLanding,
                    lockoutRemainingMs = draw.LockoutRemainingMs,
                });
        });
    }
}
