using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using TemplateApp.Core.Data;
using TemplateApp.Core.Entities;
using TemplateApp.Core.Services;
// [opt:multitenancy]
using TemplateApp.Tests.Services;
// [/opt:multitenancy]

namespace TemplateApp.Tests.Integration;

/// <summary>
/// What the in-memory provider never checks: that the migrations build the schema the model
/// describes, that SQL Server enforces its indexes and keys, and that queries translate to SQL.
/// </summary>
[TestClass]
[TestCategory("Integration")]
public class MigrationTests
{
    private static DbContextOptions<AppDbContext> _options = null!;

    [ClassInitialize]
    public static async Task StartAsync(TestContext _)
    {
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(await SqlServer.NewDatabaseAsync(nameof(MigrationTests)))
            .Options;
        await using var db = new AppDbContext(_options);
        await db.Database.MigrateAsync();
    }

    [TestMethod]
    public async Task EveryMigrationAppliesAndTheModelHasNoPendingChanges()
    {
        await using var db = new AppDbContext(_options);

        Assert.IsEmpty(await db.Database.GetPendingMigrationsAsync());
        // A model change without its migration: the app would refuse to start in production.
        Assert.IsFalse(db.Database.HasPendingModelChanges(), "Run `dotnet ef migrations add` for the model change.");
    }

    [TestMethod]
    public async Task AC_01_08_TwoAccountsCannotShareAnEmail()
    {
        await using var db = new AppDbContext(_options);
        // [opt:multitenancy]
        var tenant = new Tenant { Name = "Unique index tenant", CreatedUtc = DateTime.UtcNow };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        // [/opt:multitenancy]
        db.Users.Add(NewUser("dup-1", "same@example.com"
            // [opt:multitenancy]
            , tenant.Id
            // [/opt:multitenancy]
            ));
        await db.SaveChangesAsync();

        await using var second = new AppDbContext(_options);
        second.Users.Add(NewUser("dup-2", "same@example.com"
            // [opt:multitenancy]
            , tenant.Id
            // [/opt:multitenancy]
            ));
        await Assert.ThrowsAsync<DbUpdateException>(() => second.SaveChangesAsync());
    }

    [TestMethod]
    public async Task TheUserDirectoryQueryTranslatesToSql()
    {
        // The in-memory provider runs LINQ that SQL Server cannot translate; this runs the real query.
        var service = new UserDirectoryService(
            new Factory(_options),
            // [opt:multitenancy]
            UserDirectoryServiceTests.TenantFor(1),
            // [/opt:multitenancy]
            new FakeTimeProvider());

        var entries = await service.ListAsync();

        Assert.IsNotNull(entries);
    }

    private static AppUser NewUser(string id, string email
        // [opt:multitenancy]
        , int tenantId
        // [/opt:multitenancy]
        ) => new()
    {
        Id = id,
        UserName = email,
        NormalizedUserName = email.ToUpperInvariant(),
        Email = email,
        NormalizedEmail = email.ToUpperInvariant(),
        DisplayName = id,
        SecurityStamp = Guid.NewGuid().ToString(),
        // [opt:multitenancy]
        TenantId = tenantId,
        // [/opt:multitenancy]
    };

    private sealed class Factory(DbContextOptions<AppDbContext> options) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options);
    }
}
