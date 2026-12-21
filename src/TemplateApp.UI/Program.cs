using Azure.Identity;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
// [opt:multitenancy]
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.Extensions.DependencyInjection.Extensions;
// [/opt:multitenancy]
using MudBlazor.Services;
using TemplateApp.Core;
using TemplateApp.Core.Data;
using TemplateApp.Core.Entities;
using TemplateApp.UI.Components;
using TemplateApp.UI.Endpoints;
using TemplateApp.UI.Security;
// [opt:multitenancy]
using TemplateApp.UI.Tenancy;
// [/opt:multitenancy]
// [opt:mcp]
using TemplateApp.UI.Mcp;
// [/opt:mcp]

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Production secrets come from Key Vault, read with the app's managed identity. Added last, so a
// vault value wins over any app setting of the same name. Locally, secrets live in user-secrets.
var keyVaultUri = builder.Configuration["KeyVault:VaultUri"];
if (!string.IsNullOrEmpty(keyVaultUri))
{
    builder.Configuration.AddAzureKeyVault(new Uri(keyVaultUri), new DefaultAzureCredential());
}

// ---------------------------------------------------------------------------------------------
// Data
// ---------------------------------------------------------------------------------------------
// A factory, never a scoped context: see AppDbContext for why. Scoped lifetime so a factory can
// depend on per-request state (the tenant, when multitenancy is on).
builder.Services.AddDbContextFactory<AppDbContext>(options =>
        options.UseSqlServer(
            builder.Configuration.GetConnectionString("DefaultConnection"),
            sql => sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(30), errorNumbersToAdd: null)),
    lifetime: ServiceLifetime.Scoped);
// Identity's stores take a context directly; this registration exists for them alone. Services
// still take the factory, and DbContextPerOperationTests holds them to it.
builder.Services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());
// Tracing for the context, without registering a second pool. Its health check is ours, below,
// tagged so /health/ready waits for the database.
builder.EnrichSqlServerDbContext<AppDbContext>(settings =>
{
    settings.DisableRetry = true;
    settings.DisableHealthChecks = true;
});
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database", tags: ["ready"]);

// [opt:multitenancy]
// CAP-03-BR-04: every context the factory hands out acts for the current tenant.
builder.Services.Replace(ServiceDescriptor.Scoped<IDbContextFactory<AppDbContext>, TenantDbContextFactory>());
// [/opt:multitenancy]

builder.Services.AddCoreServices();

// ---------------------------------------------------------------------------------------------
// Data protection: keys persist to blob storage, so they survive restarts and are shared across
// replicas. Without this every restart makes a new key ring, and every antiforgery token and
// sign-in cookie issued before it fails with "the key was not found in the key ring".
// Local: Aspire's Azurite connection. Azure: DataProtection:BlobContainerUri + managed identity.
// ---------------------------------------------------------------------------------------------
{
    BlobContainerClient? keys = null;
    var containerUri = builder.Configuration["DataProtection:BlobContainerUri"];
    var blobsConnection = builder.Configuration.GetConnectionString("blobs");
    if (!string.IsNullOrEmpty(containerUri))
    {
        keys = new BlobContainerClient(new Uri(containerUri), new DefaultAzureCredential());
    }
    else if (!string.IsNullOrEmpty(blobsConnection))
    {
        keys = new BlobServiceClient(blobsConnection).GetBlobContainerClient("data-protection-keys");
    }

    if (keys is not null)
    {
        keys.CreateIfNotExists();
        builder.Services.AddDataProtection()
            .SetApplicationName("TemplateApp")
            .PersistKeysToAzureBlobStorage(keys.GetBlobClient("keys.xml"));
    }
}

// ---------------------------------------------------------------------------------------------
// Identity: cookies for the browser, bearer tokens for machine clients (CAP-01-UC-03)
// ---------------------------------------------------------------------------------------------
builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.User.RequireUniqueEmail = true;
        // CAP-01-BR-04: five wrong passwords lock the account for fifteen minutes.
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders()
    .AddClaimsPrincipalFactory<AppClaimsPrincipalFactory>();

builder.Services.AddAuthentication()
    .AddBearerToken(IdentityConstants.BearerScheme, options => options.BearerTokenExpiration = TimeSpan.FromHours(1));

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/authentication/login";
    options.AccessDeniedPath = "/access-denied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    // A machine path answers 401/403, never a redirect to an HTML sign-in page.
    options.Events.OnRedirectToLogin = context => RedirectOrStatus(context, StatusCodes.Status401Unauthorized);
    options.Events.OnRedirectToAccessDenied = context => RedirectOrStatus(context, StatusCodes.Status403Forbidden);
});

// CAP-01-BR-07: a password change invalidates every existing session on its next request, not
// thirty minutes later.
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

builder.Services.AddAuthorization(options => options.AddPermissionPolicies());
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddCascadingAuthenticationState();

// [opt:multitenancy]
// CAP-03-BR-02: the tenant comes from the sign-in, for HTTP requests and for Blazor circuits.
builder.Services.AddScoped<CircuitHandler, TenantCircuitHandler>();
// [/opt:multitenancy]

// ---------------------------------------------------------------------------------------------
// UI
// ---------------------------------------------------------------------------------------------
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddMudServices();
builder.Services.AddHttpContextAccessor();

// [opt:mcp]
builder.Services.AddAppMcpServer();
// [/opt:mcp]

var app = builder.Build();

// ---------------------------------------------------------------------------------------------
// Startup: apply migrations and seed. A failure here stops the app, loudly: a half-migrated
// database serving traffic is worse than a revision that never starts (the old one keeps serving).
// ---------------------------------------------------------------------------------------------
using (var scope = app.Services.CreateScope())
{
    var db = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
    await db.Database.MigrateAsync();
    // Seed:SkipDevSeed: a local stack running on a restored production copy (tools/run-dev.sh
    // --skip-seed) gets migrations and the built-in roles, and none of the dev accounts.
    var includeDevData = app.Environment.IsDevelopment() && !app.Configuration.GetValue<bool>("Seed:SkipDevSeed");
    await scope.ServiceProvider.GetRequiredService<Seeder>().SeedAsync(includeDevData);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

// Machine paths answer with a status code and no body. Status-code pages would otherwise
// re-execute a 401 into the HTML not-found page, which no API client can read.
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

app.UseAuthentication();
// [opt:multitenancy]
app.UseMiddleware<TenantContextMiddleware>();
// [/opt:multitenancy]
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.MapAccountEndpoints();
app.MapTokenEndpoints();
if (app.Environment.IsDevelopment())
{
    app.MapTestEndpoints();
}
// [opt:mobile]
app.MapMobileEndpoints();
// [/opt:mobile]
// [opt:mcp]
app.MapAppMcp();
// [/opt:mcp]

app.MapDefaultEndpoints();

app.Run();

static bool IsMachinePath(PathString path) =>
    path.StartsWithSegments("/api") || path.StartsWithSegments("/mcp") || path.StartsWithSegments("/health");

static Task RedirectOrStatus(Microsoft.AspNetCore.Authentication.RedirectContext<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions> context, int status)
{
    if (IsMachinePath(context.Request.Path))
    {
        context.Response.StatusCode = status;
        return Task.CompletedTask;
    }
    context.Response.Redirect(context.RedirectUri);
    return Task.CompletedTask;
}

/// <summary>Visible to the integration tests' WebApplicationFactory.</summary>
public partial class Program;
