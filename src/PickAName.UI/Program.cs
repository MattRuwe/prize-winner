using Azure.Identity;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor.Services;
using PickAName.Core;
using PickAName.UI.Components;
using PickAName.UI.Endpoints;
using PickAName.UI.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Production secrets come from Key Vault, read with the app's managed identity. Added last, so a
// vault value wins over any app setting of the same name. Locally, secrets live in user-secrets.
var keyVaultUri = builder.Configuration["KeyVault:VaultUri"];
if (!string.IsNullOrEmpty(keyVaultUri))
{
    builder.Configuration.AddAzureKeyVault(new Uri(keyVaultUri), new DefaultAzureCredential());
}

builder.Services.AddCoreServices();

// Data Protection keeps its default key ring in the container (A19): with no sign-in, one replica
// and sessions that end on a restart anyway, nothing needs the keys to outlive a revision.

// ---------------------------------------------------------------------------------------------
// UI
// ---------------------------------------------------------------------------------------------
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    // CAP-03 plan A5: the host credential read during prerender is carried into the circuit.
    .RegisterPersistentService<HostBrowser>(RenderMode.InteractiveServer)
    // Join-code plan A5: so is the connection the page came over, for the wrong-code limit (CAP-04-BR-16).
    .RegisterPersistentService<ClientConnection>(RenderMode.InteractiveServer);
builder.Services.AddMudServices();
builder.Services.AddHttpContextAccessor();

// CAP-03-BR-03, BR-05 (plan A5, A8): the host browser, and host presence from the circuit. The circuit
// handler is registered once as itself, and CircuitHandler maps to that registration (pre-build
// review Phase 3, m1).
builder.Services.AddScoped<HostBrowser>();
builder.Services.AddScoped<ClientConnection>();
builder.Services.AddScoped<CircuitIdentity>();
builder.Services.AddScoped<HostPresenceCircuitHandler>();
builder.Services.AddScoped<CircuitHandler>(sp => sp.GetRequiredService<HostPresenceCircuitHandler>());

// CAP-04 plan A5: entrant presence from the phone's circuit, the same pattern beside the host's.
builder.Services.AddScoped<EntrantPresence>();
builder.Services.AddScoped<EntrantPresenceCircuitHandler>();
builder.Services.AddScoped<CircuitHandler>(sp => sp.GetRequiredService<EntrantPresenceCircuitHandler>());


var app = builder.Build();

// Plan A24: one hostname, first in the pipeline. Off in Development, where the stack has its own ports.
if (!app.Environment.IsDevelopment())
{
    app.UseMiddleware<CanonicalHostMiddleware>();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

// Machine paths answer with a status code and no body. Status-code pages would otherwise
// re-execute a 404 into the HTML not-found page, which no API client can read.
app.Use(async (context, next) =>
{
    if (IsMachinePath(context.Request.Path))
    {
        var statusPages = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IStatusCodePagesFeature>();
        if (statusPages is not null)
        {
            statusPages.Enabled = false;
        }
    }
    await next();
});

// CAP-03-BR-03 (plan A4): the host cookie, on component page requests only.
app.UseMiddleware<HostBrowserMiddleware>();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

if (app.Environment.IsDevelopment())
{
    app.MapTestEndpoints();
}

app.MapDefaultEndpoints();

app.Run();

static bool IsMachinePath(PathString path) =>
    path.StartsWithSegments("/api") || path.StartsWithSegments("/mcp") || path.StartsWithSegments("/health");

/// <summary>Visible to the unit tests' WebApplicationFactory.</summary>
public partial class Program;
