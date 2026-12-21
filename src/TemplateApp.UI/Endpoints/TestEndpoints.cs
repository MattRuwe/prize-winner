using Microsoft.EntityFrameworkCore;
using TemplateApp.Core.Data;

namespace TemplateApp.UI.Endpoints;

/// <summary>
/// Endpoints the E2E suite drives. Mapped in Development only (Program.cs), and each one checks
/// again, because "only mapped in Development" is one refactor away from "mapped everywhere".
/// </summary>
public static class TestEndpoints
{
    public static IEndpointRouteBuilder MapTestEndpoints(this IEndpointRouteBuilder app)
    {
        // Wipes every table in TestDataReset and re-seeds. Every E2E test calls it first.
        app.MapPost("/api/test/reset-database", async (
            IWebHostEnvironment environment,
            IDbContextFactory<AppDbContext> contexts,
            Seeder seeder,
            ILogger<AppDbContext> logger) =>
        {
            if (!environment.IsDevelopment())
            {
                return Results.NotFound();
            }

            await using (var db = await contexts.CreateDbContextAsync())
            {
                await TestDataReset.ResetAsync(db);
            }
            await seeder.SeedAsync(includeDevData: true);
            logger.LogInformation("E2E database reset");
            return Results.Ok();
        })
        .AllowAnonymous()
        // The suite calls this with a bare HttpClient, which has no antiforgery token to send.
        .DisableAntiforgery();

        return app;
    }
}
