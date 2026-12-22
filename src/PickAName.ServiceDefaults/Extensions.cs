using Azure.Monitor.OpenTelemetry.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Microsoft.Extensions.Hosting;

/// <summary>
/// What every service in the app shares: telemetry, health checks, service discovery and HTTP
/// resilience. Locally the telemetry goes to the Aspire dashboard over OTLP; in Azure it goes to
/// Application Insights when its connection string is configured.
/// </summary>
public static class Extensions
{
    public static IHostApplicationBuilder AddServiceDefaults(this IHostApplicationBuilder builder)
    {
        builder.ConfigureOpenTelemetry();
        builder.AddDefaultHealthChecks();
        builder.Services.AddServiceDiscovery();
        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            http.AddStandardResilienceHandler();
            http.AddServiceDiscovery();
        });
        return builder;
    }

    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        // Liveness: is the process up. Container Apps restarts a replica that fails this.
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("live")
        });

        // Readiness: can it serve. There is no database to wait for (CAP-03 plan A18), so it answers
        // like liveness unless a check tagged "ready" is added. Traffic waits for this: the Container Apps
        // readiness probe, `worktree.sh up`, the E2E shard runner and the deploy smoke test.
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready") || check.Tags.Contains("live")
        });

        // Everything at once, for a person checking by hand.
        app.MapHealthChecks("/health");

        // Which build is actually answering, for the deploy gate to assert over public ingress:
        // { "sha": "<commit>" }. Azure can say which image it BELIEVES is live; only the running
        // process can say what is serving requests. Anonymous on purpose: the deploy workflow calls
        // it without credentials, and it reports nothing but the build's identity.
        app.MapGet("/health/version",
                () => Microsoft.AspNetCore.Http.Results.Json(new { sha = PickAName.ServiceDefaults.BuildIdentity.CommitSha }))
            .AllowAnonymous()
            .WithName("BuildVersion");

        return app;
    }

    private static IHostApplicationBuilder ConfigureOpenTelemetry(this IHostApplicationBuilder builder)
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            // Scopes carry the activity properties (actorUserId, tenantId, ...) onto every log line
            // written inside them, so they must reach the exporter.
            logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation())
            .WithTracing(tracing => tracing
                .AddSource(builder.Environment.ApplicationName)
                // Core's source (PickAName.Core.Telemetry.CoreTelemetry): activity events raised by
                // circuit events and the expiry timer start their trace there (CAP-03 plan A14).
                .AddSource("PickAName.Core")
                .AddAspNetCoreInstrumentation(options =>
                    // Health probes every few seconds would drown the traces that matter.
                    options.Filter = context => !context.Request.Path.StartsWithSegments("/health"))
                .AddHttpClientInstrumentation());

        if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            builder.Services.AddOpenTelemetry().UseOtlpExporter();
        }

        if (!string.IsNullOrWhiteSpace(builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
        {
            builder.Services.AddOpenTelemetry().UseAzureMonitor();
        }

        return builder;
    }

    private static IHostApplicationBuilder AddDefaultHealthChecks(this IHostApplicationBuilder builder)
    {
        builder.Services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);
        return builder;
    }
}
