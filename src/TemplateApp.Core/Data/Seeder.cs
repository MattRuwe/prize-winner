using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TemplateApp.Core.Entities;
using TemplateApp.Shared.Constants;

namespace TemplateApp.Core.Data;

/// <summary>
/// Puts the data the application needs in place. Every step is idempotent: it checks before it
/// writes, so running it on every startup, and after every E2E reset, is safe.
///
/// <list type="bullet">
///   <item><description>Always: the built-in roles (CAP-02-BR-03).</description></item>
///   <item><description>Everywhere else: the first administrator, once, from <c>Seed:AdminEmail</c> and
///   <c>Seed:AdminPassword</c> (CAP-01-BR-10). Production and ephemeral environments both use it.</description></item>
///   <item><description>Development: the dev accounts in <see cref="DevAccounts"/>, which the E2E suite signs in as,
///   unless <c>Seed:SkipDevSeed</c> is set because the database is a restored production copy.</description></item>
/// </list>
/// </summary>
public sealed class Seeder(
    // [opt:multitenancy]
    IDbContextFactory<AppDbContext> contextFactory,
    // [/opt:multitenancy]
    UserManager<AppUser> users,
    RoleManager<IdentityRole> roles,
    IConfiguration configuration,
    TimeProvider clock,
    ILogger<Seeder> logger)
{
    /// <summary>Accounts that exist in Development only. The password is public; never seed these anywhere else.</summary>
    public static class DevAccounts
    {
        public const string Password = "Password1!";
        public const string AdminEmail = "admin@example.com";
        public const string MemberEmail = "member@example.com";
        // [opt:multitenancy]
        public const string DefaultTenant = "Default Organization";
        public const string SecondTenant = "Second Organization";
        public const string SecondTenantAdminEmail = "admin@second.example.com";
        // [/opt:multitenancy]
    }

    public async Task SeedAsync(bool includeDevData, CancellationToken cancellationToken = default)
    {
        foreach (var role in Roles.All)
        {
            if (!await roles.RoleExistsAsync(role))
            {
                Check(await roles.CreateAsync(new IdentityRole(role)), $"create role {role}");
            }
        }

        // [opt:multitenancy]
        var defaultTenantId = await EnsureTenantAsync(
            includeDevData ? DevAccounts.DefaultTenant : configuration["Seed:TenantName"] ?? DevAccounts.DefaultTenant,
            cancellationToken);
        // [/opt:multitenancy]

        if (includeDevData)
        {
            await EnsureUserAsync(DevAccounts.AdminEmail, "Dev Administrator", Roles.Administrator, DevAccounts.Password
                // [opt:multitenancy]
                , defaultTenantId
                // [/opt:multitenancy]
                );
            await EnsureUserAsync(DevAccounts.MemberEmail, "Dev Member", Roles.Member, DevAccounts.Password
                // [opt:multitenancy]
                , defaultTenantId
                // [/opt:multitenancy]
                );
            // [opt:multitenancy]
            var secondTenantId = await EnsureTenantAsync(DevAccounts.SecondTenant, cancellationToken);
            await EnsureUserAsync(DevAccounts.SecondTenantAdminEmail, "Second Org Administrator", Roles.Administrator, DevAccounts.Password, secondTenantId);
            // [/opt:multitenancy]
            return;
        }

        // CAP-01-BR-10: production gets its first administrator from configuration (Key Vault), and
        // only while there is no administrator at all, so a later restart cannot recreate a removed one.
        var email = configuration["Seed:AdminEmail"];
        var password = configuration["Seed:AdminPassword"];
        if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(password)
            && (await users.GetUsersInRoleAsync(Roles.Administrator)).Count == 0)
        {
            try
            {
                await EnsureUserAsync(email, "Administrator", Roles.Administrator, password
                    // [opt:multitenancy]
                    , defaultTenantId
                    // [/opt:multitenancy]
                    );
                logger.LogWarning("Created the first administrator, {Email}, from Seed:AdminEmail. Remove Seed:AdminPassword from configuration now.", email);
            }
            catch (InvalidOperationException ex)
            {
                // A password the Identity rules refuse must not keep the whole site down: visitors
                // don't need an administrator. Fix the setting and restart, and the account is made then.
                logger.LogError(ex, "The first administrator was not created; the site is starting without one. Fix Seed:AdminPassword and restart.");
            }
        }
    }

    // [opt:multitenancy]
    private async Task<int> EnsureTenantAsync(string name, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var existing = await db.Tenants.FirstOrDefaultAsync(t => t.Name == name, cancellationToken);
        if (existing is not null)
        {
            return existing.Id;
        }

        var tenant = new Tenant { Name = name, CreatedUtc = clock.GetUtcNow().UtcDateTime };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(cancellationToken);
        return tenant.Id;
    }
    // [/opt:multitenancy]

    private async Task EnsureUserAsync(string email, string displayName, string role, string password
        // [opt:multitenancy]
        , int tenantId
        // [/opt:multitenancy]
        )
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new AppUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                DisplayName = displayName,
                CreatedUtc = clock.GetUtcNow().UtcDateTime,
                // [opt:multitenancy]
                TenantId = tenantId,
                // [/opt:multitenancy]
            };
            Check(await users.CreateAsync(user, password), $"create {email}");
        }

        if (!await users.IsInRoleAsync(user, role))
        {
            Check(await users.AddToRoleAsync(user, role), $"add {email} to {role}");
        }
    }

    // A seed failure is a startup failure: an app with no roles authorizes nobody, and it is far
    // easier to diagnose here than as "every page says access denied".
    private static void Check(IdentityResult result, string what)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Seeding failed to {what}: {string.Join("; ", result.Errors.Select(e => e.Description))}");
        }
    }
}
