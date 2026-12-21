using Microsoft.EntityFrameworkCore;

namespace TemplateApp.Core.Data;

/// <summary>
/// Wipes the database back to its seeded state between E2E tests. Development only; the web app's
/// <c>/api/test/reset-database</c> endpoint refuses outside Development.
///
/// <para>
/// <b>Every table must be listed here or in <see cref="KeptTables"/>.</b> A table the reset does not
/// clear carries one test's rows into the next, and the failures that causes are intermittent and
/// depend on test order. <c>E2EResetCoverageTests</c> fails the build when a new table is in neither
/// list.
/// </para>
/// </summary>
public static class TestDataReset
{
    /// <summary>Children before parents, so no foreign key refuses a delete.</summary>
    public static readonly IReadOnlyList<string> TablesInDeleteOrder =
    [
        "AspNetUserTokens",
        "AspNetUserLogins",
        "AspNetUserClaims",
        "AspNetUserRoles",
        "AspNetRoleClaims",
        "AspNetUsers",
        "AspNetRoles",
    ];

    /// <summary>Tables the reset leaves alone, each with the reason.</summary>
    public static readonly IReadOnlyDictionary<string, string> KeptTables = new Dictionary<string, string>
    {
        ["__EFMigrationsHistory"] = "EF's own record of applied migrations.",
        // [opt:multitenancy]
        ["Tenants"] = "Seeded once by name and never edited by a test. Deleting them would renumber their ids, and every stored TenantId with them.",
        // [/opt:multitenancy]
    };

    public static async Task ResetAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        foreach (var table in TablesInDeleteOrder)
        {
            // Table names come from the constant list above, never from input.
#pragma warning disable EF1002
            await db.Database.ExecuteSqlRawAsync($"DELETE FROM [{table}]", cancellationToken);
#pragma warning restore EF1002
        }
    }
}
