using Microsoft.EntityFrameworkCore;
using TemplateApp.Core.Data;

namespace TemplateApp.Tests.TestHelpers;

/// <summary>
/// In-memory databases for unit tests. Fast, and blind to everything SQL Server enforces: unique
/// indexes, foreign keys, cascades, and whether a query translates at all. Anything that depends on
/// those belongs in Integration/, against a real SQL Server.
/// </summary>
public static class TestDb
{
    public static DbContextOptions<AppDbContext> Options(string? name = null) =>
        new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(name ?? Guid.NewGuid().ToString())
            .Options;

    /// <summary>A factory over one named in-memory database, the way services receive contexts.</summary>
    public sealed class Factory(DbContextOptions<AppDbContext> options) : IDbContextFactory<AppDbContext>
    {
        public Factory() : this(Options()) { }

        public AppDbContext CreateDbContext() => new(options);
    }
}
