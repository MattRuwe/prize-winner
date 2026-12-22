using Azure.Identity;
using MudBlazor.Services;
using PickAName.Core;
using PickAName.UI.Components;
using PickAName.UI.Endpoints;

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
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddMudServices();
builder.Services.AddHttpContextAccessor();


var app = builder.Build();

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
