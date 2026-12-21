using Azure.Identity;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TemplateApp.Core;
using TemplateApp.Core.Data;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();

// The same Key Vault, read the same way, as the web app: both hosts read ONE copy of every shared
// credential. Never paste a second copy into app settings; a copy drifts, and a stray carriage
// return in a pasted secret once failed every background text for a month while the web app
// kept working.
//
// What cannot come from here: anything the Functions HOST resolves before this worker starts.
// AzureWebJobsStorage, every trigger's connection, and every %Placeholder% in a binding
// (schedules, queue names) must be environment variables. Their defaults live in the Dockerfile.
var keyVaultUri = builder.Configuration["KeyVault:VaultUri"];
if (!string.IsNullOrEmpty(keyVaultUri))
{
    builder.Configuration.AddAzureKeyVault(new Uri(keyVaultUri), new DefaultAzureCredential());
}

builder.Services
    .AddApplicationInsightsTelemetryWorkerService()
    .ConfigureFunctionsApplicationInsights();

builder.Services.AddDbContextFactory<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sql => sql.EnableRetryOnFailure()));

builder.Services.AddCoreServices();

builder.Build().Run();
